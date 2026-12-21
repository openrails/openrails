// COPYRIGHT 2022 by the Open Rails project.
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


using System;
using Microsoft.Xna.Framework;
using ORTS.Common;

namespace Orts.Simulation.RollingStocks.SubSystems.PowerTransmissions
{
    public class InductionMotor : ElectricMotor
    {
        /// <summary>
        /// Slip speed at nominal speed and torque
        /// </summary>
        public float SlipConstantRadpS;
        /// <summary>
        /// Maximum angular speed of the motor
        /// </summary>
        public float EngineMaxSpeedRadpS;
        /// <summary>
        /// Factor to convert wheel speed to motor angular speed
        /// </summary>
        protected float LinToAngFactor;
        /// <summary>
        /// Frequency of the driving electric field
        /// </summary>
        public float DriveSpeedRadpS;
        /// <summary>
        /// Target torque output of the electric controller
        /// </summary>
        public float DriveTorqueNm;
        /// <summary>
        /// Maximum torque
        /// </summary>
        public float MaxTorqueNm;
        /// <summary>
        /// Indicates whether the motor is controlled by a variable-frequency ondulator
        /// </summary>
        public bool VariableFrequencyDrive = true;

        public InductionMotor(Axle axle, MSTSLocomotive locomotive) : base(axle, locomotive)
        {
        }
        public override void Initialize()
        {
            base.Initialize();
        }
        protected override double GetTorqueNm(double speedRadpS)
        {
            if (DriveTorqueNm == 0) return 0;
            float normalizedTorque = DriveTorqueNm / MaxTorqueNm;
            float slipPercent = (float)(DriveSpeedRadpS - speedRadpS) / SlipConstantRadpS;
            float tmp = slipPercent / normalizedTorque;
            return MaxTorqueNm * 2 * slipPercent / (1 + tmp * tmp);
        }
        public override void Update(float timeSpan)
        {
            LinToAngFactor = TransmissionRatio / AxleConnected.WheelRadiusM;
            EngineMaxSpeedRadpS = Locomotive.MaxSpeedMpS * LinToAngFactor;
            MaxTorqueNm = Locomotive.MaxForceN * AxleConnected.TractiveForceFraction / LinToAngFactor / TransmissionEfficiency;
            SlipConstantRadpS = EngineMaxSpeedRadpS * 0.03f; // Assuming 3% slip at max speed

            if (VariableFrequencyDrive)
            {
                float optimalSlipSpeedRadpS = DriveTorqueNm / MaxTorqueNm * SlipConstantRadpS;
                DriveSpeedRadpS = (float)AxleConnected.AxleSpeedMpS * LinToAngFactor + optimalSlipSpeedRadpS;
            }
            else
            {
                if (DriveTorqueNm > 0) DriveSpeedRadpS = EngineMaxSpeedRadpS;
                else if (DriveTorqueNm < 0) DriveSpeedRadpS = -EngineMaxSpeedRadpS;
            }
            base.Update(timeSpan);
        }
        public void SetTargetForceN(float forceN)
        {
            DriveTorqueNm = forceN / LinToAngFactor / TransmissionEfficiency;
        }
    }
}
