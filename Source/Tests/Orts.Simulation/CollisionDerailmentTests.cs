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
using Orts.Simulation.Physics;
using Orts.Simulation.RollingStocks;
using ORTS.Settings;
using System;
using Xunit;

namespace Tests.Orts.Simulation
{
    public class CollisionDerailmentTests
    {
        private sealed class StubTrainCar : TrainCar
        {
            public StubTrainCar() : base()
            {
                CarID = "0 - 1";
                MassKG = 50000f;
                CarLengthM = 15f;
            }
        }

        [Fact]
        public void ComputeClosingSpeed_AllOrientations()
        {
            // Driven front hits other rear moving slower -> positive closing
            Assert.Equal(12f, CollisionDerailmentPhysics.ComputeClosingSpeedMpS(20f, 8f, drivenRear: false, otherRear: true), 3);
            // Driven front moving slower than other rear -> 0 closing (separating)
            Assert.Equal(0f, CollisionDerailmentPhysics.ComputeClosingSpeedMpS(5f, 10f, drivenRear: false, otherRear: true), 3);
            // Head-on front-to-front
            Assert.Equal(25f, CollisionDerailmentPhysics.ComputeClosingSpeedMpS(15f, 10f, drivenRear: false, otherRear: false), 3);
            // Driven rear backing into other front
            Assert.Equal(14f, CollisionDerailmentPhysics.ComputeClosingSpeedMpS(-10f, 4f, drivenRear: true, otherRear: false), 3);
            // Tail-to-tail backing into each other
            Assert.Equal(18f, CollisionDerailmentPhysics.ComputeClosingSpeedMpS(-10f, -8f, drivenRear: true, otherRear: true), 3);
        }

        [Fact]
        public void ComputeInelasticImpactSpeed_ConservesMomentum()
        {
            float v = CollisionDerailmentPhysics.ComputeInelasticImpactSpeedMpS(100000f, 10f, 100000f, 0f, sameDirection: true);
            Assert.Equal(5f, v, 3);

            float headOnEqual = CollisionDerailmentPhysics.ComputeInelasticImpactSpeedMpS(100000f, 10f, 100000f, 10f, sameDirection: false);
            Assert.Equal(0f, headOnEqual, 3);

            Assert.Equal(0f, CollisionDerailmentPhysics.ComputeInelasticImpactSpeedMpS(0f, 10f, 0f, 10f, sameDirection: true), 3);
        }

        [Fact]
        public void ComputeDerailedCarCount_ScalesAndClamps()
        {
            Assert.Equal(0, CollisionDerailmentPhysics.ComputeDerailedCarCount(0f, 10));
            Assert.Equal(0, CollisionDerailmentPhysics.ComputeDerailedCarCount(10f, 0));
            Assert.Equal(1, CollisionDerailmentPhysics.ComputeDerailedCarCount(4f, 10));
            Assert.Equal(2, CollisionDerailmentPhysics.ComputeDerailedCarCount(10f, 10));
            Assert.Equal(3, CollisionDerailmentPhysics.ComputeDerailedCarCount(16f, 10));
            Assert.Equal(2, CollisionDerailmentPhysics.ComputeDerailedCarCount(30f, 2));
            Assert.Equal(8, CollisionDerailmentPhysics.ComputeDerailedCarCount(80f, 20));
        }

        [Fact]
        public void TrainCarDerail_AppliesPoseAndTransformsWorldMatrix()
        {
            var car = new StubTrainCar();
            Assert.False(car.HasDerailed);

            AssertWarnings.Matching("Car 0 - 1 derailed", () => car.Derail("test collision", 1.0f, lateralSign: 1));
            Assert.True(car.HasDerailed);
            Assert.True(car.DerailExpected);
            Assert.Equal("test collision", car.DerailReason);
            Assert.True(car.DerailLateralOffsetM > 0f);
            Assert.True(car.DerailVerticalOffsetM < 0f);
            Assert.True(car.DerailPoseProgress > 0f);

            car.UpdateDerailmentVisuals(2.0f);
            Assert.Equal(1.0f, car.DerailPoseProgress, 3);

            car.WorldPosition.XNAMatrix = Matrix.Identity;
            car.ApplyDerailmentMatrix();

            Assert.NotEqual(Matrix.Identity, car.WorldPosition.XNAMatrix);
            Assert.True(car.WorldPosition.XNAMatrix.Translation.X > 0.5f);
            Assert.True(car.WorldPosition.XNAMatrix.Translation.Y < -0.1f);
        }

        [Fact]
        public void UserSettings_CollisionAndDerailmentEnabledByDefault()
        {
            var defaults = new UserSettings(Array.Empty<string>());
            Assert.True(defaults.CollisionAndDerailment);
        }
    }
}
