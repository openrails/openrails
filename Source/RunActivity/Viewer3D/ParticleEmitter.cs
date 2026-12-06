// COPYRIGHT 2009 - 2023 by the Open Rails project.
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

// This file is the responsibility of the 3D & Environment Team.

// Enable this define to debug the inputs to the particle emitters from other parts of the program.
//#define DEBUG_EMITTER_INPUT

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Orts.Simulation;
using Orts.Simulation.RollingStocks;
using Orts.Viewer3D.RollingStock;
using ORTS.Common;
using static Orts.Simulation.ParticleEmitterData;

namespace Orts.Viewer3D
{
    public class ParticleEmitterViewer
    {
        public ParticleEmitterData EmitterData;

        public readonly Viewer Viewer;
        public readonly float EmissionHoleM2 = 0.01f;
        public readonly float ParticleVolumeM3 = 0.001f;
        public readonly ParticleEmitterPrimitive Emitter;

        public string TexturePath;
        ParticleEmitterMaterial Material;

#if DEBUG_EMITTER_INPUT
        const int InputCycleLimit = 600;
        static int EmitterIDIndex = 0;
        int EmitterID;
        int InputCycle;
#endif

        public ParticleEmitterViewer(Viewer viewer, ParticleEmitterData data, WorldPosition worldPosition)
        {
            Viewer = viewer;
            EmitterData = data;

            if (EmitterData.NozzleAreaM2 <= 0)
            {
                // If area is undefined, assume emitter is circular, A = pi * (d/2)^2
                // If position randomization is used, this calculation will not be accurate, in which case the user should adjust velocities accordingly
                EmissionHoleM2 = MathHelper.Pi * ((EmitterData.NozzleDiameterM * EmitterData.NozzleDiameterM) / 4.0f);
            }
            else
                EmissionHoleM2 = EmitterData.NozzleAreaM2;

            // Assume particles are spheres, V = (4/3) * pi * (d/2)^3
            // Particles expand over time, this is just the initial volume, useful for calculating initial velocity
            ParticleVolumeM3 = 4.0f / 3.0f * MathHelper.Pi * ((EmitterData.NozzleDiameterM * EmitterData.NozzleDiameterM * EmitterData.NozzleDiameterM) / 8.0f);
            Emitter = new ParticleEmitterPrimitive(this, data, worldPosition);

            if (!String.IsNullOrEmpty(EmitterData.Graphic))
                TexturePath = EmitterData.Graphic;
#if DEBUG_EMITTER_INPUT
            EmitterID = ++EmitterIDIndex;
            InputCycle = Viewer.Random.Next(InputCycleLimit);
#endif
            }

        /// <summary>
        /// Sets up the material used by the particle emitter
        /// </summary>
        /// <param name="originalPath">File path to the first folder where textures should be searched from.</param>
        public void Initialize(string originalPath)
        {
            string noExtension = Path.ChangeExtension(TexturePath, null);

            string basePath = Path.Combine(Path.GetDirectoryName(originalPath), noExtension);
            string globalPath = Path.Combine(Viewer.Simulator.BasePath + @"\GLOBAL\TEXTURES\", noExtension);
            string contentPath = Path.Combine(Viewer.ContentPath, noExtension);

            // Texture location preference is eng/wag folder -> MSTS GLOBAL\TEXTURES folder -> OR CONTENT folder
            // File type agnostic: We should detect a match if a .ace OR .dds is present, regardless of the specific file type requested
            if (File.Exists(basePath + ".dds"))
                TexturePath = basePath + ".dds";
            else if (File.Exists(basePath + ".ace"))
                TexturePath = basePath + ".ace";
            else if (File.Exists(globalPath + ".dds"))
                TexturePath = globalPath + ".dds";
            else if (File.Exists(globalPath + ".ace"))
                TexturePath = globalPath + ".ace";
            else if (File.Exists(contentPath + ".dds"))
                TexturePath = contentPath + ".dds";
            else if (File.Exists(contentPath + ".ace"))
                TexturePath = contentPath + ".ace";

            Material = (ParticleEmitterMaterial)Viewer.MaterialManager.Load("ParticleEmitter", TexturePath);
        }


        /// <summary>
        /// Sets up the material used by the particle emitter, and does some consistency checks to ensure
        /// the particle emitter as configured will not cause crashes due to improper configuration.
        /// </summary>
        /// <param name="originalPath">File path to the first folder where textures should be searched from.</param>
        /// <param name="wagon">The wagon to which this particle emitter is attached.</param>
        public void Initialize(string originalPath, MSTSWagon wagon)
        {
            Initialize(originalPath);

            // Indexable particle emitters need to ensure their indices are within bounds for the
            // lists they index to avoid crashes.
            if (EmitterData is IndexableParticleEmitterData primaryParticleData)
            {
                if (wagon is MSTSSteamLocomotive steamLoco)
                {
                    // Steam locomotives use doubly indexable data when both the engine and the cylinder must be referenced
                    // primary index = index of steam engine
                    // secondary index = index of steam cylinder within the steam engine
                    if (primaryParticleData is Indexable2DParticleEmitterData secondaryParticleData)
                    {
                        // For booster effects specifically, the index of the steam engine is the index of the booster
                        if (EmitterData.ParticleEmitterType == ParticleEmitterTypes.FrontBoosterCylinderCock ||
                            EmitterData.ParticleEmitterType == ParticleEmitterTypes.RearBoosterCylinderCock ||
                            EmitterData.ParticleEmitterType == ParticleEmitterTypes.BoosterCylinderSteamExhaust)
                            secondaryParticleData.PrimaryIndex = steamLoco.BoosterEngineNumber;
                        else
                            secondaryParticleData.PrimaryIndex = MathHelper.Clamp(secondaryParticleData.PrimaryIndex, 0, steamLoco.SteamEngines.Count - 1);

                        int numSteamEngineCylinders = steamLoco.SteamEngines[secondaryParticleData.PrimaryIndex].NumberCylinders + steamLoco.SteamEngines[secondaryParticleData.PrimaryIndex].LPNumberCylinders;

                        secondaryParticleData.SecondaryIndex = MathHelper.Clamp(secondaryParticleData.SecondaryIndex, 0, numSteamEngineCylinders - 1);
                    }
                    else // Singly indexable data depends on the type of emitter
                    {
                        if (EmitterData.ParticleEmitterType == ParticleEmitterTypes.Injector)
                            primaryParticleData.PrimaryIndex = MathHelper.Clamp(primaryParticleData.PrimaryIndex, 0, steamLoco.InjectorSteamVelocityMpS.Length - 1);
                        else if (EmitterData.ParticleEmitterType == ParticleEmitterTypes.SafetyValve)
                            primaryParticleData.PrimaryIndex = MathHelper.Clamp(primaryParticleData.PrimaryIndex, 0, steamLoco.SafetyValveSteamVolumeM3pS.Length - 1);
                    }
                }
                else if (wagon is MSTSDieselLocomotive dieselLoco)
                {
                    // For diesel locomotives, the index of the diesel engine is the only thing to check for
                    if (EmitterData.ParticleEmitterType == ParticleEmitterTypes.DieselExhaust)
                        primaryParticleData.PrimaryIndex = MathHelper.Clamp(primaryParticleData.PrimaryIndex, 0, dieselLoco.DieselEngines.Count - 1);
                }
            }
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given rate of particles per second.
        /// The velocity of particles will be calculated from the particle rate and particle size.
        /// </summary>
        /// <param name="particlespS">The number of particles to emit every second.</param>
        public void SetOutputRate(float particlespS)
        {
            Emitter.ParticlesPerSecond = particlespS;
            Emitter.InitialSpeed = ParticleVolumeM3 * particlespS / EmissionHoleM2;

#if DEBUG_EMITTER_INPUT
            if (InputCycle == 0)
                Trace.TraceInformation("Emitter{0}({1:F6}m^2) V={2,7:F3}m^3/s IV={3,7:F3}m/s P={4,7:F3}p/s (V)", EmitterID, EmissionHoleM2, volumeM3pS, Emitter.XNAInitialVelocity.Length(), Emitter.ParticlesPerSecond);
#endif
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given rate of particles per second,
        /// including the ability to change particle duration.
        /// The velocity of particles will be calculated from the particle rate and particle size.
        /// </summary>
        /// <param name="particlespS">The number of particles to emit every second.</param>
        /// <param name="durationS">The lifespan of each particle in seconds.</param>
        public void SetOutputRate(float particlespS, float durationS)
        {
            SetOutputRate(particlespS);
            Emitter.ParticleDuration = durationS;
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given rate of particles per second,
        /// including the ability to change particle duration and color.
        /// The velocity of particles will be calculated from the particle rate and particle size.
        /// </summary>
        /// <param name="particlespS">The number of particles to emit every second.</param>
        /// <param name="durationS">The lifespan of each particle in seconds.</param>
        /// <param name="color">A color struct giving the color of particles to emit.</param>
        public void SetOutputRate(float particlespS, float durationS, Color color)
        {
            SetOutputRate(particlespS, durationS);
            Emitter.ParticleColor = color;
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given output flow rate.
        /// The rate of particle emission will be calculated from the volumetric rate and particle size.
        /// </summary>
        /// <param name="volumeM3pS">The cubic meter volume of particles to emit every second.</param>
        public void SetOutputVolumetric(float volumeM3pS)
        {
            Emitter.InitialSpeed = volumeM3pS / EmissionHoleM2;
            Emitter.ParticlesPerSecond = volumeM3pS / ParticleVolumeM3;

#if DEBUG_EMITTER_INPUT
            if (InputCycle == 0)
                Trace.TraceInformation("Emitter{0}({1:F6}m^2) V={2,7:F3}m^3/s IV={3,7:F3}m/s P={4,7:F3}p/s (V)", EmitterID, EmissionHoleM2, volumeM3pS, Emitter.XNAInitialVelocity.Length(), Emitter.ParticlesPerSecond);
#endif
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given output flow rate,
        /// including the ability to change particle duration.
        /// The rate of particle emission will be calculated from the volumetric rate and particle size.
        /// </summary>
        /// <param name="volumeM3pS">The cubic meter volume of particles to emit every second.</param>
        /// <param name="durationS">The lifespan of each particle in seconds.</param>
        public void SetOutputVolumetric(float volumeM3pS, float durationS)
        {
            SetOutputVolumetric(volumeM3pS);
            Emitter.ParticleDuration = durationS;

#if DEBUG_EMITTER_INPUT
            if (InputCycle == 0)
                Trace.TraceInformation("Emitter{0}({1:F6}m^3) D={2,3}s C={3} (V, D, C)", EmitterID, EmissionHoleM2, durationS, color);
#endif
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given output flow rate,
        /// including the ability to change particle duration and color.
        /// The rate of particle emission will be calculated from the volumetric rate and particle size.
        /// </summary>
        /// <param name="volumeM3pS">The cubic meter volume of particles to emit every second.</param>
        /// <param name="durationS">The lifespan of each particle in seconds.</param>
        /// <param name="color">A color struct giving the color of particles to emit.</param>
        public void SetOutputVolumetric(float volumeM3pS, float durationS, Color color)
        {
            SetOutputVolumetric(volumeM3pS, durationS);
            Emitter.ParticleColor = color;

#if DEBUG_EMITTER_INPUT
            if (InputCycle == 0)
                Trace.TraceInformation("Emitter{0}({1:F6}m^3) D={2,3}s C={3} (V, D, C)", EmitterID, EmissionHoleM2, durationS, color);
#endif
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given speed.
        /// The rate of particle emission will be calculated from the speed and particle size.
        /// </summary>
        /// <param name="initialVelocityMpS">The meter per second speed particles should emit with.</param>
        public void SetOutputVelocity(float initialVelocityMpS)
        {
            Emitter.InitialSpeed = initialVelocityMpS;
            Emitter.ParticlesPerSecond = initialVelocityMpS * EmissionHoleM2 / ParticleVolumeM3;
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given speed,
        /// including the ability to change particle duration.
        /// The rate of particle emission will be calculated from the speed and particle size.
        /// </summary>
        /// <param name="initialVelocityMpS">The meter per second speed particles should emit with.</param>
        /// <param name="durationS">The lifespan of each particle in seconds.</param>
        public void SetOutputVelocity(float initialVelocityMpS, float durationS)
        {
            SetOutputVelocity(initialVelocityMpS);
            Emitter.ParticleDuration = durationS;

#if DEBUG_EMITTER_INPUT
            if (InputCycle == 0)
                Trace.TraceInformation("Emitter{0}({1:F6}m^2) IV={2,7:F3}m/s V={3,7:F3}m^3/s P={4,7:F3}p/s (IV, V)", EmitterID, EmissionHoleM2, initialVelocityMpS, volumeM3pS, Emitter.ParticlesPerSecond);
#endif
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given speed,
        /// including the ability to change particle duration and color.
        /// The rate of particle emission will be calculated from the speed and particle size.
        /// </summary>
        /// <param name="initialVelocityMpS">The meter per second speed particles should emit with.</param>
        /// <param name="durationS">The lifespan of each particle in seconds.</param>
        /// <param name="color">A color struct giving the color of particles to emit.</param>
        public void SetOutputVelocity(float initialVelocityMpS, float durationS, Color color)
        {
            SetOutputVelocity(initialVelocityMpS, durationS);
            Emitter.ParticleColor = color;

#if DEBUG_EMITTER_INPUT
            if (InputCycle == 0)
                Trace.TraceInformation("Emitter{0}({1:F6}m^2) IV={2,7:F3}m/s V={3,7:F3}m^3/s P={4,7:F3}p/s D={5,3}s C={6} (IV, V, D, C)", EmitterID, EmissionHoleM2, initialVelocityMpS, volumeM3pS, Emitter.ParticlesPerSecond, durationS, color);
#endif
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given speed and emission rate,
        /// including the ability to change particle duration.
        /// Neither the speed nor emission rate will be automatically calculated, which may lead to displeasing results.
        /// In most cases, other SetOutput methods will do better at matching particle speed and the number of particles.
        /// </summary>
        /// <param name="initialVelocityMpS">The meter per second speed particles should emit with.</param>
        /// <param name="volumeM3pS">The cubic meter volume of particles to emit every second.</param>
        /// <param name="durationS">The lifespan of each particle in seconds.</param>
        public void SetOutputVelocity(float initialVelocityMpS, float volumeM3pS, float durationS)
        {
            Emitter.InitialSpeed = initialVelocityMpS;
            Emitter.ParticlesPerSecond = volumeM3pS / ParticleVolumeM3;
            Emitter.ParticleDuration = durationS;

#if DEBUG_EMITTER_INPUT
            if (InputCycle == 0)
                Trace.TraceInformation("Emitter{0}({1:F6}m^2) IV={2,7:F3}m/s V={3,7:F3}m^3/s P={4,7:F3}p/s (IV, V)", EmitterID, EmissionHoleM2, initialVelocityMpS, volumeM3pS, Emitter.ParticlesPerSecond);
#endif
        }

        /// <summary>
        /// Sets the particle and velocity output of this particle emitter based on a given speed and emission rate,
        /// including the ability to change particle duration and color.
        /// Neither the speed nor emission rate will be automatically calculated, which may lead to displeasing results.
        /// In most cases, other SetOutput methods will do better at matching particle speed and the number of particles.
        /// </summary>
        /// <param name="initialVelocityMpS">The meter per second speed particles should emit with.</param>
        /// <param name="volumeM3pS">The cubic meter volume of particles to emit every second.</param>
        /// <param name="durationS">The lifespan of each particle in seconds.</param>
        /// <param name="color">A color struct giving the color of particles to emit.</param>
        public void SetOutputVelocity(float initialVelocityMpS, float volumeM3pS, float durationS, Color color)
        {
            SetOutputVelocity(initialVelocityMpS, volumeM3pS, durationS);
            Emitter.ParticleColor = color;

#if DEBUG_EMITTER_INPUT
            if (InputCycle == 0)
                Trace.TraceInformation("Emitter{0}({1:F6}m^2) IV={2,7:F3}m/s V={3,7:F3}m^3/s P={4,7:F3}p/s D={5,3}s C={6} (IV, V, D, C)", EmitterID, EmissionHoleM2, initialVelocityMpS, volumeM3pS, Emitter.ParticlesPerSecond, durationS, color);
#endif
        }

        /// <summary>
        /// Updates the output of this particle emitter based on the type of emitter,
        /// specifically for emitters that do not need to be attached to a train car
        /// </summary>
        public void UpdateOutput()
        {
            switch (EmitterData.ParticleEmitterType)
            {
                // FUTURE: Any emitters not driven by simulation variables can go here
                case ParticleEmitterTypes.Unknown: // Default emitter: Assume 10 particles per second
                    SetOutputRate(10.0f);
                    break;
                default: // Either the particle emitter type defined is not implemented (code mistake) or the type is invalid for the current content (content mistake)
                    Debug.WriteLine("Encountered unimplemented particle emitter type: " + EmitterData.ParticleEmitterType);
                    EmitterData.ParticleEmitterType = ParticleEmitterTypes.Unknown;
                    break;
            }
        }

        /// <summary>
        /// Updates the output of this particle emitter based on the type of emitter,
        /// specifically for emitters attached to a train car
        /// </summary>
        /// <param name="wagonViewer">A reference to the viewer of the wagon this particle emitter is attached to</param>
        public void UpdateOutput(MSTSWagonViewer wagonViewer)
        {
            MSTSWagon wagon = wagonViewer.Car as MSTSWagon;

            switch (EmitterData.ParticleEmitterType)
            {
                // Wagon type agnostic emitter types
                case ParticleEmitterTypes.HeatingSteamBoiler:
                    SetOutputVolumetric(wagon.HeatingSteamBoilerVolumeM3pS, wagon.HeatingSteamBoilerDurationS, wagon.HeatingSteamBoilerSteadyColor);
                    break;
                case ParticleEmitterTypes.HeatingHose:
                    SetOutputVelocity(wagon.HeatingHoseSteamVelocityMpS, wagon.HeatingHoseParticleDurationS);
                    break;
                case ParticleEmitterTypes.HeatingMainPipeSteamTrap:
                    SetOutputVelocity(wagon.HeatingMainPipeSteamTrapVelocityMpS, wagon.HeatingMainPipeSteamTrapDurationS);
                    break;
                case ParticleEmitterTypes.HeatingCompartmentSteamTrap:
                    SetOutputVelocity(wagon.HeatingCompartmentSteamTrapVelocityMpS, wagon.HeatingCompartmentSteamTrapParticleDurationS);
                    break;
                case ParticleEmitterTypes.WagonGenerator:
                    SetOutputVolumetric(wagon.WagonGeneratorVolumeM3pS, wagon.WagonGeneratorDurationS, wagon.WagonGeneratorSteadyColor);
                    break;
                case ParticleEmitterTypes.WagonSmoke:
                    SetOutputVelocity(wagon.WagonSmokeVelocityMpS, wagon.WagonSmokeDurationS, wagon.WagonSmokeSteadyColor);
                    break;
                case ParticleEmitterTypes.BearingHotBox:
                    SetOutputVelocity(wagon.BearingHotBoxSmokeVelocityMpS, wagon.BearingHotBoxSmokeDurationS, wagon.BearingHotBoxSmokeSteadyColor);
                    break;
                case ParticleEmitterTypes.WaterScoopForward:
                    if (wagon.Direction == Direction.Forward)
                        SetOutputVelocity(wagon.WaterScoopWaterVelocityMpS, wagon.WaterScoopParticleDurationS);
                    break;
                case ParticleEmitterTypes.WaterScoopReverse:
                    if (wagon.Direction == Direction.Reverse)
                        SetOutputVelocity(wagon.WaterScoopWaterVelocityMpS, wagon.WaterScoopParticleDurationS);
                    break;
                case ParticleEmitterTypes.TenderWaterOverflow:
                    SetOutputVelocity(wagon.TenderWaterOverflowVelocityMpS, wagon.TenderWaterOverflowParticleDurationS);
                    break;
                case ParticleEmitterTypes.SteamBrake:
                    SetOutputVelocity(wagon.SteamBrakeLeaksVelocityMpS, wagon.SteamBrakeLeaksDurationS);
                    break;
                default: // This emitter type is not wagon-specific, but may still be a generic emitter type
                    UpdateOutput();
                    break;
            }
        }

        /// <summary>
        /// Updates the output of this particle emitter based on the type of emitter,
        /// specifically for emitters attached to a steam locomotive
        /// </summary>
        /// <param name="steamLocoViewer">A reference to the viewer of the steam locomotive this particle emitter is attached to</param>
        public void UpdateOutput(MSTSSteamLocomotiveViewer steamLocoViewer)
        {
            MSTSSteamLocomotive steamLoco = steamLocoViewer.Car as MSTSSteamLocomotive;

            switch (EmitterData.ParticleEmitterType)
            {
                case ParticleEmitterTypes.CylinderCocks:
                case ParticleEmitterTypes.BoosterCylinderCocks:
                    // EmitterData must be a Indexable2DParticleEmitterData type for cylinder cocks emitters
                    if (EmitterData is Indexable2DParticleEmitterData bothCylinderCockData)
                    {
                        float maxCylinderCockSteamVolumeM3pS = Math.Max(steamLoco.FrontCylinderCockSteamVolumeM3pS[bothCylinderCockData.PrimaryIndex, bothCylinderCockData.SecondaryIndex],
                            steamLoco.RearCylinderCockSteamVolumeM3pS[bothCylinderCockData.PrimaryIndex, bothCylinderCockData.SecondaryIndex]);
                        SetOutputVolumetric(maxCylinderCockSteamVolumeM3pS, steamLoco.CylinderCockParticleDurationS);
                    }
                    break;
                case ParticleEmitterTypes.FrontCylinderCock:
                case ParticleEmitterTypes.FrontBoosterCylinderCock:
                    // EmitterData must be a Indexable2DParticleEmitterData type for cylinder cocks emitters
                    if (EmitterData is Indexable2DParticleEmitterData frontCylinderCockData)
                        SetOutputVolumetric(steamLoco.FrontCylinderCockSteamVolumeM3pS[frontCylinderCockData.PrimaryIndex, frontCylinderCockData.SecondaryIndex], steamLoco.CylinderCockParticleDurationS);
                    break;
                case ParticleEmitterTypes.RearBoosterCylinderCock:
                case ParticleEmitterTypes.RearCylinderCock:
                    // EmitterData must be a Indexable2DParticleEmitterData type for cylinder cocks emitters
                    if (EmitterData is Indexable2DParticleEmitterData rearCylinderCockData)
                        SetOutputVolumetric(steamLoco.RearCylinderCockSteamVolumeM3pS[rearCylinderCockData.PrimaryIndex, rearCylinderCockData.SecondaryIndex], steamLoco.CylinderCockParticleDurationS);
                    break;
                case ParticleEmitterTypes.BoosterCylinderSteamExhaust:
                case ParticleEmitterTypes.CylinderSteamExhaust:
                    // EmitterData must be a Indexable2DParticleEmitterData type for cylinder exhaust emitters
                    if (EmitterData is Indexable2DParticleEmitterData cylinderExhaustData)
                        SetOutputVolumetric(steamLoco.CylinderSteamExhaustSteamVolumeM3pS[cylinderExhaustData.PrimaryIndex, cylinderExhaustData.SecondaryIndex], steamLoco.CylinderCockParticleDurationS);
                    break;
                case ParticleEmitterTypes.SanderSteamExhaustForward:
                    SetOutputVelocity(steamLoco.SanderSteamExhaustForwardVelocityMpS, steamLoco.SanderSteamExhaustParticleDurationS);
                    break;
                case ParticleEmitterTypes.SanderSteamExhaustReverse:
                    SetOutputVelocity(steamLoco.SanderSteamExhaustReverseVelocityMpS, steamLoco.SanderSteamExhaustParticleDurationS);
                    break;
                case ParticleEmitterTypes.Blowdown:
                    SetOutputVolumetric(steamLoco.BlowdownSteamVolumeM3pS, steamLoco.BlowdownParticleDurationS);
                    break;
                case ParticleEmitterTypes.Drainpipe:
                    SetOutputVelocity(steamLoco.DrainpipeSteamVelocityMpS, steamLoco.DrainpipeParticleDurationS);
                    break;
                case ParticleEmitterTypes.Injector:
                    // EmitterData must be an IndexableParticleEmitterData type for injector emitters
                    if (EmitterData is IndexableParticleEmitterData injectorData)
                        SetOutputVelocity(steamLoco.InjectorSteamVelocityMpS[injectorData.PrimaryIndex], steamLoco.InjectorParticleDurationS);
                    break;
                case ParticleEmitterTypes.SmallEjector:
                    SetOutputVelocity(steamLoco.SmallEjectorSteamVelocityMpS, steamLoco.SmallEjectorParticleDurationS);
                    break;
                case ParticleEmitterTypes.LargeEjector:
                    SetOutputVelocity(steamLoco.LargeEjectorSteamVelocityMpS, steamLoco.LargeEjectorParticleDurationS);
                    break;
                case ParticleEmitterTypes.CounterPressureBrake:
                    SetOutputVolumetric(steamLoco.CounterPressureBrakeSteamVolumeM3pS, steamLoco.CounterPressureBrakeParticleDurationS);
                    break;
                case ParticleEmitterTypes.Compressor:
                    SetOutputVelocity(steamLoco.CompressorSteamVelocityMpS, steamLoco.CompressorParticleDurationS);
                    break;
                case ParticleEmitterTypes.Generator:
                    SetOutputVelocity(steamLoco.GeneratorSteamVelocityMpS, steamLoco.GeneratorParticleDurationS);
                    break;
                case ParticleEmitterTypes.SafetyValve:
                    // EmitterData must be an IndexableParticleEmitterData type for safety valve emitters
                    if (EmitterData is IndexableParticleEmitterData safetyData)
                        SetOutputVolumetric(steamLoco.SafetyValveSteamVolumeM3pS[safetyData.PrimaryIndex], steamLoco.SafetyValvesParticleDurationS);
                    break;
                case ParticleEmitterTypes.Stack:
                    float colorIntensity = steamLoco.SmokeColor.SmoothedValue;
                    SetOutputVolumetric(steamLoco.StackSteamVolumeM3pS, steamLoco.StackParticleDurationS, new Color(colorIntensity, colorIntensity, colorIntensity));
                    break;
                case ParticleEmitterTypes.Whistle:
                    SetOutputVelocity(steamLoco.WhistleSteamVelocityMpS, steamLoco.WhistleParticleDurationS);
                    break;
                default: // This emitter type is not steam-locomotive specific, but may still be a wagon emitter type
                    UpdateOutput(steamLocoViewer as MSTSWagonViewer);
                    break;
            }
        }

        /// <summary>
        /// Updates the output of this particle emitter based on the type of emitter,
        /// specifically for emitters attached to a diesel locomotive
        /// </summary>
        /// <param name="dieselLocoViewer">A reference to the viewer of the diesel locomotive this particle emitter is attached to</param>
        public void UpdateOutput(MSTSDieselLocomotiveViewer dieselLocoViewer)
        {
            MSTSDieselLocomotive dieselLoco = dieselLocoViewer.Car as MSTSDieselLocomotive;

            switch (EmitterData.ParticleEmitterType)
            {
                case ParticleEmitterTypes.DieselExhaust:
                    // EmitterData must be an IndexableParticleEmitterData type for engine exhaust emitters
                    if (EmitterData is IndexableParticleEmitterData dieselEmitterData)
                        SetOutputRate(dieselLoco.DieselEngines[dieselEmitterData.PrimaryIndex].ExhaustParticlesSmoothed.SmoothedValue,
                            dieselLoco.DieselEngines[dieselEmitterData.PrimaryIndex].ExhaustMagnitudeSmoothed.SmoothedValue,
                            new Color((byte)dieselLoco.DieselEngines[dieselEmitterData.PrimaryIndex].ExhaustColorR.SmoothedValue,
                                (byte)dieselLoco.DieselEngines[dieselEmitterData.PrimaryIndex].ExhaustColorG.SmoothedValue,
                                (byte)dieselLoco.DieselEngines[dieselEmitterData.PrimaryIndex].ExhaustColorB.SmoothedValue,
                                (byte)dieselLoco.DieselEngines[dieselEmitterData.PrimaryIndex].ExhaustColorA.SmoothedValue));
                    break;
                default: // This emitter type is not diesel-locomotive specific, but may still be a wagon emitter type
                    UpdateOutput(dieselLocoViewer as MSTSWagonViewer);
                    break;
            }
        }

        // Run this for all particle emitters attached to train cars instead of the usual PrepareFrame(RenderFrame frame, ElapsedTime elapsedTime)
        // If this is not run for train car particles, then the initial velocity will not update correctly and the particles won't behave properly
        public void PrepareFrame(RenderFrame frame, ElapsedTime elapsedTime, MSTSWagonViewer wagonViewer)
        {
            // Negate Z-value for consistency with MSTS coordinate system
            Emitter.ParentVelocity = new Vector3(wagonViewer.Velocity[0], wagonViewer.Velocity[1], -wagonViewer.Velocity[2]);

            PrepareFrame(frame, elapsedTime);
        }

        public void PrepareFrame(RenderFrame frame, ElapsedTime elapsedTime)
        {
            var gameTime = (float)Viewer.Simulator.GameTime;
            Emitter.Update(gameTime, elapsedTime);

            // Note: This is quite a hack. We ideally should be able to pass this through RenderItem somehow.
            var XNAWorldLocation = Matrix.Identity;
            XNAWorldLocation.M11 = gameTime;
            XNAWorldLocation.M21 = Viewer.Camera.TileX;
            XNAWorldLocation.M22 = Viewer.Camera.TileZ;

            if (Emitter.HasParticlesToRender())
                frame.AddPrimitive(Material, Emitter, RenderPrimitiveGroup.Particles, ref XNAWorldLocation);

#if DEBUG_EMITTER_INPUT
            InputCycle++;
            InputCycle %= InputCycleLimit;
#endif
        }

        [CallOnThread("Loader")]
        internal void Mark()
        {
            if (Material != null) // stops error messages if a special effect entry is not a defined OR parameter
                Material.Mark();
        }
    }

    public class ParticleEmitterPrimitive : RenderPrimitive
    {
        const int IndicesPerParticle = 6;
        const int VerticesPerParticle = 4;
        const int PrimitivesPerParticle = 2;

        readonly ParticleVertex[] Vertices;
        readonly VertexDeclaration VertexDeclaration;
        readonly DynamicVertexBuffer VertexBuffer;
        readonly IndexBuffer IndexBuffer;

        struct ParticleVertex
        {
            public Vector4 StartPosition_StartTime;
            public Vector4 InitialVelocity_EndTime;
            public Vector4 TargetVelocity_TargetTime;
            public Vector4 TileXY_Vertex_ID;
            public Vector4 Size_Rotation;
            public Color Color;

            public static readonly VertexElement[] VertexElements =
            {
                new VertexElement(0 * 16, VertexElementFormat.Vector4, VertexElementUsage.Position, 0),
                new VertexElement(1 * 16, VertexElementFormat.Vector4, VertexElementUsage.Position, 1),
                new VertexElement(2 * 16, VertexElementFormat.Vector4, VertexElementUsage.Position, 2),
                new VertexElement(3 * 16, VertexElementFormat.Vector4, VertexElementUsage.Position, 3),
                new VertexElement(4 * 16, VertexElementFormat.Vector4, VertexElementUsage.Position, 4),
                new VertexElement(5 * 16, VertexElementFormat.Color, VertexElementUsage.Position, 5)
            };

            // Vector4 is 4 floats XYZW, Color is 4 bytes RGBA (bit-packed into a single int)
            public static int VertexStride = sizeof(float) * 4 * 5 + sizeof(byte) * 4;
        }

        internal ParticleEmitterData EmitterData;

        internal Vector3 ParentVelocity;
        internal float InitialSpeed;
        internal float ParticlesPerSecond;
        internal float ParticleDuration;
        internal Color ParticleColor;

        internal int SpriteCount;

        internal WorldPosition WorldPosition;

        // Particle buffer goes like this:
        //   +--active>-----new>--+
        //   |                    |
        //   +--<retired---<free--+

        int FirstActiveParticle;
        int FirstNewParticle;
        int FirstFreeParticle;
        int FirstRetiredParticle;

        float AccumulatedParticles;
        int DrawCounter;

        ParticleEmitterViewer ParticleViewer;
        GraphicsDevice GraphicsDevice;

        public ParticleEmitterPrimitive(ParticleEmitterViewer particleViewer, ParticleEmitterData data, WorldPosition worldPosition)
        {
            ParticleViewer = particleViewer;
            EmitterData = data;
            GraphicsDevice = ParticleViewer.Viewer.GraphicsDevice;
            Vertices = new ParticleVertex[EmitterData.MaxParticles * VerticesPerParticle];
            VertexDeclaration = new VertexDeclaration(ParticleVertex.VertexStride, ParticleVertex.VertexElements);
            VertexBuffer = new DynamicVertexBuffer(GraphicsDevice, VertexDeclaration, EmitterData.MaxParticles * VerticesPerParticle, BufferUsage.WriteOnly);
            IndexBuffer = InitIndexBuffer(GraphicsDevice, EmitterData.MaxParticles * IndicesPerParticle);

            InitialSpeed = data.InitialDirection.Length();
            ParticlesPerSecond = 0;
            ParticleDuration = 3;
            ParticleColor = data.Color;

            SpriteCount = EmitterData.AtlasHorizontalTiles * EmitterData.AtlasVerticalTiles;

            WorldPosition = worldPosition;

            // Initialize the particle accumulator to a random value to de-sync particle emitters from eachother
            AccumulatedParticles = -(float)Viewer.Random.NextDouble() * 5.0f;
        }

        void VertexBuffer_ContentLost()
        {
            VertexBuffer.SetData(0, Vertices, 0, Vertices.Length, ParticleVertex.VertexStride, SetDataOptions.NoOverwrite);
        }

        static IndexBuffer InitIndexBuffer(GraphicsDevice graphicsDevice, int numIndices)
        {
            var indices = new ushort[numIndices];
            var index = 0;
            for (var i = 0; i < numIndices; i += IndicesPerParticle)
            {
                indices[i] = (ushort)index;
                indices[i + 1] = (ushort)(index + 1);
                indices[i + 2] = (ushort)(index + 2);

                indices[i + 3] = (ushort)(index + 2);
                indices[i + 4] = (ushort)(index + 3);
                indices[i + 5] = (ushort)(index);

                index += VerticesPerParticle;
            }
            var indexBuffer = new IndexBuffer(graphicsDevice, typeof(ushort), numIndices, BufferUsage.WriteOnly);
            indexBuffer.SetData(indices);
            return indexBuffer;
        }

        public float EmitSize
        {
            get { return EmitterData.NozzleDiameterM; }
        }

        void RetireActiveParticles(float currentTime)
        {
            while (FirstActiveParticle != FirstNewParticle)
            {
                int vertex = FirstActiveParticle * VerticesPerParticle;
                float expiry = Vertices[vertex].InitialVelocity_EndTime.W;

                // Stop as soon as we find the first particle which hasn't expired.
                if (expiry > currentTime)
                    break;

                // Expire particle.
                Vertices[vertex].StartPosition_StartTime.W = (float)DrawCounter;
                FirstActiveParticle = (FirstActiveParticle + 1) % EmitterData.MaxParticles;
            }
        }

        void ForceRetireParticles(int count)
        {
            for (int i = 0; i < count; i++)
            {
                int NextActiveParticle = (FirstActiveParticle + 1) % EmitterData.MaxParticles;

                // Don't try to clear so many particles that we start clearing the newest ones
                if (NextActiveParticle == FirstNewParticle)
                    break;

                int vertex = FirstActiveParticle * VerticesPerParticle;

                Vertices[vertex].StartPosition_StartTime.W = (float)DrawCounter;
                FirstActiveParticle = NextActiveParticle;
            }
        }

        void FreeRetiredParticles()
        {
            while (FirstRetiredParticle != FirstActiveParticle)
            {
                var vertex = FirstRetiredParticle * VerticesPerParticle;
                var age = DrawCounter - (int)Vertices[vertex].StartPosition_StartTime.W;

                // Stop as soon as we find the first expired particle which hasn't been expired for at least 2 'ticks'.
                if (age < 2)
                    break;

                FirstRetiredParticle = (FirstRetiredParticle + 1) % EmitterData.MaxParticles;
            }
        }

        int GetCountFreeParticles()
        {
            var nextFree = (FirstFreeParticle + 1) % EmitterData.MaxParticles;

            if (nextFree <= FirstRetiredParticle)
                return FirstRetiredParticle - nextFree;

            return (EmitterData.MaxParticles - nextFree) + FirstRetiredParticle;
        }

        public void Update(float currentTimeS, ElapsedTime elapsedTime)
        {
            if (ParticlesPerSecond > 0)
            {
                float emitSpeedMpS = InitialSpeed * EmitterData.SpeedFactor;
                Color emitColor = ParticleColor;
                emitColor.A = (byte)(ParticleColor.A * EmitterData.Opacity);

                // Limit particle spawn rate to try and prevent overfilling the particle buffer
                // This should only be needed when the particle spawn rate is visually excessive
                float maxParticlesPerSecond = (EmitterData.MaxParticles * 0.9f) / (ParticleDuration * (1.0f + EmitterData.LifetimeVariationFactor));
                float effectiveParticlesPerSecond = Math.Min(ParticlesPerSecond * EmitterData.RateFactor, maxParticlesPerSecond);

                // Momentary Infinity/NaN values can occur, treat these as 0
                if (!float.IsFinite(effectiveParticlesPerSecond))
                    effectiveParticlesPerSecond = 0;

                // To reduce particles appearing as individual puffs, prevent rate from going too low
                float desiredParticlesPerSecond = Math.Min(ParticleViewer.EmissionHoleM2 / ParticleViewer.ParticleVolumeM3, maxParticlesPerSecond);
                if (effectiveParticlesPerSecond > 0 && desiredParticlesPerSecond > effectiveParticlesPerSecond)
                {
                    // Emit more particles at a lower opacity to compensate (limit opacity used to no less than 1)
                    byte adjustedOpacity = (byte)MathHelper.Max((int)(emitColor.A * effectiveParticlesPerSecond / desiredParticlesPerSecond), 1);
                    float relativeOpacity = (float)emitColor.A / (float)adjustedOpacity;
                    emitColor.A = adjustedOpacity;
                    effectiveParticlesPerSecond *= relativeOpacity;
                }

                AccumulatedParticles += elapsedTime.ClockSeconds * effectiveParticlesPerSecond;

                int maxNewParticles = GetCountFreeParticles() - (int)(EmitterData.MaxParticles * 0.025f);

                // We are low on free particles, always try to leave a free buffer of about 2.5% of the total
                if (AccumulatedParticles > maxNewParticles)
                    ForceRetireParticles((int)AccumulatedParticles);
                else // Otherwise, only clear out expired particles
                    RetireActiveParticles(currentTimeS);
                FreeRetiredParticles();

                AccumulatedParticles = Math.Min(AccumulatedParticles, GetCountFreeParticles());

                int numToBeEmitted = (int)Math.Floor(AccumulatedParticles);

                if (numToBeEmitted > 0)
                {
                    Matrix transform = WorldPosition.XNAMatrix;
                    transform.Translation = Vector3.Zero; // Only want rotation data for this step

                    // Final velocity should rotate with the attached train car, but only about the Y axis
                    transform.Decompose(out _, out Quaternion rotY, out _);
                    rotY.X = 0;
                    rotY.Z = 0;
                    rotY.Normalize();

                    float emitTimeS = currentTimeS - elapsedTime.ClockSeconds;

                    float deltaTimeS = elapsedTime.ClockSeconds / AccumulatedParticles;

                    // Amount by which particles initially expand depends on particle speed; faster particles expand more due to 'high pressure' at exhaust
                    float speedIntensity = (float)Math.Sqrt(emitSpeedMpS);
                    float initialExpansion = speedIntensity * EmitterData.InitialExpansionFactor;

                    for (int i = 0; i < numToBeEmitted; i++)
                    {
                        emitTimeS += deltaTimeS;

                        int nextFreeParticle = (FirstFreeParticle + 1) % EmitterData.MaxParticles;
                        int vertex = FirstFreeParticle * VerticesPerParticle;
                        int texture = Viewer.Random.Next(SpriteCount); // Randomizes particle texture to any texture on the sheet.

                        Vector3 positionM = EmitterData.PositionM;

                        Vector3 initialVelocityMpS = EmitterData.InitialDirection * emitSpeedMpS;
                        Vector3 finalVelocityMpS = EmitterData.FinalVelocityMpS;

                        float rotSpeedRadpS = EmitterData.RotationVariation;
                        float initialRotRad = rotSpeedRadpS > 0 ? 2.0f * (float)(Viewer.Random.NextDouble() * Math.PI) : 0;

                        float durationS = ParticleDuration * EmitterData.LifetimeFactor;

                        float settlingS = EmitterData.SettlingFactor;

                        // Apply randomization to particle behavior
                        positionM.X += ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.PositionVariationM.X;
                        positionM.Y += ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.PositionVariationM.Y;
                        positionM.Z += ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.PositionVariationM.Z;

                        initialVelocityMpS.X += ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.InitialDirectionVariation.X * emitSpeedMpS;
                        initialVelocityMpS.Y += ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.InitialDirectionVariation.Y * emitSpeedMpS;
                        initialVelocityMpS.Z += ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.InitialDirectionVariation.Z * emitSpeedMpS;

                        finalVelocityMpS.X += ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.FinalVelocityVariationMpS.X;
                        finalVelocityMpS.Y += ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.FinalVelocityVariationMpS.Y;
                        finalVelocityMpS.Z += ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.FinalVelocityVariationMpS.Z;

                        rotSpeedRadpS *= ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f;

                        durationS *= 1 + ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.LifetimeVariationFactor;

                        settlingS += ((float)Viewer.Random.NextDouble() - 0.5f) * 2.0f * EmitterData.SettlingVariationFactor;

                        positionM = Vector3.Transform(positionM, transform) + WorldPosition.XNAMatrix.Translation;

                        // Interpolate the position of the particle in-between frames
                        positionM -= ParentVelocity * (currentTimeS - emitTimeS);

                        initialVelocityMpS = Vector3.TransformNormal(initialVelocityMpS, transform);
                        finalVelocityMpS = Vector3.Transform(finalVelocityMpS, rotY);

                        // Add on velocity of attached object (eg: train car)
                        initialVelocityMpS += ParentVelocity;

                        // Add wind speed (not randomized here)
                        finalVelocityMpS.X += ParticleViewer.Viewer.Simulator.Weather.WindInstantaneousSpeedMpS * ParticleViewer.Viewer.Simulator.Weather.WindInstantaneousDirection.X * EmitterData.WindEffect;
                        finalVelocityMpS.Z += ParticleViewer.Viewer.Simulator.Weather.WindInstantaneousSpeedMpS * ParticleViewer.Viewer.Simulator.Weather.WindInstantaneousDirection.Y * EmitterData.WindEffect;

                        // Speed at which particles slow down depends on change in particle speed; faster particles slow down faster due to 'drag' from speed difference
                        settlingS /= speedIntensity / 5.0f + 1.0f; // Note: The / 5 is largely arbitrary, chosen to give results that look good

                        for (var j = 0; j < VerticesPerParticle; j++)
                        {
                            Vertices[vertex + j].StartPosition_StartTime = new Vector4(positionM, emitTimeS);
                            Vertices[vertex + j].InitialVelocity_EndTime = new Vector4(initialVelocityMpS, emitTimeS + durationS);
                            Vertices[vertex + j].TargetVelocity_TargetTime = new Vector4(finalVelocityMpS, settlingS);
                            Vertices[vertex + j].TileXY_Vertex_ID = new Vector4(WorldPosition.TileX, WorldPosition.TileZ, j, texture);
                            Vertices[vertex + j].Size_Rotation = new Vector4(initialExpansion, EmitterData.ExpansionSpeed, initialRotRad, rotSpeedRadpS);
                            Vertices[vertex + j].Color = emitColor;
                        }

                        FirstFreeParticle = nextFreeParticle;
                    }

                    // Remove emitted particles from the accumulator, with some randomness to keep emitters out of sync
                    AccumulatedParticles -= numToBeEmitted + ((float)Viewer.Random.NextDouble() * 0.05f);
                }
            }
            else // Skip most processing if emitter is currently inactive
            {
                RetireActiveParticles(currentTimeS);
                FreeRetiredParticles();
            }
        }

        void AddNewParticlesToVertexBuffer()
        {
            if (FirstNewParticle < FirstFreeParticle)
            {
                var numParticlesToAdd = FirstFreeParticle - FirstNewParticle;
                VertexBuffer.SetData(FirstNewParticle * ParticleVertex.VertexStride * VerticesPerParticle, Vertices, FirstNewParticle * VerticesPerParticle, numParticlesToAdd * VerticesPerParticle, ParticleVertex.VertexStride, SetDataOptions.NoOverwrite);
            }
            else
            {
                var numParticlesToAddAtEnd = EmitterData.MaxParticles - FirstNewParticle;
                VertexBuffer.SetData(FirstNewParticle * ParticleVertex.VertexStride * VerticesPerParticle, Vertices, FirstNewParticle * VerticesPerParticle, numParticlesToAddAtEnd * VerticesPerParticle, ParticleVertex.VertexStride, SetDataOptions.NoOverwrite);
                if (FirstFreeParticle > 0)
                    VertexBuffer.SetData(0, Vertices, 0, FirstFreeParticle * VerticesPerParticle, ParticleVertex.VertexStride, SetDataOptions.NoOverwrite);
            }

            FirstNewParticle = FirstFreeParticle;
        }

        public bool HasParticlesToRender()
        {
            return FirstActiveParticle != FirstFreeParticle;
        }

        public override void Draw(GraphicsDevice graphicsDevice)
        {
            if (VertexBuffer.IsContentLost)
                VertexBuffer_ContentLost();

            if (FirstNewParticle != FirstFreeParticle)
                AddNewParticlesToVertexBuffer();

            if (HasParticlesToRender())
            {
                graphicsDevice.Indices = IndexBuffer;
                graphicsDevice.SetVertexBuffer(VertexBuffer);

                if (FirstActiveParticle < FirstFreeParticle)
                {
                    var numParticles = FirstFreeParticle - FirstActiveParticle;
                    // thread safe clause
                    if (numParticles > 0)
                        graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, baseVertex: 0, startIndex: FirstActiveParticle * IndicesPerParticle, primitiveCount: numParticles * PrimitivesPerParticle);
                }
                else
                {
                    var numParticlesAtEnd = EmitterData.MaxParticles - FirstActiveParticle;
                    if (numParticlesAtEnd > 0)
                        graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, baseVertex: 0, startIndex: FirstActiveParticle * IndicesPerParticle, primitiveCount: numParticlesAtEnd * PrimitivesPerParticle);
                    if (FirstFreeParticle > 0)
                        graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, baseVertex: 0, startIndex: 0, primitiveCount: FirstFreeParticle * PrimitivesPerParticle);
                }
            }

            DrawCounter++;
        }
    }

    public class ParticleEmitterMaterial : Material
    {
        public Texture2D Texture;

        IEnumerator<EffectPass> ShaderPasses;

        public ParticleEmitterMaterial(Viewer viewer, string textureName)
            : base(viewer, null)
        {
            Texture = viewer.TextureManager.Get(textureName, true);
            ShaderPasses = Viewer.MaterialManager.ParticleEmitterShader.Techniques["ParticleEmitterTechnique"].Passes.GetEnumerator();
        }

        public override void SetState(GraphicsDevice graphicsDevice, Material previousMaterial)
        {
            var shader = Viewer.MaterialManager.ParticleEmitterShader;
            if (Viewer.Settings.UseMSTSEnv == false)
                shader.LightVector = Viewer.World.Sky.SolarDirection;
            else
                shader.LightVector = Viewer.World.MSTSSky.mstsskysolarDirection; 

            graphicsDevice.BlendState = BlendState.NonPremultiplied;
            graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
        }

        public override void Render(GraphicsDevice graphicsDevice, IEnumerable<RenderItem> renderItems, ref Matrix XNAViewMatrix, ref Matrix XNAProjectionMatrix)
        {
            var shader = Viewer.MaterialManager.ParticleEmitterShader;

            ShaderPasses.Reset();
            while (ShaderPasses.MoveNext())
            {
                foreach (var item in renderItems)
                {
                    // Note: This is quite a hack. We ideally should be able to pass this through RenderItem somehow.
                    shader.CameraTileXY = new Vector2(item.XNAMatrix.M21, item.XNAMatrix.M22);
                    shader.CurrentTime = item.XNAMatrix.M11;

                    var emitter = (ParticleEmitterPrimitive)item.RenderPrimitive;
                    shader.EmitSize = emitter.EmitSize;
                    shader.Texture = Texture;
                    shader.TextureAtlasSizeXY = new Vector2(emitter.EmitterData.AtlasHorizontalTiles, emitter.EmitterData.AtlasVerticalTiles);
                    shader.SetMatrix(Matrix.Identity, ref XNAViewMatrix, ref XNAProjectionMatrix);
                    ShaderPasses.Current.Apply();
                    item.RenderPrimitive.Draw(graphicsDevice);
                }
            }
        }

        public override void ResetState(GraphicsDevice graphicsDevice)
        {
            graphicsDevice.BlendState = BlendState.Opaque;
            graphicsDevice.DepthStencilState = DepthStencilState.Default;
        }

        public override bool GetBlending()
        {
            return true;
        }

        public override void Mark()
        {
            Viewer.TextureManager.Mark(Texture);
            base.Mark();
        }
    }
}
