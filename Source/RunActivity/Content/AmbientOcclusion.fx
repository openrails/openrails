// COPYRIGHT 2026 by the Open Rails project.
// 
// This file is part of Open Rails.
// 
// Open Rails is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// Open Rails is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
// 
// You should have received a copy of the GNU General Public License
// along with Open Rails.  If not, see <http://www.gnu.org/licenses/>.


// Ported Goku's TSRE work:
// Screen-space ambient occlusion: ambient and
// environment light darken in corners, under objects and where surfaces meet,
// while sun light, lamps, fog and sky stay as they are. One
// pipeline for old and new hardware, with a quality setting; no extra
// geometry pass.
//
// - The lit shaders (legacy shading, terrain, PBR) write a second colour
//   output: the share of their final colour that ambient and
//   environment light make, after fog (`ambientOut`). The legacy shading's
//   share is exact (texture times ambient light); PBR takes the display-space
//   difference its environment light makes. Water and unlit draws give none.
//   The view gets that second attachment only while ambient occlusion is on.
//   After the opaque passes of the main view (before the first blended,
//   overlay, water, transmission or UI pass, or at the end of the frame),
//   'DrawSequences' runs three full-screen passes:
//   1) GTAO (ground-truth ambient occlusion, Jimenez et al. 2016) at a
//      reduced resolution from the view's depth: positions are rebuilt at
//      depth texel centres from the scene band's projection and slice of the
//      depth range (distant terrain and sky get none), normals from the nearer
//      neighbours, then per pixel a few slice directions turned by interleaved
//      gradient noise, horizons searched on both sides within 2 m, and the
//      cosine-weighted visible arc integrated. Occlusion fades out between 150
//      and 300 m.
//   2) A 5 x 5 blur weighted by depth similarity.
//   3) A composite that subtracts `ambient share x (1 - visibility)` from the
//      view with a reverse-subtract blend.
//      Blended surfaces, water, transmission and overlays draw afterwards,
//      unoccluded. Secondary views (environment faces, water reflection) get none.
// - A depth pre-pass was considered: it gives the same occlusion but draws the
//   opaque geometry twice, which costs most on the older hardware TSRE users
//   have, so it was left out.


// The preset's slice directions and steps per side, baked in so that the
// loops unroll and the depth reads are issued together.
#ifndef SLICES
#define SLICES 8
#define STEPS 4
#define EXPONENT 1.0
#define RADIUS 2.0
#define RADIUS_SQR_RCP 0.25 // 1 / (RADIUS * RADIUS)
#endif
//#define DEBUG_DEPTH

cbuffer Parameters
{
    float4 slice;       // x: projection scale.Y, y: far depth (0-1 range), zw: 1 / view size
    float2 fade;        // xy: fade start/end
    float2 occlusion;   // xy: 1 / ao view size (may be 1/2 view size)
    float4 distanceFromDepth; // xyz: projection terms to get view distance from depth, w: max radius in pixels
    float4 unproject;   // xy: 1 / scale, zw: view size
};

static const float Pi = 3.141592654;
static const float PiOverTwo = 1.570796327;

Texture2D    ambientColorTexture; // rgb: ambient color
SamplerState ambientColorSampler;

Texture2D    ambientDepthTexture; // r: ambient depth
SamplerState ambientDepthSampler;

Texture2D    occlusionTexture;
SamplerState occlusionSampler;

struct VERTEX_INPUT
{
    float3 position : POSITION0;
    float2 uv       : TEXCOORD0;
};

struct VERTEX_OUTPUT
{
    float4 position : SV_Position;
    float2 uv       : TEXCOORD0;
};

struct PIXEL_CLEAR_OUTPUT
{
    float4 Color    : SV_Target0;
    float4 Bloom    : SV_Target1;
    float4 Ambient  : SV_Target2;
    float4 Depth    : SV_Target3;
};

VERTEX_OUTPUT VSOcclusion(in VERTEX_INPUT In)
{
    VERTEX_OUTPUT Out;

    Out.position = float4(In.position, 1.0);
    Out.uv = In.uv;

    return Out;
}


// Distance along the view axis of a depth in the scene band; -1 outside it
// (sky and distant terrain). The band's and the projection's terms are
// folded into distanceFromDepth.
float viewDistance(float depth)
{
    return depth >= slice.y ? -1.0 : distanceFromDepth.x / (distanceFromDepth.y - depth * distanceFromDepth.z);
}

// The view position of a view texel: positions are rebuilt at the texel's
// centre, the point its depth belongs to (elsewhere sloping surfaces would
// turn into steps that look like occluders).
float3 positionAt(int2 pixel, out bool valid)
{
    pixel = clamp(pixel, int2(0, 0), int2(unproject.zw) - 1);
    float depth = ambientDepthTexture.Load(int3(pixel, 0)).r;
    float distance = viewDistance(depth);
    valid = distance > 0.0;
    float2 ndc = (float2(pixel) + 0.5) * slice.zw * 2.0 - 1.0;
    ndc.y = -ndc.y;
    distance = max(distance, 0.0);
    return float3(ndc * unproject.xy * distance, -distance);
}

float4 PSOcclusion(in VERTEX_OUTPUT input, float4 positionCS : SV_Position) : SV_Target0
{
    bool valid;
    // The view texel under this pixel's centre.
    int2 pixel = int2(input.uv * unproject.zw);
    float3 position = positionAt(pixel, valid);

#ifdef DEBUG_DEPTH
    float depthValSample = ambientDepthTexture.SampleLevel(ambientDepthSampler, input.uv, 0.0).r;
    return float4(frac(-position.z / 10.0), depthValSample, valid ? 1.0 : 0.0, 1.0);
#endif

    if (!valid || -position.z > fade.y)
        return float4(1.0, 0.0, 0.0, 1.0);

    // The normal from the neighbours on the nearer side in each direction,
    // so it does not bend across silhouettes.
    float2 texel = slice.zw;
    bool rightValid, leftValid, upValid, downValid;

    int step = 4;
    float3 right = positionAt(pixel + int2(step, 0), rightValid) - position;
    float3 left  = position - positionAt(pixel - int2(step, 0), leftValid);
    float3 up    = positionAt(pixel - int2(0, step), upValid) - position;
    float3 down  = position - positionAt(pixel + int2(0, step), downValid);
    
    float3 dx = (!leftValid || (rightValid && abs(right.z) < abs(left.z))) ? right : left;
    float3 dy = (!downValid || (upValid && abs(up.z) < abs(down.z))) ? up : down;
    
    float3 view = normalize(-position);
    float3 normal = normalize(cross(dx, dy));
    
    if (dot(normal, view) < 0.0)
        normal = -normal;

#ifdef DEBUG_NORMALS
    return float4(normal * 0.5 + 0.5, 1.0);
#endif

    float radiusPixels = min(RADIUS * slice.x * 0.5 / (-position.z * texel.y), distanceFromDepth.w);
    
    if (radiusPixels < 2.0)
        return float4(1.0, -position.z, 0.0, 1.0);

    // Interleaved gradient noise turns the slices, and the same noise on
    // the transposed and shifted pixel spreads the steps; the blur averages
    // them away. One value for both tied the steps to the slices' turn: the
    // pixels that caught a small occluder lay on rings around it
    // (the user, a 3D cab's wheel rim echoed several times on the desk).
    float noise = frac(52.9829189 * frac(dot(positionCS.xy, float2(0.06711056, 0.00583715))));
    float stepNoise = frac(52.9829189 * frac(dot(positionCS.yx + float2(17.0, 31.0), float2(0.06711056, 0.00583715))));

    float stepScale = 1.0 / float(STEPS);
    float2 centrePixel = float2(pixel) + 0.5;
    float visibility = 0.0;
    
    [unroll]
    for (int s = 0; s < SLICES; ++s)
    {
        float angle = (float(s) + noise) / float(SLICES) * Pi;
        float2 direction = float2(cos(angle), sin(angle));
        float3 direction3 = float3(direction.x, -direction.y, 0.0);
        // The slice through the view direction and this screen direction, and the normal projected into it.
        float3 ortho = direction3 - dot(direction3, view) * view;
        float3 axis = normalize(cross(direction3, view));
        float3 projected = normal - axis * dot(normal, axis);
        float projectedLength = length(projected);
        float cosNormal = clamp(dot(projected, view) / max(projectedLength, 1e-4), -1.0, 1.0);
        float normalAngle = sign(dot(ortho, projected)) * acos(cosNormal);
        float horizons[2];
        
        [unroll]
        for (int side = 0; side < 2; ++side)
        {
            float sideSign = side == 0 ? -1.0 : 1.0;
            float highest = -1.0;
            
            [unroll]
            for (int j = 0; j < STEPS; ++j)
            {
                float t = (float(j) + frac(stepNoise + float(j) * 0.618034)) * stepScale;
                // Denser near the pixel, at least a pixel away (in view pixels from this one's centre).
                float2 tap = centrePixel + sideSign * direction * (1.0 + t * t * radiusPixels);
                // Outside the view (and so every step after it) or without depth: no occluder.
                bool inside = all(tap >= float2(0.0, 0.0)) && all(tap < unproject.zw);
                bool sampleValid;
                float3 delta = positionAt(int2(round(tap)), sampleValid) - position;
                float length2 = dot(delta, delta);
                float cosHorizon = dot(delta, view) * rsqrt(max(length2, 1e-8));
                // Occluders fade out towards the radius.
                float weight = inside && sampleValid ? clamp(1.0 - length2 * RADIUS_SQR_RCP, 0.0, 1.0) : 0.0;
                
                highest = max(highest, lerp(-1.0, cosHorizon, weight));
            }
            horizons[side] = sideSign * acos(clamp(highest, -1.0, 1.0));
        }
        // Horizons limited to the hemisphere around the normal, and the cosine-weighted visible arc between them.
        float h0 = normalAngle + max(horizons[0] - normalAngle, -PiOverTwo);
        float h1 = normalAngle + min(horizons[1] - normalAngle, PiOverTwo);
        visibility += projectedLength * 0.25
                * (-cos(2.0 * h0 - normalAngle) + cos(normalAngle) + 2.0 * h0 * sin(normalAngle)
                  - cos(2.0 * h1 - normalAngle) + cos(normalAngle) + 2.0 * h1 * sin(normalAngle));
    }
    float ambient = pow(clamp(visibility / float(SLICES), 0.0, 1.0), EXPONENT);
    ambient = lerp(ambient, 1.0, smoothstep(fade.x, fade.y, -position.z));
    return float4(ambient, -position.z, 0.0, 1.0);
}



// A 5 x 5 blur weighted by depth similarity, so occlusion does not bleed across silhouettes.
float4 PSBlur(VERTEX_OUTPUT input) : SV_Target
{
    float2 centre = occlusionTexture.SampleLevel(occlusionSampler, input.uv, 0.0).rg;
    if (centre.g <= 0.0) 
        return float4(centre, 0.0, 1.0);
    float sum = 0.0;
    float weights = 0.0;
    
    [loop]
    for (int y = -2; y <= 2; ++y) 
    {
        [loop]
        for (int x = -2; x <= 2; ++x) 
        {
            float2 offset = float2(x, y) * occlusion.xy;
            float2 tap = occlusionTexture.SampleLevel(occlusionSampler, input.uv + offset, 0.0).rg;
            if (tap.g <= 0.0)
                continue;
            float weight = exp(-float(x * x + y * y) / 8.0)
                         * exp(-abs(tap.g - centre.g) / (0.02 * centre.g + 0.05));
            sum += tap.r * weight;
            weights += weight;
        }
    }
    
    float finalR = (weights > 0.0) ? (sum / weights) : centre.r;
    return float4(finalR, centre.g, 0.0, 1.0);
}



float4 PSMerge(VERTEX_OUTPUT input) : SV_Target
{
    float ambient = occlusionTexture.SampleLevel(occlusionSampler, input.uv, 0.0).r;
#ifdef DEBUG_NORMALS
    float3 normalRGB = occlusionTexture.SampleLevel(occlusionSampler, input.uv, 0.0).rgb;
    return float4(normalRGB, 1.0);
#elif defined(DEBUG_OCCLUSION)
    return float4(ambient.xxx, 1.0);
#else
    float3 ambientRGB = ambientColorTexture.SampleLevel(ambientColorSampler, input.uv, 0.0).rgb;
    return float4(ambientRGB * (1.0 - ambient), 0.0);
#endif
}



PIXEL_CLEAR_OUTPUT PSClear(VERTEX_OUTPUT input)
{
    PIXEL_CLEAR_OUTPUT Out;
    Out.Color   = (float4) 0;
    Out.Bloom   = (float4) 0;
    Out.Ambient = (float4) 0;
    Out.Depth   = (float4) 1;
    return Out;
}


technique Clear
{
    pass Pass_0
    {
        VertexShader = compile vs_4_0 VSOcclusion();
        PixelShader = compile ps_4_0 PSClear();
    }
}

technique Occlusion
{
    pass Pass_0
    {
        VertexShader = compile vs_4_0 VSOcclusion();
        PixelShader = compile ps_4_0 PSOcclusion();
    }
}

technique Blur
{
    pass Pass_0
    {
        VertexShader = compile vs_4_0 VSOcclusion();
        PixelShader = compile ps_4_0 PSBlur();
    }
}

technique Merge
{
    pass Pass_0
    {
        VertexShader = compile vs_4_0 VSOcclusion();
        PixelShader = compile ps_4_0 PSMerge();
    }
}

