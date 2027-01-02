// COPYRIGHT 2009 - 2024 by the Open Rails project.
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

using Microsoft.Xna.Framework;
using System;

namespace Orts.Simulation.Physics
{
    /// <summary>
    /// Shared physics helpers for train collisions and derailments.
    /// </summary>
    public static class CollisionDerailmentPhysics
    {
        public const float SafeCouplingMaxSpeedMpS = 3.0f;
        public const float EndOfTrackCrashSpeedMpS = 2.5f;
        public const float MisalignedSwitchDerailSpeedMpS = 2.0f;

        /// <summary>
        /// Computes the non-negative closing speed (m/s) at the point of contact between two trains.
        /// </summary>
        public static float ComputeClosingSpeedMpS(float drivenSpeedMpS, float otherSpeedMpS, bool drivenRear, bool otherRear)
        {
            float closing;
            if (!drivenRear && otherRear)
            {
                // Driven front -> other rear (same track orientation)
                closing = drivenSpeedMpS - otherSpeedMpS;
            }
            else if (!drivenRear && !otherRear)
            {
                // Driven front -> other front (head-on)
                closing = drivenSpeedMpS + otherSpeedMpS;
            }
            else if (drivenRear && !otherRear)
            {
                // Driven rear -> other front (same track orientation)
                closing = otherSpeedMpS - drivenSpeedMpS;
            }
            else
            {
                // Driven rear -> other rear (tail-to-tail)
                closing = -(drivenSpeedMpS + otherSpeedMpS);
            }
            return Math.Max(0.0f, closing);
        }

        /// <summary>
        /// Computes the post-impact velocity (m/s, in driven train's orientation) for a 1D inelastic collision.
        /// </summary>
        public static float ComputeInelasticImpactSpeedMpS(float mass1Kg, float speed1MpS, float mass2Kg, float speed2MpS, bool sameDirection)
        {
            float totalMass = mass1Kg + mass2Kg;
            if (totalMass <= 0.0f)
                return 0.0f;
            float signedOther = sameDirection ? speed2MpS : -speed2MpS;
            return (mass1Kg * speed1MpS + mass2Kg * signedOther) / totalMass;
        }

        /// <summary>
        /// Computes how many cars from the point of impact should derail for a given closing speed.
        /// </summary>
        public static int ComputeDerailedCarCount(float impactSpeedMpS, int availableCars)
        {
            if (impactSpeedMpS <= 0.0f || availableCars <= 0)
                return 0;

            int count = 1;
            if (impactSpeedMpS >= 8.0f)
                count = 2;
            if (impactSpeedMpS >= 14.0f)
                count = 3;
            if (impactSpeedMpS >= 22.0f)
                count = 2 + (int)(impactSpeedMpS / 8.0f);

            return Math.Min(availableCars, Math.Min(8, count));
        }

        /// <summary>
        /// Computes a normalized derailment pose severity factor in [0.55, 1.5].
        /// </summary>
        public static float ComputeDerailSeverity(float impactSpeedMpS)
        {
            return MathHelper.Clamp(0.55f + (Math.Abs(impactSpeedMpS) / 22.0f), 0.55f, 1.5f);
        }
    }
}
