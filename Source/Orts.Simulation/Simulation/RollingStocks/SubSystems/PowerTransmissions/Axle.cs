// COPYRIGHT 2011 by the Open Rails project.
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
//
// Debug for Adhesion
//#define DEBUG_ADHESION

using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using ORTS.Common;
using Orts.Parsers.Msts;
using static Orts.Simulation.RollingStocks.MSTSLocomotive;
using static Orts.Simulation.RollingStocks.SubSystems.PowerTransmissions.Axle;

namespace Orts.Simulation.RollingStocks.SubSystems.PowerTransmissions
{
    /// <summary>
    /// Axle drive type to determine an input and solving method for axles
    /// </summary>
    public enum AxleDriveType
    {
        /// <summary>
        /// Without any drive
        /// </summary>
        NotDriven = 0,
        /// <summary>
        /// Traction motor connected through gearbox to axle
        /// </summary>
        MotorDriven = 1,
        /// <summary>
        /// Simple force driven axle
        /// </summary>
        ForceDriven = 2
    }

    /// <summary>
    /// Sums individual axle values to create a total value
    /// </summary>

    public class Axles : ISubSystem<Axles>
    {
        /// <summary>
        /// List of axles
        /// </summary>
        public List<Axle> AxleList = new List<Axle>();
        /// <summary>
        /// Number of axles
        /// </summary>
        public int Count { get { return AxleList.Count; } }
        /// <summary>
        /// Reference to the car
        /// </summary>
        protected readonly TrainCar Car;

        /// <summary>
        /// Get total axle out force with brake and friction force substracted
        /// </summary>
        public float AxleMotiveForceN
        {
            get
            {
                float forceN = 0;
                foreach (var axle in AxleList)
                {
                    forceN += axle.AxleMotiveForceN;
                }
                return forceN;
            }
        }
        /// <summary>
        /// Get total axle out power with brake and friction substracted
        /// </summary>
        public float AxleMotivePowerW
        {
            get
            {
                float powerW = 0;
                foreach (var axle in AxleList)
                {
                    powerW += axle.AxleMotivePowerW;
                }
                return powerW;
            }
        }
        /// <summary>
        /// Get total axle out force due to braking
        /// </summary>
        public float AxleBrakeForceN
        {
            get
            {
                float forceN = 0;
                foreach (var axle in AxleList)
                {
                    forceN += axle.AxleBrakeForceN;
                }
                return forceN;
            }
        }
        /// <summary>
        /// Get total axle out force due to friction
        /// </summary>
        public float AxleFrictionForceN
        {
            get
            {
                float forceN = 0;
                foreach (var axle in AxleList)
                {
                    forceN += axle.AxleFrictionForceN;
                }
                return forceN;
            }
        }
        /// <summary>
        /// Get total axle out force
        /// </summary>
        public float AxleForceN
        {
            get
            {
                float forceN = 0;
                foreach (var axle in AxleList)
                {
                    forceN += axle.AxleForceN;
                }
                return forceN;
            }
        }
        /// <summary>
        /// Get total axle out power
        /// </summary>
        public float AxlePowerW
        {
            get
            {
                float powerW = 0;
                foreach (var axle in AxleList)
                {
                    powerW += axle.AxlePowerW;
                }
                return powerW;
            }
        }
        /// <summary>
        /// Get total axle in force
        /// </summary>
        public float DriveForceN
        {
            get
            {
                float forceN = 0;
                foreach (var axle in AxleList)
                {
                    forceN += axle.DriveForceN;
                }
                return forceN;
            }
        }
        /// <summary>
        /// Get total axle in power
        /// </summary>
        public float DrivePowerW
        {
            get
            {
                float powerW = 0;
                foreach (var axle in AxleList)
                {
                    powerW += axle.DrivePowerW;
                }
                return powerW;
            }
        }
        public bool IsWheelSlip
        {
            get
            {
                foreach (var axle in AxleList)
                {
                    if (axle.IsWheelSlip) return true;
                }
                return false;
            }
        }
        public bool IsWheelSlipWarning
        {
            get
            {
                foreach (var axle in AxleList)
                {
                    if (axle.IsWheelSlipWarning) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Get wheel slip status for the whole engine, ie whenever one axle is in slip 
        /// </summary>
        public bool HuDIsWheelSlip
        {
            get
            {
                foreach (var axle in AxleList)
                {
                    if (axle.HuDIsWheelSlip) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Get most restrictive slip control force fraction
        /// </summary>
        public float SlipControlFraction
        {
            get
            {
                float slipControl = 1.0f;
                foreach (var axle in AxleList)
                {
                    if (axle.SlipControlFraction < slipControl) slipControl = axle.SlipControlFraction;
                }
                return slipControl;
            }
        }
        /// <summary>
        /// Get total drive force limitation as imposed by slip control
        /// </summary>
        public float SlipControlForceN
        {
            get
            {
                float forceN = 0;
                foreach (var axle in AxleList)
                {
                    forceN += axle.SlipControlForceN;
                }
                return forceN;
            }
        }

        public int NumOfSubstepsPS
        {
            get
            {
                int sub = 0;
                foreach (var axle in AxleList)
                {
                    if (axle.NumOfSubstepsPS > sub) sub = axle.NumOfSubstepsPS;
                }
                return sub;
            }
        }
        public float SlipSpeedMpS
        {
            get
            {
                float speed = 0;
                foreach (var axle in AxleList)
                {
                    if (Math.Abs(axle.SlipSpeedMpS) > speed) speed = axle.SlipSpeedMpS;
                }
                return speed;
            }
        }
        public float SlipSpeedPercent
        {
            get
            {
                float slip = 0;
                foreach (var axle in AxleList)
                {
                    if (Math.Abs(axle.SlipSpeedPercent) > slip) slip = axle.SlipSpeedPercent;
                }
                return slip;
            }
        }
        public float SlipDerivationPercentpS
        {
            get
            {
                float slip = 0;
                foreach (var axle in AxleList)
                {
                    if (Math.Abs(axle.SlipDerivationPercentpS) > slip) slip = axle.SlipDerivationPercentpS;
                }
                return slip;
            }
        }
        public Axles(TrainCar car)
        {
            Car = car;
        }
        public Axle this[int i]
        {
            get { return AxleList[i]; }
            set { AxleList[i] = value; }
        }
        public void Add(Axle axle)
        {
            AxleList.Add(axle);
        }

        /// <summary>
        /// Parses all the parameters within the ENG file
        /// </summary>
        /// <param name="stf">reference to the ENG file reader</param>
        public void Parse(string lowercasetoken, STFReader stf)
        {
            switch (lowercasetoken)
            {
                case "wagon(ortsadhesion(wheelset":
                    AxleList.Clear();
                    stf.MustMatch("(");
                    stf.ParseBlock(
                        new[] {
                            new STFReader.TokenProcessor(
                                "axle",
                                () => {
                                    var axle = new Axle(Car);
                                    AxleList.Add(axle);
                                    axle.Parse(stf);
                                }
                            )
                        });
                    if (AxleList.Count == 0)
                        throw new InvalidDataException("Wheelset block with no axles");
                    break;
            }
        }
        public void Copy(Axles other)
        {
            AxleList = new List<Axle>();
            foreach (var ax in other.AxleList)
            {
                var axle = new Axle(Car);
                axle.Copy(ax);
                AxleList.Add(axle);
            }
        }

        public void Initialize()
        {
            int numForce = 0;
            int numMotor = 0;
            foreach (var axle in AxleList)
            {
                if (!(Car is MSTSLocomotive)) axle.DriveType = AxleDriveType.NotDriven;
                else if (axle.DriveType == AxleDriveType.ForceDriven) numForce++;
                else if (axle.DriveType == AxleDriveType.MotorDriven) numMotor++;
            }
            float totalDriveWheelWeightKg = 0;
            float totalWheelWeightKg = 0;
            foreach (var axle in AxleList)
            {
                if (numMotor > 0 && axle.DriveType == AxleDriveType.ForceDriven) axle.DriveType = AxleDriveType.NotDriven;
                else if (axle.DriveType == AxleDriveType.ForceDriven) axle.TractiveForceFraction = 1.0f / numForce;
                else if (axle.DriveType == AxleDriveType.MotorDriven) axle.TractiveForceFraction = 1.0f / numMotor;
                int numDriven = numMotor > 0 ? numMotor : numForce;
                int numNotDriven = AxleList.Count - numDriven;
                var locomotive = Car as MSTSLocomotive;
                if (locomotive != null)
                {
                    if (axle.DriveType != AxleDriveType.NotDriven)
                    {
                        if (axle.WheelWeightKg <= 0) axle.WheelWeightKg = locomotive.DrvWheelWeightKg / numDriven;
                        if (axle.NumWheelsetAxles <= 0) axle.NumWheelsetAxles = locomotive.LocoNumDrvAxles / numDriven;
                        if (axle.WheelRadiusM <= 0) axle.WheelRadiusM = locomotive.DriverWheelRadiusM;
                    }

                    // Set default type of axle rail traction selected
                    if (axle.AxleRailTractionType == AxleRailTractionTypes.Unknown)
                    {
                        axle.AxleRailTractionType = AxleRailTractionTypes.Adhesion;

                        if ( locomotive.Simulator.Settings.VerboseConfigurationMessages)
                            Trace.TraceInformation("LocomotiveAxleRailDriveType set to Default value of {0}", axle.AxleRailTractionType);
                    }

                    // Set default slip detection behavior if not configured
                    if (axle.SlipWarningThresholdPercent < 0)
                        axle.SlipWarningThresholdPercent = 70.0f;
                    if (axle.SlipDetectionThresholdPercent < 0)
                    {
                        if (locomotive.SlipControlSystem == SlipControlType.Full)
                            axle.SlipDetectionThresholdPercent = 130.0f;
                        else
                            axle.SlipDetectionThresholdPercent = 100.0f;
                    }

                    // Due to imprecision in the axle model, wheel slip may be detected when the wheels have yet to lose grip,
                    // so a threshold is set to ignore all slips below a certain duration as those are likely false alarms
                    if (locomotive.EngineType == TrainCar.EngineTypes.Steam)
                    {
                        // Because of the irregular force produced by steam locomotives,
                        // a longer threshold is used to ignore situations like quarter-slips
                        // Warning threshold is shorter to inform player when quarter-slips happen
                        if (axle.SlipDetectionDelayS < 0)
                            axle.SlipDetectionDelayS = 1.0f;
                        if (axle.SlipCorrectionDelayS < 0)
                            axle.SlipCorrectionDelayS = 1.0f;

                        axle.SlipWarningDelayS = 0.5f;
                    }
                    else
                    {
                        // Diesel and electric locomotives have a threshold time set
                        // just long enough to ignore artificial slip indications
                        if (axle.SlipDetectionDelayS < 0)
                            axle.SlipDetectionDelayS = 0.25f;
                        if (axle.SlipCorrectionDelayS < 0)
                            axle.SlipCorrectionDelayS = 0.25f;

                        axle.SlipWarningDelayS = 0.25f;
                    }
                    if (axle.SlipAlertDelayS < 0)
                        axle.SlipAlertDelayS = 0;
                }
                if (axle.DriveType == AxleDriveType.NotDriven)
                {
                    var wagon = Car as MSTSWagon;
                    if (axle.WheelWeightKg <= 0)
                    {
                        if (locomotive != null) axle.WheelWeightKg = Math.Max((Car.MassKG - locomotive.DrvWheelWeightKg) / numNotDriven, 500);
                        else axle.WheelWeightKg = Car.MassKG / numNotDriven;
                    }
                    if (axle.NumWheelsetAxles <= 0) axle.NumWheelsetAxles = Math.Max(Car.GetWagonNumAxles() / numNotDriven, 1);
                    if (axle.WheelRadiusM <= 0) axle.WheelRadiusM = wagon.WheelRadiusM;
                }
                if (axle.InertiaKgm2 <= 0) axle.InertiaKgm2 = (Car as MSTSWagon).AxleInertiaKgm2 / AxleList.Count;
                if (axle.WheelFlangeAngleRad <= 0) axle.WheelFlangeAngleRad = Car.MaximumWheelFlangeAngleRad;
                if (axle.AxleWeightN <= 0) axle.AxleWeightN = 9.81f * axle.WheelWeightKg;  //remains fixed for diesel/electric locomotives, but varies for steam locomotives
                if (axle.DampingNs <= 0) axle.DampingNs = axle.WheelWeightKg / 1000.0f;
                if (axle.FrictionN <= 0) axle.FrictionN = axle.WheelWeightKg / 1000.0f;

                if (axle.DriveType != AxleDriveType.NotDriven) totalDriveWheelWeightKg += axle.WheelWeightKg;
                totalWheelWeightKg += axle.WheelWeightKg;

                // if values have not been configured in the ENG axle block, read from the locomotive/wagon file
                if (axle.brakingCogRead == false && (axle.AxleRailTractionType == AxleRailTractionTypes.Rack || axle.AxleRailTractionType == AxleRailTractionTypes.Rack ))
                {
                    axle.BrakingCogWheelFitted = Car.BrakeCogWheelFitted;
                }
            }
            foreach (var axle in AxleList)
            {
                var locomotive = Car as MSTSLocomotive;
                if (axle.DriveType == AxleDriveType.NotDriven)
                {
                    axle.BrakeForceFraction = locomotive == null || !locomotive.DriveWheelOnlyBrakes ? axle.WheelWeightKg / totalWheelWeightKg : 0;
                }
                else
                {
                    axle.BrakeForceFraction = axle.WheelWeightKg / (locomotive != null && locomotive.DriveWheelOnlyBrakes ? totalDriveWheelWeightKg : totalWheelWeightKg);
                }
                axle.Initialize();
            }
        }

        public void InitializeMoving()
        {
            foreach (var axle in AxleList)
            {
                axle.TrainSpeedMpS = Car.SpeedMpS;
                axle.InitializeMoving();
            }
        }
        /// <summary>
        /// Saves status of each axle on the list
        /// </summary>
        /// <param name="outf"></param>
        public void Save(BinaryWriter outf)
        {
            outf.Write(AxleList.Count);
            foreach (var axle in AxleList)
                axle.Save(outf);
        }

        /// <summary>
        /// Restores status of each axle on the list
        /// </summary>
        /// <param name="inf"></param>
        public void Restore(BinaryReader inf)
        {
            int count = inf.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                if (i >= AxleList.Count)
                {
                    AxleList.Add(new Axle(Car));
                    AxleList[i].Initialize();
                }
                AxleList[i].Restore(inf);
            }
        }

        /// <summary>
        /// switch between Polach and Pacha adhesion calculation
        /// </summary>
        public static bool UsePolachAdhesion = false; // "static" so there's only one value in the program.
        public bool PreviousUsePolachAdhesion = false; // Keep a note for each Axles so that we can tell if it changed.

        /// <summary>
        /// Updates each axle on the list
        /// </summary>
        /// <param name="elapsedSeconds">Time span within the simulation cycle</param>
        public void Update(float elapsedSeconds)
        {
            UsePolachAdhesion = AdhesionPrecision.PrecisionLevel == AdhesionPrecision.AdhesionPrecisionLevel.High;
            foreach (var axle in AxleList)
            {
                if (UsePolachAdhesion != PreviousUsePolachAdhesion) // There's been a transition
                {
                    axle.AxleSpeedMpS = axle.TrainSpeedMpS; // So the transition doesn't cause a wheelslip
                }
                axle.Update(elapsedSeconds);
            }
            PreviousUsePolachAdhesion = UsePolachAdhesion;
        }

        /// <summary>
        /// Sets the total axles drive force to the given tractive effort value,
        /// automatically correcting for direction of travel, presence of motors, etc.
        /// Force should be positive if in the direction of the reverser.
        /// </summary>
        /// <param name="forceN">Traction force to be applied to axles, positive if in reverser direction.</param>
        public void ApplyTractionForce(float forceN)
        {
            foreach (Axle axle in AxleList)
                axle.ApplyTractionForce(forceN * axle.TractiveForceFraction);
        }

        /// <summary>
        /// Sets the total axles drive force to the given dynamic brake effort value,
        /// automatically correcting for direction of travel, presence of motors, etc.
        /// Force should be positive if against the direction of motion.
        /// </summary>
        /// <param name="forceN">Dynamic brake force to be applied to axles, positive if braking.</param>
        public void ApplyDynamicBrakeForce(float forceN)
        {
            foreach (Axle axle in AxleList)
                axle.ApplyDynamicBrakeForce(forceN * axle.TractiveForceFraction);
        }

        /// <summary>
        /// Sets the total axles drive force to the given value,
        /// automatically correcting for presence of motors.
        /// Force should be positive if in the direction the locomotive is facing,
        /// negative if against the direction the locomotive is facing.
        /// </summary>
        /// <param name="forceN">Drive force to be applied to axles, positive if forward.</param>
        public void SetDriveForce(float forceN)
        {
            foreach (Axle axle in AxleList)
                axle.SetDriveForce(forceN * axle.TractiveForceFraction);
        }

        /// <summary>
        /// Updates the behavior of the wheel slip control system on each of the locomotive's axles.
        /// The wheel slip control system, depending on the style equipped, influences the locomotive control
        /// system to reduce tractive effort/dynamic brake effort demand in order to control wheel slip.
        /// Returns the tractive effort/dynamic brake effort demanded by the wheel slip control system.
        /// </summary>
        /// <param name="targetForceN">The tractive effort the locomotive is attempting to output, without considering slip control.</param>
        /// <param name="slipSystem">The type of slip control system used by the locomotive.</param>
        /// <param name="elapsedClockSeconds">Simulation delta time.</param>
        /// <param name="useRampRates">(Optional) true if the locomotive has ramp rates defined to control rate of force change.</param>
        /// <returns>The tractive effort the locomotive should attempt to output after considering slip control.</returns>
        public float UpdateSlipControl(float targetForceN, SlipControlType slipSystem, float elapsedClockSeconds, bool useRampRates = false)
        {
            // Keep track of the most limiting slip force
            float slipControlForceN = targetForceN;

            foreach (Axle axle in AxleList)
            {
                float axleSlipControlForceN = axle.UpdateSlipControl(targetForceN * axle.TractiveForceFraction, slipSystem, elapsedClockSeconds, useRampRates);
                // Convert this axle's individual force limit to equivalent locomotive force limit
                axleSlipControlForceN /= axle.TractiveForceFraction;

                if (Math.Abs(axleSlipControlForceN) < Math.Abs(slipControlForceN))
                    slipControlForceN = axleSlipControlForceN;
            }

            return slipControlForceN;
        }

        public List<Axle>.Enumerator GetEnumerator()
        {
            return AxleList.GetEnumerator();
        }

        public static class AdhesionPrecision  // "static" so all "Axles" share the same level of precision
        {
            public enum AdhesionPrecisionLevel
            {
                /// <summary>
                /// Initial level uses Polach algorithm
                /// </summary>
                High = 0,
                /// <summary>
                /// Low-performance PCs use Pacha's algorithm
                /// </summary>
                Low = 1,
                /// <summary>
                /// After frequent transitions, low-performance PCs are locked to Pacha's algorithm
                /// </summary>
                LowLocked = 2
            }

            // Adjustable limits
            const float LowerLimitS = 1.0f / 60.0f; // 60 fps simulation speed
            const float UpperLimitS = 1.0f / 30.0f; // 30 fps simulation speed
            const double IntervalBetweenChangesLimitS = 1 * 60; // Prevent rapid cycling between precision levels
            const double IntervalBetweenDowngradesLimitS = 5 * 60; // Locks in low precision if < 5 mins between downgrades

            public static AdhesionPrecisionLevel PrecisionLevel = AdhesionPrecisionLevel.High;
            static double TimeOfLatestChange = 0 - (IntervalBetweenChangesLimitS - 5); // Starts at -55 sec, allows changes after 5 seconds
            static double TimeOfLatestDowngrade = 0 - IntervalBetweenDowngradesLimitS; // Starts at -5 mins, prevents forcing low adhesion immediately

            /// <summary>
            /// Sets the level of precision of the advanced adhesion system between "high" (Polach model; high
            /// performance cost but high physical accuracy) and "low" (Pacha model; moderate performance cost but lower
            /// accuracy) depending on the current simulation performance (if simulation seems to be struggling, drop
            /// to low quality).
            /// </summary>
            /// <param name="elapsedSeconds">Current simulation time step</param>
            /// <param name="updateSeconds">Time required for simulation to complete an update, may be less than <paramref name="elapsedSeconds"/></param>
            /// <param name="gameTime">The elapsed time in-game since the simulation started</param>
            public static void UpdateAxlePrecision(float elapsedSeconds, float updateSeconds, double gameTime)
            {
                switch (PrecisionLevel)
                {
                    case AdhesionPrecisionLevel.High:
                        // Only switch to low precision if ALL update rate is low AND the updater process is
                        // at high load (90%+ of frame time is update time) AND it has been some time since
                        // the previous precision change

                        if (updateSeconds > UpperLimitS && updateSeconds > elapsedSeconds * 0.9f && gameTime - TimeOfLatestChange > IntervalBetweenChangesLimitS)
                        {
                            float simulationFrameRate = 1 / updateSeconds;
                            double timeSincePreviousDowngradeS = gameTime - TimeOfLatestDowngrade;

                            if (timeSincePreviousDowngradeS < IntervalBetweenDowngradesLimitS)
                            {
                                // If a switch from high to low precision happens too rapidly, that indicates excessive load
                                // from the axle model, lock it to low precision
                                TimeOfLatestDowngrade = gameTime;
                                TimeOfLatestChange = gameTime;
                                Trace.TraceInformation($"At {gameTime:F0} secs, advanced adhesion model switched to low precision permanently after {timeSincePreviousDowngradeS:F0} secs since previous switch (less than limit of {IntervalBetweenDowngradesLimitS})");
                                PrecisionLevel = AdhesionPrecisionLevel.LowLocked;
                            }
                            else
                            {
                                TimeOfLatestDowngrade = gameTime;
                                TimeOfLatestChange = gameTime;
                                Trace.TraceInformation($"At {gameTime:F0} secs, advanced adhesion model switched to low precision after low simulation rate {simulationFrameRate:F1} below limit {1 / UpperLimitS:F0}");
                                PrecisionLevel = AdhesionPrecisionLevel.Low;
                            }
                        }
                        break;
                    case AdhesionPrecisionLevel.Low:
                        // Only switch to high precision if ALL update rate is ok AND the updater process
                        // is underloaded (70%- of frame time is update time) AND it has been some time
                        // since the previous precision change

                        if (elapsedSeconds > 0 // When debugging step by step, elapsedSeconds == 0, so test for that
                            && updateSeconds < LowerLimitS && updateSeconds < elapsedSeconds * 0.7f && gameTime - TimeOfLatestChange > IntervalBetweenChangesLimitS)
                        {
                            var simulationFrameRate = 1 / updateSeconds;
                            TimeOfLatestChange = gameTime;
                            Trace.TraceInformation($"At {gameTime:F0} secs, advanced adhesion model switched to high precision after high simulation rate {simulationFrameRate:F1} above limit {1 / LowerLimitS:F0}");
                            PrecisionLevel = AdhesionPrecisionLevel.High;
                        }
                        break;
                    case AdhesionPrecisionLevel.LowLocked:
                        // Stop considering changes in precision if locked to low adhesion
                        break;
                }
            }

            /// <summary>
            /// Restores adhesion precision to its initial state
            /// </summary>
            /// <param name="gameTime">The elapsed time in-game since the simulation started</param>
            public static void Reset(double gameTime)
            {
                PrecisionLevel = AdhesionPrecisionLevel.High;

                TimeOfLatestChange = gameTime - (IntervalBetweenChangesLimitS - 5); // Starts at 55 sec in the past, allows changes after 5 seconds
                TimeOfLatestDowngrade = gameTime - IntervalBetweenDowngradesLimitS; // Set to 5 mins in the past, prevents forcing low adhesion immediately
            }
        }
    }


    /// <summary>
    /// Axle class by Matej Pacha (c)2011, University of Zilina, Slovakia (matej.pacha@kves.uniza.sk)
    /// The class is used to manage and simulate axle forces considering adhesion problems.
    /// Basic configuration:
    ///  - Motor generates motive torque what is converted into a motive force (through gearbox)
    ///    or the motive force is passed directly to the DriveForce property
    ///  - With known TrainSpeed the Update(timeSpan) method computes a dynamic model of the axle
    ///     - additional (optional) parameters are weather conditions and correction parameter
    ///  - Finally an output motive force is stored into the AxleForce
    ///  
    /// Every computation within Axle class uses SI-units system with xxxxxUUU unit notation
    /// </summary>
    public class Axle : ISubSystem<Axle>
    {
        public int NumOfSubstepsPS { get; set; }

        /// <summary>
        /// Contribution of this axle to the total tractive force
        /// </summary>
        public float TractiveForceFraction;

        /// <summary>
        /// The relative amount of force this axle is allowed by
        /// the slip control system to output
        /// </summary>
        public float SlipControlFraction = 1.0f;

        /// <summary>
        /// The absolute amount of drive force this axle is allowed by
        /// the slip control system to output
        /// </summary>
        public float SlipControlForceN;
        /// <summary>
        /// Contribution of this axle to the total brake force
        /// </summary>
        public float BrakeForceFraction;

        /// <summary>
        /// Positive only brake force to the individual axle, in Newtons
        /// </summary>
        public float BrakeRetardForceN;

        /// <summary>
        /// Positive only damping force to the axle, in Newton-second
        /// </summary>
        public float DampingNs;

        int count;

        /// <summary>
        /// Positive only friction force to the axle, in Newtons
        /// </summary>
        public float FrictionN;

        /// <summary>
        /// Axle drive type covered by DriveType interface
        /// </summary>
        public AxleDriveType DriveType;

        /// <summary>
        /// Axle drive represented by a motor, covered by ElectricMotor interface
        /// </summary>
        ElectricMotor motor;
        /// <summary>
        /// Read/Write Motor drive parameter.
        /// With setting a value the totalInertiaKgm2 is updated
        /// </summary>
        public ElectricMotor Motor
        {
            set
            {
                motor = value;
                DriveType = motor != null ? AxleDriveType.MotorDriven : AxleDriveType.ForceDriven;
                switch(DriveType)
                {
                    case AxleDriveType.MotorDriven:
                        totalInertiaKgm2 = inertiaKgm2 + motor.TransmissionRatio * motor.TransmissionRatio * motor.InertiaKgm2;
                        break;
                    default:
                        totalInertiaKgm2 = inertiaKgm2;
                        break;
                }
            }
            get
            {
                return motor;
            }

        }
        /// <summary>
        /// Drive force used to pass the force directly to the axle without gearbox, in Newtons
        /// </summary>
        public float DriveForceN;
        public float DrivePowerW => DriveForceN * (float)AxleSpeedMpS;

        /// <summary>
        /// Sum of inertia over all axle conected rotating mass, in kg.m^2
        /// </summary>
        float totalInertiaKgm2;

        /// <summary>
        /// Axle inertia covered by InertiaKgm2 interface, in kg.m^2
        /// </summary>
        float inertiaKgm2;
        /// <summary>
        /// Read/Write positive non zero only axle inertia, in kg.m^2
        /// By setting this parameter the totalInertiaKgm2 is updated
        /// Throws exception when zero or negative value is passed
        /// </summary>
        public float InertiaKgm2
        {
            set
            {
                if (value <= 0.0)
                    throw new NotSupportedException("Inertia must be greater than zero");
                
                inertiaKgm2 = value;
                switch (DriveType)
                {
                    case AxleDriveType.NotDriven:
                        break;
                    case AxleDriveType.MotorDriven:
                        totalInertiaKgm2 = inertiaKgm2 + motor.TransmissionRatio * motor.TransmissionRatio * motor.InertiaKgm2;
                        break;
                    case AxleDriveType.ForceDriven:
                        totalInertiaKgm2 = inertiaKgm2;
                        break;
                    default:
                        totalInertiaKgm2 = inertiaKgm2;
                        break;
                }
            }
            get 
            {
                return inertiaKgm2;
            }
        }

        /// <summary>
        /// Pre-calculation of r^2/I
        /// </summary>
        float forceToAccelerationFactor;

        /// <summary>
        /// Pre-calculation of slip characteristics at 0 slip speed
        /// </summary>
        double axleStaticForceN;

        /// <summary>
        /// Radius of wheels connected to axle
        /// </summary>
        public float WheelRadiusM;

        /// <summary>
        /// Wheel number
        /// </summary>
  //      public int NumberWheelAxles;

        /// <summary>
        /// Wheel mass parameter in kilograms
        /// </summary>
        public float WheelWeightKg;

        /// <summary>
        /// Initial Wheel mass parameter in kilograms, is the reference against which the dynamic wheel weight is calculated.
        /// </summary>
        public float InitialDrvWheelWeightKg;
        
        /// <summary>
        /// Flange angle wheels connected to axle
        /// </summary>
        public float WheelFlangeAngleRad;

        /// <summary>
        /// Gauge of Track
        /// </summary>
        public float WheelDistanceGaugeM;

        /// <summary>
        /// Radius of Track Curve
        /// </summary>
        public float CurrentCurveRadiusM;

        /// <summary>
        /// Gradient of Track
        /// </summary>
        public float CurrentElevationPercent;

        /// <summary>
        /// Force on axle due to gradient of track
        /// </summary>
        public float AxleGradientForceN;

        /// <summary>
        /// Bogie Rigid Wheel Base - distance between wheel in the bogie
        /// </summary>
        public float BogieRigidWheelBaseM;

        /// <summary>
        /// Number of axles in group of wheels, in some instance this might be a mix of drive and non-drive axles
        /// </summary>
        public float NumWheelsetAxles;

        /// <summary>
        /// Static adhesion coefficient, as given by Curtius-Kniffler formula
        /// </summary>
        public float AdhesionLimit;

        /// <summary>
        /// Indicates whether the axle is running on a rack railway
        /// </summary>
        public bool IsRackRailway;

        /// <summary>
        /// Indicates whether the axle is operating on a rack railway
        /// </summary>
        public bool IsRackRailwayOperational;

        /// <summary>
        /// Gear factor to increase drive force if rack locomotive
        /// </summary>
        public float CogWheelGearFactor;

        /// <summary>
        /// Indicates that a Cog wheel is fitted to the axle set to provide better braking on rack railways
        /// </summary>
        public bool BrakingCogWheelFitted;
        public bool brakingCogRead = false;

        /// <summary>
        /// Indicates the type of traction that the axle has with the track, which determines the method of calculating 
        /// the drive force and adhesion limit for the axle
        /// </summary>
        public enum AxleRailTractionTypes
        {
            Unknown,
            Rack,           // axle has may have a cog wheel, but is not necessarily running on a rack railway
            Rack_Adhesion,  // axles has a cog wheel and adhesion wheels on same axle
            Adhesion       // defaults to adhesion
        }

        public AxleRailTractionTypes AxleRailTractionType;


        /// <summary>
        /// Static adhesion coefficient, as given by Curtius-Kniffler formula, at zero speed, ie UMax
        /// </summary>
        public float CurtiusKnifflerZeroSpeed;

        /// <summary>
        /// Wheel adhesion as calculated by Polach
        /// </summary>
        public float WheelAdhesion;

        /// <summary>
        /// Maximum wheel adhesion as calculated by Polach at the slip threshold speed
        /// </summary>
        public float MaximumWheelAdhesion;

        /// <summary>
        /// Correction parameter of adhesion, it has proportional impact on adhesion limit
        /// Should be set to 1.0 for most cases
        /// </summary>
        public float AdhesionK = 0.7f;

        /// <summary>
        /// Axle speed value, in metric meters per second
        /// </summary>
        public double AxleSpeedMpS { get; set; }

        /// <summary>
        /// Axle speed value from the previous iteration
        /// </summary>
        public double PreviousAxleSpeedMpS { get; set; }

        /// <summary>
        /// Axle angular position in radians
        /// </summary>
        public double AxlePositionRad { get; private set; }

        /// <summary>
        /// Read only axle force value, in Newtons
        /// </summary>
        public float AxleForceN { get; private set; }
        public float AxlePowerW => AxleForceN * (float)AxleSpeedMpS;
        /// <summary>
        /// Component of the total axle out force caused by motional forces (drive force and inertia)
        /// </summary>
        public float AxleMotiveForceN { get; protected set; }
        public float AxleMotivePowerW => AxleMotiveForceN * (float)AxleSpeedMpS;
        /// <summary>
        /// Component of the total axle out force caused by brake force
        /// </summary>
        public float AxleBrakeForceN { get; protected set; }
        public float AxleBrakePowerW => AxleBrakeForceN * (float)AxleSpeedMpS;
        /// <summary>
        /// Component of the total axle out force caused by rolling friction and heat dissipated at the wheel-rail interface
        /// </summary>
        public float AxleFrictionForceN { get; protected set; }
        public float AxleFrictionPowerW => AxleFrictionForceN * (float)AxleSpeedMpS;

        /// <summary>
        /// Read/Write axle weight parameter in Newtons
        /// </summary>
        public float AxleWeightN;

        /// <summary>
        /// Read/Write train speed parameter in metric meters per second
        /// </summary>
        public float TrainSpeedMpS;

        /// <summary>
        /// Wheel slip detection
        /// Is true when wheel slip is being detected (after considering delays in slip detection system)
        /// </summary>
        public bool IsWheelSlip { get; private set; }

        /// <summary>
        /// Wheel slip indication
        /// Is true when wheel slip should be shown on HUD and in cab
        /// </summary>
        public bool HuDIsWheelSlip { get; private set; }
        float WheelSlipTimerS;
        float WheelSlipAlertTimerS;
        public float SlipDetectionDelayS;
        public float SlipAlertDelayS;
        public float SlipCorrectionDelayS;

        /// <summary>
        /// Wheelslip threshold value used to indicate maximal effective slip
        /// - its value is computed as a maximum of slip function
        ///   maximum can be found as a derivation f'(dV) = 0
        /// </summary>
        public float WheelSlipThresholdMpS = 0.01f;
        /// <summary>
        /// If the wheel slip threshold is below this value, the Polach integrator
        /// may diverge, so a different method should be used
        /// </summary>
        public const float MinWheelSlipThresholdMpS = 0.01f;

        /// <summary>
        /// Determines the maximum axle adhesion (MaximumWheelAdhesion) at the current conditions,
        /// as well as the slip speed that causes this level of adhesion (WheelSlipThresholdMpS)
        /// using Newton's method, falling back to the bisection algorithm if Newton's method fails.
        /// </summary>
        public void ComputeWheelSlipThresholdMpS()
        {
            // Goal: Determine the slip speed that causes the largest adhesion
            // Not feasible to determine analytically, determine iteratively
            // Newton's method (technically secant method). We use the previous wheel slip threshold as the initial guess
            double nextSlipMpS = WheelSlipThresholdMpS;

            // Assumption: Slip threshold should remain within the range of 0 to 5 m/s
            // values outside this range are assumed to be in error, or are caused by very
            // unusual rolling stock
            double minSlipThresholdMpS = 0;
            double maxSlipThresholdMpS = 5;

            // We have to find the zero of the derivative of adhesion curve
            // i.e. the point where slope changes from positive (adhesion region)
            // to negative (slip region), this is done by inspecting the slope of
            // the derivative (the second derivative) 
            double dx = 0.001;
            int remainingIterations = 10;

            double currentSlipMpS;
            double currentAdhesion;
            double firstDerivative;
            double secondDerivative;

            do
            {
                // next estimate for slip = current estimate for slip - (first derivative of adhesion at current estimate) / (second derivative of adhesion at current estimate)
                currentSlipMpS = nextSlipMpS;
                // Our "f(x)" is the adhesion at a slip speed of x, ie: f(x) = SlipCharacteristicsPolach(x)
                currentAdhesion = SlipCharacteristicsPolach(currentSlipMpS, false);
                // Estimate for first derivative: f'(x) ~ f(x+dx) - f(x)
                firstDerivative = SlipCharacteristicsPolach(currentSlipMpS + dx, false) - currentAdhesion;
                // Estimate for second derivative: f''(x) ~ f'(x+dx) - f'(x-dx) = f'(x) - [f(x) - f(x-dx)]
                secondDerivative = firstDerivative - (currentAdhesion - SlipCharacteristicsPolach(currentSlipMpS - dx, false));

                // Update bounds based on current derivative
                // Positive derivative indicates current slip is too low, set as new minimum
                if (currentSlipMpS > minSlipThresholdMpS && firstDerivative > 0)
                    minSlipThresholdMpS = currentSlipMpS;
                // Negative derivative indicates current slip is too high, set as new maximum
                if (currentSlipMpS < maxSlipThresholdMpS && firstDerivative < 0)
                    maxSlipThresholdMpS = currentSlipMpS;

                nextSlipMpS = currentSlipMpS - (firstDerivative / secondDerivative) * dx;

                if (secondDerivative >= 0 || nextSlipMpS < minSlipThresholdMpS || nextSlipMpS > maxSlipThresholdMpS)
                {
                    // If Newton's method fails to converge (indicated by positive second derivative,
                    // or by estimate escaping the bounds, recalculate using bisection algorithm
                    BisectionComputeWheelSlipThresholdMpS(minSlipThresholdMpS, maxSlipThresholdMpS);
                    return;
                }
            }
            while (Math.Abs(nextSlipMpS - currentSlipMpS) > 0.001 && --remainingIterations > 0);

            MaximumWheelAdhesion = (float)SlipCharacteristicsPolach(nextSlipMpS);
            WheelSlipThresholdMpS = (float)nextSlipMpS;
        }

        /// <summary>
        /// Determines the maximum axle adhesion (MaximumWheelAdhesion) at the current conditions,
        /// as well as the slip speed that causes this level of adhesion (WheelSlipThresholdMpS)
        /// using the bisection algorithm.
        /// </summary>
        /// <param name="lowerSlipMpS">The lower bound of slip speed for the algorithm</param>
        /// <param name="upperSlipMpS">The upper bound of slip speed for the algorithm</param>
        public void BisectionComputeWheelSlipThresholdMpS(double lowerSlipMpS = 0, double upperSlipMpS = 5)
        {
            // Goal: Determine the slip speed that causes the largest adhesion
            // Not feasible to determine analytically, determine iteratively
            // Bisection algorithm.

            double lowerAdhesion = SlipCharacteristicsPolach(lowerSlipMpS, false);
            double upperAdhesion = SlipCharacteristicsPolach(upperSlipMpS, false);
            // We have to find the zero of the derivative of adhesion curve
            // i.e. the point where slope changes from positive (adhesion region)
            // to negative (slip region)
            double dx = 0.001;
            double lowerDerivative = SlipCharacteristicsPolach(lowerSlipMpS + dx, false) - lowerAdhesion;
            double upperDerivative = SlipCharacteristicsPolach(upperSlipMpS + dx, false) - upperAdhesion;

            if (lowerDerivative * upperDerivative > 0)
            {
                // If sign does not change, bisection fails
                if (lowerDerivative > 0) // Max adhesion is somewhere above the upper threshold
                {
                    MaximumWheelAdhesion = (float)upperAdhesion;
                    WheelSlipThresholdMpS = (float)upperSlipMpS;
                }
                else // Max adhesion is somewhere below the lower threshold
                {
                    MaximumWheelAdhesion = (float)lowerAdhesion;
                    WheelSlipThresholdMpS = (float)lowerSlipMpS;
                }
                return;
            }

            double middleSlipMpS;
            double middleAdhesion;
            double middleDerivative;

            while (Math.Abs(upperSlipMpS - lowerSlipMpS) > 0.005)
            {
                middleSlipMpS = (lowerSlipMpS + upperSlipMpS) / 2;
                middleAdhesion = SlipCharacteristicsPolach(middleSlipMpS, false);
                middleDerivative = SlipCharacteristicsPolach(middleSlipMpS + dx, false) - middleAdhesion;
                if (lowerDerivative * middleDerivative > 0)
                {
                    lowerAdhesion = middleAdhesion;
                    lowerSlipMpS = middleSlipMpS;
                    lowerDerivative = middleDerivative;
                }
                else
                {
                    upperAdhesion = middleAdhesion;
                    upperSlipMpS = middleSlipMpS;
                }
            }
            MaximumWheelAdhesion = (float)((lowerAdhesion + upperAdhesion) / 2);
            WheelSlipThresholdMpS = (float)((lowerSlipMpS + upperSlipMpS) / 2);
        }

        /// <summary>
        /// Wheelslip warning indication
        /// - is true when SlipSpeedMpS is greater than zero and 
        ///   SlipSpeedPercent is greater than SlipWarningThresholdPercent in both directions,
        ///   otherwise is false
        /// </summary>
        public bool IsWheelSlipWarning { get; private set; }
        float WheelSlipWarningTimerS;
        public float SlipWarningDelayS;

        /// <summary>
        /// Read only slip speed value in metric meters per second
        /// - computed as a substraction of axle speed and train speed
        /// </summary>
        public float SlipSpeedMpS
        {
            get
            {
                return Math.Abs((float)(AxleSpeedMpS - TrainSpeedMpS));
            }
        }

        /// <summary>
        /// Read only relative slip speed value, in percent
        /// - the value is relative to WheelSlipThreshold value
        /// </summary>
        public float SlipSpeedPercent
        {
            get
            {
                var temp = (SlipSpeedMpS / Math.Max(WheelSlipThresholdMpS, MinWheelSlipThresholdMpS)) * 100.0f;
                if (float.IsNaN(temp)) temp = 0;//avoid NaN on HuD display when first starting OR
                return Math.Abs(temp);
            }
        }

        /// <summary>
        /// Percentage of wheelslip (different models use different observables to calculate it)
        /// </summary>
        public float SlipPercent;

        /// <summary>
        /// Slip speed rate of change value, in metric (meters per second) per second
        /// </summary>
        protected float slipDerivationMpSS;
        /// <summary>
        /// Slip speed memorized from previous iteration
        /// </summary>
        protected float PreviousSlipSpeedMpS;
        /// <summary>
        /// Read only slip speed rate of change, in metric (meters per second) per second
        /// </summary>
        public float SlipDerivationMpSS
        {
            get
            {
                return slipDerivationMpSS;
            }
        }

        /// <summary>
        /// Relative slip rate of change
        /// </summary>
        protected float slipDerivationPercentpS;
        /// <summary>
        /// Relative slip speed from previous iteration
        /// </summary>
        protected float PreviousSlipPercent;
        /// <summary>
        /// Read only relative slip speed rate of change, in percent per second
        /// </summary>
        public float SlipDerivationPercentpS
        {
            get
            {
                return slipDerivationPercentpS;
            }
        }

        // Variables stored between frames for the axle integrator
        double IntegratorError;
        int WaitBeforeChangingRate;

        /// <summary>
        /// Read/Write relative slip speed warning threshold value, in percent of maximal effective slip
        /// </summary>
        public float SlipWarningThresholdPercent { set; get; }

        /// <summary>
        /// Read/Write relative slip speed detection threshold value, in percent of maximal effective slip
        /// </summary>
        public float SlipDetectionThresholdPercent { set; get; }

        PolachCalculator Polach;

        public List<string> AnimatedParts = new List<string>();

        public readonly TrainCar Car;

        /// <summary>
        /// Nonparametric constructor of Axle class instance
        /// - sets motor parameter to null
        /// - sets axle DriveType to ForceDriven
        /// - updates totalInertiaKgm2 parameter
        /// </summary>
        public Axle(TrainCar car)
        {
            Car = car;
            DriveType = AxleDriveType.ForceDriven;
            totalInertiaKgm2 = inertiaKgm2;
            Polach = new PolachCalculator(this);
        }
        public void Initialize()
        {
            motor?.Initialize();
        }
        public void InitializeMoving()
        {
            AxleSpeedMpS = TrainSpeedMpS;
            motor?.InitializeMoving();
        }
        public void Parse(STFReader stf)
        {
            stf.MustMatch("(");
            while (!stf.EndOfBlock())
            {
                switch (stf.ReadItem().ToLower())
                {
                    case "brakingcogwheelfitted":
                        BrakingCogWheelFitted = stf.ReadBoolBlock(false);
                        brakingCogRead = true;
                        break;
                    case "ortsradius":
                        WheelRadiusM = stf.ReadFloatBlock(STFReader.UNITS.Distance, null);
                        break;
                    case "ortsflangeangle":
                        WheelFlangeAngleRad = stf.ReadFloatBlock(STFReader.UNITS.Angle, null);
                        break;
                    case "numberwheelsetaxles":
                        NumWheelsetAxles = stf.ReadIntBlock(null);
                        break;
                    case "ortsinertia":
                        InertiaKgm2 = stf.ReadFloatBlock(STFReader.UNITS.RotationalInertia, null);
                        break;
                    case "weight":
                        WheelWeightKg = stf.ReadFloatBlock(STFReader.UNITS.Mass, null);
                        AxleWeightN = 9.81f * WheelWeightKg;
                        break;
                    case "animatedparts":
                        foreach (var part in stf.ReadStringBlock("").ToUpper().Replace(" ", "").Split(','))
                        {
                            if (part != "") AnimatedParts.Add(part);
                        }
                        break;
                    case "axlerailtractiontype":
                     //   stf.MustMatch("(");
                        var locomotiveTractionType = stf.ReadStringBlock("");
                        try
                        {
                            AxleRailTractionType = (AxleRailTractionTypes)Enum.Parse(typeof(AxleRailTractionTypes), locomotiveTractionType);
                        }
                        catch
                        {
                                STFException.TraceWarning(stf, "Assumed unknown Locomotive drive type " + locomotiveTractionType);
                        }
                        break;
                    case "(":
                        stf.SkipRestOfBlock();
                        break;
                }
            }
        }
        public void Copy(Axle other)
        {
            BrakingCogWheelFitted = other.BrakingCogWheelFitted;
            brakingCogRead = other.brakingCogRead;
            WheelRadiusM = other.WheelRadiusM;
            WheelFlangeAngleRad = other.WheelFlangeAngleRad;
            NumWheelsetAxles = other.NumWheelsetAxles;
            InertiaKgm2 = other.InertiaKgm2;
            WheelWeightKg = other.WheelWeightKg;
            AxleWeightN = other.AxleWeightN;
            AxleRailTractionType = other.AxleRailTractionType;
            AnimatedParts.Clear();
            AnimatedParts.AddRange(other.AnimatedParts);
        }

        /// <summary>
        /// Restores the game state.
        /// </summary>
        /// <param name="inf">The save stream to read from.</param>
        public void Restore(BinaryReader inf)
        {
            PreviousAxleSpeedMpS = inf.ReadDouble();
            PreviousSlipPercent = inf.ReadSingle();
            PreviousSlipSpeedMpS = inf.ReadSingle();
            AxleForceN = inf.ReadSingle();
            AxleSpeedMpS = inf.ReadDouble();
            NumOfSubstepsPS = inf.ReadInt32();
            IntegratorError = inf.ReadDouble();
        }

        /// <summary>
        /// Save the game state.
        /// </summary>
        /// <param name="outf">The save stream to write to.</param>
        public void Save(BinaryWriter outf)
        {
            outf.Write(PreviousAxleSpeedMpS);
            outf.Write(PreviousSlipPercent);
            outf.Write(PreviousSlipSpeedMpS);
            outf.Write(AxleForceN);
            outf.Write(AxleSpeedMpS);
            outf.Write(NumOfSubstepsPS);
            outf.Write(IntegratorError);
        }

        /// <summary>
        /// Compute variation in axle dynamics. Calculates axle speed, axle angular position and in/out forces.
        /// </summary>
        public (double accelMpSS, double angSpeedRadpS, double driveForceN, double axleMotiveForceN, double axleBrakeForceN, double axleFrictionForceN) GetAxleMotionVariation(double axleSpeedMpS, double elapsedClockSeconds)
        {
            if (double.IsNaN(axleSpeedMpS)) axleSpeedMpS = 0; // TODO: axleSpeedMpS should always be a number, find the cause of the NaN
            double slipSpeedMpS = axleSpeedMpS - TrainSpeedMpS;
            // Compute force transmitted to rail according to adhesion curves
            double axleOutForceN;

            if (Axles.UsePolachAdhesion)
            {
                axleOutForceN = Math.Sign(slipSpeedMpS) * AxleGradientForceN * SlipCharacteristicsPolach(slipSpeedMpS);
            }
            else
            {
                axleOutForceN = AxleGradientForceN * SlipCharacteristicsPacha((float)axleSpeedMpS - TrainSpeedMpS, TrainSpeedMpS, AdhesionK, AdhesionLimit);
            }

            // Compute force produced by the engine
            double axleInForceN = 0;
            if (DriveType == AxleDriveType.ForceDriven)
                axleInForceN = DriveForceN;
            else if (DriveType == AxleDriveType.MotorDriven)
                axleInForceN = motor.GetAxleTorqueNm(axleSpeedMpS / WheelRadiusM) / WheelRadiusM;

            double frictionForceN = FrictionN + DampingNs * Math.Abs(slipSpeedMpS); // Rolling friction
            double totalFrictionForceN = BrakeRetardForceN + frictionForceN; // Dissipative forces: they will never increase wheel speed
            double internalForceN = axleInForceN - Math.Sign(axleSpeedMpS) * totalFrictionForceN; // All forces except rail
            double accelerationMpSS = (internalForceN - axleOutForceN) * forceToAccelerationFactor; // Resulting acceleration from the sum of all forces (including rail)
            // Rail force is divided in 3 components: due to engine (motive), brake and axle friction
            // Usually only the total rail force is relevant for train physics, split in 3 for debug (HUD) purposes
            // However, distinguishing between motive and frictional forces is required to start from 0 speed, as motion force must exceed friction losses, otherwise speed stays at 0
            double axleMotiveForceN = axleInForceN;
            double axleBrakeForceN = BrakeRetardForceN;
            // Case when axle speed == 0, drive+rail forces must overcome friction to start moving the wheel
            // For Polach, axleOutForceN is bad-behaved for low train speeds. Thus, for low speeds, since axle speed == 0 in this clause, consider out force to be zero. Otherwise use the real out force.
            if (Math.Abs(axleInForceN - (axleStaticForceN > 0 && Math.Abs(slipSpeedMpS) < 0.001 ? 0 : axleOutForceN)) < totalFrictionForceN && (Math.Abs(axleSpeedMpS) < 0.001 || Math.Sign(axleSpeedMpS + accelerationMpSS * elapsedClockSeconds) != Math.Sign(axleSpeedMpS)))
            {
                // Require that wheel speed stays at 0
                accelerationMpSS = -axleSpeedMpS / elapsedClockSeconds;
                // The car can also start moving when braked if external forces (e.g. gravity, coupler) overcome the static adhesion coefficient
                // Ensure that axle static friction never exceeds the adhesion coefficient, so the car will start moving even when wheels are stuck
                if (Math.Abs(slipSpeedMpS) < 0.1f)
                {
                    axleBrakeForceN = Math.Min(BrakeRetardForceN, Math.Max(MaximumWheelAdhesion * AxleGradientForceN - frictionForceN + Math.Abs(axleInForceN), 0));
                    return (accelerationMpSS, axleSpeedMpS / WheelRadiusM, axleInForceN, axleMotiveForceN, axleBrakeForceN, frictionForceN);
                }
            }
            // In the static adhesion regime (low speeds for Polach formula), unless the static adhesion coefficient is exceeded,
            // all forces (including rail output force) are balanced, so slip speed stays at 0
            else if (Math.Abs(internalForceN) < axleStaticForceN
                    && (Math.Abs(slipSpeedMpS) < 0.001 || Math.Sign(slipSpeedMpS) != Math.Sign(slipSpeedMpS + accelerationMpSS * elapsedClockSeconds)))
            {
                accelerationMpSS = -slipSpeedMpS / elapsedClockSeconds;
                axleOutForceN = internalForceN - accelerationMpSS / forceToAccelerationFactor;
            }
            // By default, differences between axle in and out forces (caused by axle inertia and slip), are accounted as part of the motive component
            // If the car is braking, they are accounted in the brake force component (e.g. during wheel skid, AxleBrakeForceN will be reduced with respect to BrakeRetardForceN)
            if (Math.Abs(axleInForceN) < BrakeRetardForceN && TrainSpeedMpS != 0)
            {
                axleBrakeForceN = Math.Sign(TrainSpeedMpS) * (-axleOutForceN + axleInForceN) - frictionForceN;
            }
            else
            {
                axleMotiveForceN = axleOutForceN + Math.Sign(TrainSpeedMpS) * totalFrictionForceN;
            }
            return (accelerationMpSS, axleSpeedMpS / WheelRadiusM, axleInForceN, axleMotiveForceN, axleBrakeForceN, frictionForceN);
        }

        /// <summary>
        /// Integrates the wheel rotation movement using a RK4 method,
        /// calculating the required number of substeps
        /// To maintain the accuracy of the integration method, the number of substeps needs to increase when slip speed approaches the slip threshold speed.
        /// The following section attempts to calculate the optimal substep limit. This is a trade off between the accuracy of the slips calculations and the CPU load which impacts the screen FPS
        /// Outputs: wheel speed, wheel angular position and motive force
        /// </summary>
        void Integrate(float elapsedClockSeconds)
        {
            if (elapsedClockSeconds <= 0) return;

            int upperSubStepLimit = 100;
            int lowerSubStepLimit = 2;
            int targetNumOfSubstepsPS = NumOfSubstepsPS;

            double allowedError = 0.0001;

            if (!Axles.UsePolachAdhesion)
            {
                // Pacha adhesion generally requires fewer substeps and tolerates higher error than Polach
                // Limit maximum substeps to reduce performance impact
                upperSubStepLimit = 50;

                allowedError = Math.Max((Math.Abs(SlipSpeedMpS) - 1) * 0.01, 0.001);
            }

            double errorRatio = Math.Abs(IntegratorError) / allowedError;

            // If near wheel slip then maximize the substeps to handle the rapid acceleration
            if (SlipSpeedPercent > 95f)
            {
                targetNumOfSubstepsPS = upperSubStepLimit;

                WaitBeforeChangingRate = 50;
            }
            else if (errorRatio > 1 && targetNumOfSubstepsPS < upperSubStepLimit)
            {
                // High integrator error despite substep intervention;
                // number of substeps appears to be insufficient

                // Immediately increase number of substeps to rapidly reduce errors
                // Assume error is linearly related to number of substeps
                targetNumOfSubstepsPS = (int)Math.Ceiling(errorRatio * NumOfSubstepsPS + 1);

                WaitBeforeChangingRate = 50;
            }
            else if (errorRatio < 0.5 && --WaitBeforeChangingRate <= 0 && targetNumOfSubstepsPS > lowerSubStepLimit )
            {
                // Low integrator error, number of substeps could be reduced
                // Gradually reduce number of substeps to give CPU headroom
                targetNumOfSubstepsPS--;

                // Allow substeps to decrease faster the lower integrator error is
                if (errorRatio < 0.001)
                    WaitBeforeChangingRate = 5;
                else if (errorRatio < 0.01)
                    WaitBeforeChangingRate = 10;
                else
                    WaitBeforeChangingRate = 25;
            }
            // Finally, set the number of substeps to use. Actual substeps used in the next step may be higher.
            NumOfSubstepsPS = MathHelper.Clamp(targetNumOfSubstepsPS, lowerSubStepLimit, upperSubStepLimit);

            int remainingSubsteps = NumOfSubstepsPS;
            double remainingTimeS = elapsedClockSeconds;

            double dt = elapsedClockSeconds / NumOfSubstepsPS;
            double hdt = dt / 2;
            double portion = 1.0 / (NumOfSubstepsPS * 6.0);

            double driveForceSumN = 0;
            double axleMotiveForceSumN = 0;
            double axleBrakeForceSumN = 0;
            double axleFrictionForceSumN = 0;

            do
            {
                remainingSubsteps--;
                remainingTimeS -= dt;

                var k1 = GetAxleMotionVariation(AxleSpeedMpS, dt);
                var k2 = GetAxleMotionVariation(AxleSpeedMpS + k1.accelMpSS * hdt, hdt);
                var k3 = GetAxleMotionVariation(AxleSpeedMpS + k2.accelMpSS * hdt, hdt);
                var k4 = GetAxleMotionVariation(AxleSpeedMpS + k3.accelMpSS * dt, dt);

                AxleSpeedMpS += (IntegratorError = (k1.accelMpSS + 2 * (k2.accelMpSS + k3.accelMpSS) + k4.accelMpSS) * dt / 6);
                AxlePositionRad += (k1.angSpeedRadpS + 2 * (k2.angSpeedRadpS + k3.angSpeedRadpS) + k4.angSpeedRadpS) * dt / 6;
                driveForceSumN += (k1.driveForceN + 2 * (k2.driveForceN + k3.driveForceN) + k4.driveForceN) * portion;
                axleMotiveForceSumN += (k1.axleMotiveForceN + 2 * (k2.axleMotiveForceN + k3.axleMotiveForceN) + k4.axleMotiveForceN) * portion;
                axleBrakeForceSumN += (k1.axleBrakeForceN + 2 * (k2.axleBrakeForceN + k3.axleBrakeForceN) + k4.axleBrakeForceN) * portion;
                axleFrictionForceSumN += (k1.axleFrictionForceN + 2 * (k2.axleFrictionForceN + k3.axleFrictionForceN) + k4.axleFrictionForceN) * portion;

                // Substep Intervention: Check integrator error during integration to see if it's acceptable.
                // If mid-integration error is too high, add additional substeps before finishing integration.
                if (remainingSubsteps <= NumOfSubstepsPS / 2 && remainingSubsteps > 0 &&
                    NumOfSubstepsPS < upperSubStepLimit && Math.Abs(IntegratorError) > allowedError)
                {
                    // NOTE: Multiple integrator steps can be added, up to the limit
                    NumOfSubstepsPS++;
                    remainingSubsteps++;
                    dt = remainingTimeS / remainingSubsteps;
                    hdt = dt / 2;
                    portion = (dt / elapsedClockSeconds) / 6;

                    // Prevent substeps from being reduced for a modest time
                    WaitBeforeChangingRate = 50;
                }
            } while (remainingSubsteps > 0);

            DriveForceN = (float)driveForceSumN;
            AxleMotiveForceN = (float)axleMotiveForceSumN;
            AxleBrakeForceN = (float)axleBrakeForceSumN;
            AxleFrictionForceN = (float)axleFrictionForceSumN;
            if (Math.Abs(TrainSpeedMpS) < 0.001f && Math.Abs(AxleMotiveForceN) < AxleBrakeForceN + AxleFrictionForceN) AxleForceN = 0;
            else AxleForceN = (float)(AxleMotiveForceN - Math.Sign(TrainSpeedMpS) * (AxleBrakeForceN + AxleFrictionForceN));
            AxlePositionRad = MathHelper.WrapAngle((float)AxlePositionRad);
        }

        /// <summary>
        /// Main Update method
        /// - computes slip characteristics to get new axle force
        /// - computes axle dynamic model according to its driveType
        /// - computes wheelslip indicators
        /// </summary>
        /// <param name="elapsedSeconds"></param>
        public virtual void Update(float elapsedSeconds)
        {
            if (float.IsNaN(TrainSpeedMpS)) TrainSpeedMpS = 0; // TODO: TrainSpeedMpS should always be a number, find the cause of the NaN
            if (double.IsNaN(AxleSpeedMpS)) AxleSpeedMpS = 0; // TODO: AxleSpeedMpS should always be a number, find the cause of the NaN

            // Calculate factor to reduce adhesion due to track gradient
            // Vertical component of gravity force is sqrt(1 / (1 + slope^2))
            float gradeRatio = (float)Math.Sqrt(1 / (1 + (CurrentElevationPercent * CurrentElevationPercent) / (100.0f * 100.0f)));
            AxleGradientForceN = MathHelper.Clamp(AxleWeightN * gradeRatio, 0, AxleWeightN);

            bool advancedAdhesion = Car is MSTSLocomotive locomotive && locomotive.AdvancedAdhesionModel;
            advancedAdhesion &= DriveType != AxleDriveType.NotDriven; // Skip integrator for undriven axles to save CPU
            forceToAccelerationFactor = WheelRadiusM * WheelRadiusM / totalInertiaKgm2;
            if (!advancedAdhesion)
            {
                MaximumWheelAdhesion = AdhesionLimit;
                axleStaticForceN = 0;
                WheelSlipThresholdMpS = 0;
            }
            else if (Axles.UsePolachAdhesion)
            {
                Polach.Update();
                axleStaticForceN = AxleGradientForceN * SlipCharacteristicsPolach(0);
                ComputeWheelSlipThresholdMpS();
                WheelAdhesion = (float)SlipCharacteristicsPolach(SlipSpeedMpS);

#if DEBUG_ADHESION
                if (count < 6 && count++ == 5)
                {
                    TrainSpeedMpS = 10 / 3.6f;
                    Polach.Update();
                    axleStaticForceN = AxleWeightN * SlipCharacteristicsPolach(0);
                }
#endif
            }
            else
            {
                // Set values for Pacha adhesion
                WheelSlipThresholdMpS = MpS.FromKpH(AdhesionK / AdhesionLimit);
                WheelAdhesion = Math.Abs(SlipCharacteristicsPacha(SlipSpeedMpS, TrainSpeedMpS, AdhesionK, AdhesionLimit));
                MaximumWheelAdhesion = AdhesionLimit;
                axleStaticForceN = 0;
            }

#if DEBUG_ADHESION
            double[] spd = new double[50];
            double[] adh = new double[50];
            for (int i = 0; i < spd.Length; i++)
            {
                spd[i] = i / (float)spd.Length;
                adh[i] = SlipCharacteristics(spd[i]);
            }
            for (int i = 0; i < spd.Length; i++)
            {
                Console.Write(spd[i]);
                Console.Write(" ");
            }
            Console.WriteLine("");
            Console.WriteLine("");
            for (int i = 0; i < spd.Length; i++)
            {
                Console.Write(adh[i]);
                Console.Write(" ");
            }
            Console.WriteLine("");
#endif

            motor?.Update(elapsedSeconds);

            PreviousAxleSpeedMpS = AxleSpeedMpS;

            if (advancedAdhesion && !IsRackRailwayOperational)
            {
                Integrate(elapsedSeconds);

                SlipPercent = SlipSpeedPercent;

                if (elapsedSeconds > 0.0f)
                {
                    slipDerivationMpSS = (SlipSpeedMpS - PreviousSlipSpeedMpS) / elapsedSeconds;
                    PreviousSlipSpeedMpS = SlipSpeedMpS;

                    slipDerivationPercentpS = (SlipSpeedPercent - PreviousSlipPercent) / elapsedSeconds;
                    PreviousSlipPercent = SlipSpeedPercent;
                }
            }
            else
            {
                UpdateSimpleAdhesion(elapsedSeconds);
            }

            // Update wheel slip detection
            if (SlipPercent > SlipDetectionThresholdPercent)
            {
                if (!IsWheelSlip)
                {
                    if (WheelSlipTimerS > SlipDetectionDelayS)
                    {
                        IsWheelSlip = true;
                        WheelSlipTimerS = SlipCorrectionDelayS;
                    }
                    else
                        WheelSlipTimerS += elapsedSeconds;
                }
            }
            else if (SlipPercent <= Math.Min(SlipDetectionThresholdPercent, 100.0f))
            {
                if (IsWheelSlip)
                {
                    if (WheelSlipTimerS < 0)
                    {
                        IsWheelSlip = false;
                        WheelSlipTimerS = 0;
                    }
                    else
                        WheelSlipTimerS -= elapsedSeconds;
                }
            }

            // Update wheel slip display
            if (IsWheelSlip)
            {
                if (!HuDIsWheelSlip)
                {
                    if (WheelSlipAlertTimerS > SlipAlertDelayS)
                    {
                        HuDIsWheelSlip = true;
                        WheelSlipAlertTimerS = SlipAlertDelayS;
                    }
                    else
                        WheelSlipAlertTimerS += elapsedSeconds;
                }
            }
            else
            {
                if (HuDIsWheelSlip)
                {
                    HuDIsWheelSlip = false;
                    WheelSlipAlertTimerS = 0;
                }
            }

            // Update wheel slip warning display
            if (SlipPercent > SlipWarningThresholdPercent)
            {
                if (!IsWheelSlipWarning)
                {
                    if (WheelSlipWarningTimerS > SlipWarningDelayS)
                    {
                        IsWheelSlipWarning = true;
                        WheelSlipWarningTimerS = SlipWarningDelayS;
                    }
                    else
                        WheelSlipWarningTimerS += elapsedSeconds;
                }
            }
            else
            {
                if (IsWheelSlipWarning)
                {
                    if (WheelSlipWarningTimerS < 0)
                    {
                        IsWheelSlipWarning = false;
                        WheelSlipWarningTimerS = 0;
                    }
                    else
                        WheelSlipWarningTimerS -= elapsedSeconds;
                }
            }
        }

        public void UpdateSimpleAdhesion(float elapsedClockSeconds)
        {
            float axleInForceN = 0;        
            if (DriveType == AxleDriveType.ForceDriven)
                axleInForceN = DriveForceN;
            else if (DriveType == AxleDriveType.MotorDriven)
                axleInForceN = (float)motor.GetAxleTorqueNm(TrainSpeedMpS / WheelRadiusM) / WheelRadiusM;
            DriveForceN = axleInForceN;

            float frictionForceN = FrictionN;
            float totalFrictionForceN = BrakeRetardForceN + frictionForceN; // Dissipative forces: they will never increase wheel speed
            float totalAxleForceN = axleInForceN - Math.Sign(TrainSpeedMpS) * totalFrictionForceN;
            float axleOutForceN = totalAxleForceN;
            AxleMotiveForceN = axleInForceN;
            AxleBrakeForceN = BrakeRetardForceN;
            AxleFrictionForceN = frictionForceN;
            AxleSpeedMpS = TrainSpeedMpS;

            // In a slip possible model wheel axle force is limited to adhesion force so that wheel slip will not occur
            float adhesionForceN = AxleGradientForceN * AdhesionLimit;
            SlipPercent = Math.Abs(axleOutForceN) / adhesionForceN * 100;

            if ((Car is MSTSSteamLocomotive steam && !steam.AdvancedAdhesionModel) || (IsRackRailway & ( AxleRailTractionType == AxleRailTractionTypes.Rack || AxleRailTractionType == AxleRailTractionTypes.Rack_Adhesion))) 
            {
                // Do not allow wheelslip on steam locomotives if simple adhesion is selected, or if it is a rack axle
                SlipPercent = 0;
            }
            else if (SlipPercent > 100)
            {
                axleOutForceN = MathHelper.Clamp(axleOutForceN, -adhesionForceN, adhesionForceN);
                // Simple adhesion, simple wheelslip conditions
                if (Car is MSTSLocomotive locomotive && !locomotive.AdvancedAdhesionModel)
                {
                    if (locomotive.SlipControlSystem != MSTSLocomotive.SlipControlType.Full)
                        axleOutForceN *= locomotive.Adhesion1;
                    else
                        SlipPercent = 100;
                }
                else if (!Car.Simulator.UseAdvancedAdhesion || Car.Simulator.Settings.SimpleControlPhysics || !Car.Train.IsPlayerDriven)
                {
                    // No wagon skid in simple adhesion
                    SlipPercent = 100;
                }
                // Semi-advanced adhesion. Used in non-driven axles when advanced adhesion is enabled, to avoid running the integrator
                else
                {
                    // For non-driven axles, only brake skid is possible (no wheel slip). Consider wheels to be fully locked
                    AxleSpeedMpS = 0;
                    // Use the advanced adhesion coefficient
                    adhesionForceN = AxleGradientForceN * SlipCharacteristicsPacha(SlipSpeedMpS, TrainSpeedMpS, AdhesionK, AdhesionLimit);
                    axleOutForceN = MathHelper.Clamp(axleOutForceN, -adhesionForceN, adhesionForceN);
                }
                // In case of wheel skid, reduce indicated brake force
                if (((TrainSpeedMpS > 0 && axleOutForceN < 0) || (TrainSpeedMpS < 0 && axleOutForceN > 0)) && Math.Abs(axleInForceN) < BrakeRetardForceN && Math.Sign(TrainSpeedMpS) * (-axleOutForceN + axleInForceN) - frictionForceN > 0)
                {
                    AxleBrakeForceN = Math.Sign(TrainSpeedMpS) * (-axleOutForceN + axleInForceN) - frictionForceN;
                }
                // Otherwise, indicate that slip is reducing motive force
                else
                {
                    AxleMotiveForceN = axleOutForceN + Math.Sign(TrainSpeedMpS) * totalFrictionForceN;
                }
            }
            AxlePositionRad += AxleSpeedMpS / WheelRadiusM * elapsedClockSeconds;

            if (Math.Abs(TrainSpeedMpS) < 0.001f && Math.Abs(axleInForceN) < totalFrictionForceN)
            {
                axleOutForceN = 0;
            }
            AxleForceN = axleOutForceN;
        }

        /// <summary>
        /// Sets the axle drive force to the given tractive effort value,
        /// automatically correcting for direction of travel, presence of motors, etc.
        /// Force should be positive if in the direction of the reverser.
        /// </summary>
        /// <param name="forceN">Traction force to be applied to this axle, positive if in reverser direction.</param>
        public void ApplyTractionForce(float forceN)
        {
            // Locomotives in reverse gear apply force in reverse
            if (Car.Direction == Direction.Reverse)
                forceN *= -1;

            SetDriveForce(forceN);
        }

        /// <summary>
        /// Sets the axle drive force to the given dynamic brake effort value,
        /// automatically correcting for direction of travel, presence of motors, etc.
        /// Force should be positive if against the direction of motion.
        /// </summary>
        /// <param name="forceN">Dynamic brake force to be applied to this axle, positive if braking.</param>
        public void ApplyDynamicBrakeForce(float forceN)
        {
            // Locomotives moving forward apply dynamic brake force in reverse
            if (AxleSpeedMpS > 0)
                forceN *= -1;

            SetDriveForce(forceN);
        }

        /// <summary>
        /// Sets the axle drive force to the given value,
        /// automatically correcting for presence of motors.
        /// Force should be positive if in the direction the locomotive is facing,
        /// negative if against the direction the locomotive is facing.
        /// </summary>
        /// <param name="forceN">Drive force to be applied to this axle, positive if forward.</param>
        public void SetDriveForce(float forceN)
        {
            if (motor != null && motor is InductionMotor inductionMotor)
            {
                // Don't set force directly when motor is used
                inductionMotor.SetTargetForceN(forceN);
            }
            else
            {
                DriveForceN = forceN;
            }
        }

        /// <summary>
        /// Updates the behavior of the wheel slip control system on this axle.
        /// The wheel slip control system, depending on the style equipped, influences the locomotive control
        /// system to reduce tractive effort/dynamic brake effort demand in order to control wheel slip.
        /// Returns the tractive effort/dynamic brake effort demanded by the wheel slip control system.
        /// </summary>
        /// <param name="targetForceN">The tractive effort this axle is attempting to output, without considering slip control.</param>
        /// <param name="slipSystem">The type of slip control system used by the locomotive.</param>
        /// <param name="elapsedClockSeconds">Simulation delta time.</param>
        /// <param name="useRampRates">(Optional) true if the locomotive has ramp rates defined to control rate of force change.</param>
        /// <returns>The tractive effort this axle should attempt to output after considering slip control.</returns>
        public float UpdateSlipControl(float targetForceN, SlipControlType slipSystem, float elapsedClockSeconds, bool useRampRates = false)
        {
            if (slipSystem == SlipControlType.Unknown || slipSystem == SlipControlType.None)
            {
                // No slip control, do not limit the target tractive effort
                return SlipControlForceN = targetForceN;
            }

            float forceRatio = DriveForceN / targetForceN;

            // Only correct for slip in the same direction as the applied force
            bool ignoreSlip = Math.Sign(AxleSpeedMpS - TrainSpeedMpS) != Math.Sign(DriveForceN);
            bool slipControl = IsWheelSlip && !ignoreSlip;

            if (slipSystem == SlipControlType.ReduceForce || slipSystem == SlipControlType.Full)
            {
                // Shared behavior for both standard and fully capable slip control
                // Reduces tractive effort only after slip has actually happened
                if (!IsWheelSlip && SlipControlFraction < 1.0f)
                {
                    if (useRampRates)
                    {
                        // Speed of effort restoration will be controlled by ramp rates
                        SlipControlFraction = 1.0f;
                    }
                    else
                    {
                        // No ramp rates defined, use default behavior
                        // If not slipping, gradually increase effort limit back to 100% over 10 seconds
                        SlipControlFraction += elapsedClockSeconds / 10.0f;
                        if (SlipControlFraction > 1.0f)
                            SlipControlFraction = 1.0f;
                    }
                }
                else if (slipControl && SlipControlFraction > 0.0f)
                {
                    // Reduce target force to mitigate wheel slip
                    if (useRampRates)
                    {
                        // Speed of effort reduction will be controlled by ramp rates
                        SlipControlFraction = 0.0f;
                    }
                    else
                    {
                        // No ramp rates defined, use default behavior
                        // Immediately set effort reduction to reduce target force to the current force
                        if (SlipControlFraction > forceRatio)
                            SlipControlFraction = forceRatio;
                        // If slipping, quickly reduce effort limit toward 0% over 1 second
                        SlipControlFraction -= elapsedClockSeconds / 1.0f;
                        if (SlipControlFraction < 0.0f)
                            SlipControlFraction = 0.0f;
                    }
                }

                if (slipSystem == SlipControlType.Full && !ignoreSlip)
                {
                    // Fully capable slip control (creep control)
                    // In addition to standard behavior, directly overrides the target tractive effort
                    // by limiting target force to the limit of adhesion
                    float adhesionLimitN = MaximumWheelAdhesion * AxleGradientForceN;

                    // Automatic sanding behavior
                    if (Car is MSTSLocomotive loco)
                    {
                        if (!loco.AutomaticSanderTimer.Started)
                        {
                            if (Math.Abs(DriveForceN) > 0.95f * adhesionLimitN)
                            {
                                // Request automatic sanding from locomotive if actual tractive effort is close to adhesion limit
                                loco.AutomaticSanderTimer.Start();
                            }
                        }
                        else // Automatic sanding already requested
                        {
                            if (Math.Abs(DriveForceN) > 0.65f * adhesionLimitN)
                            {
                                // Extend duration of automatic sanding from locomotive if actual tractive effort is close to adhesion limit without sand
                                // Estimating that sand gives ~50% extra adhesion limit
                                loco.AutomaticSanderTimer.Start();
                            }
                        }
                    }

                    // If ramp rates are defined, more precise creep control can be employed
                    if (useRampRates)
                    {
                        // Increase adhesion limit if below 100% slip, reduce if above, to search for perfect wheel creep
                        // Limit drops to 0 at 110% slip, actual force will be controlled by ramp rates
                        adhesionLimitN *= Math.Max(1.0f - (SlipSpeedPercent - 100) / 10.0f, 0.0f);
                    }

                    // Consider that target force may be negative, sign of adhesion limit should match sign of target force
                    if (Math.Abs(targetForceN) > adhesionLimitN)
                        targetForceN = adhesionLimitN * Math.Sign(targetForceN);
                }
            }
            else if (slipSystem == SlipControlType.CutPower)
            {
                // Rudimentary slip control
                // Completely eliminates tractive effort after slip happens
                // and only restores effort after resetting throttle
                if (!IsWheelSlip && ((Car.ThrottlePercent == 0.0f && Car.DynamicBrakePercent < 0.0f) || SlipControlFraction > 0.0f))
                {
                    if (useRampRates)
                    {
                        // Speed of effort restoration will be controlled by ramp rates
                        SlipControlFraction = 1.0f;
                    }
                    else
                    {
                        // No ramp rates defined, use default behavior
                        // gradually increase effort limit back to 100% over 10 seconds
                        SlipControlFraction += elapsedClockSeconds / 10.0f;
                        if (SlipControlFraction > 1.0f)
                            SlipControlFraction = 1.0f;
                    }
                }
                else if (slipControl && SlipControlFraction > 0.0f)
                {
                    // If slipping, immediately reduce effort limit to 0%
                    SlipControlFraction = 0.0f;
                }
            }
            // Limit target force using the smallest value of SlipEffortLimit
            return SlipControlForceN = targetForceN * SlipControlFraction;
        }

        /// <summary>
        /// Changes an axle force from its current value to a target value, with the rate of change in the force
        /// and the rate of change of the power of the force limited by given rates of change.
        /// </summary>
        /// <param name="forceN">Reference to the force to update</param>
        /// <param name="elapsedClockSeconds">The simulation time step</param>
        /// <param name="targetForceN">The target force that the drive force should be changed to</param>
        /// <param name="maxForceN">The absolute maximum amount of force currently allowed</param>
        /// <param name="rampUpNpS">The (optional) maximum rate of force increase from the locomotive</param>
        /// <param name="rampDownNpS">The (optional) maximum rate of force decrease from the locomotive</param>
        /// <param name="rampZeroNpS">The (optional) maximum rate of force decrease from the locomotive when <paramref name="targetForceN"/> is zero</param>
        /// <param name="rampUpWpS">The (optional) maximum rate of power increase from the locomotive</param>
        /// <param name="rampDownWpS">The (optional) maximum rate of power decrease from the locomotive</param>
        /// <param name="rampZeroWpS">The (optional) maximum rate of power decrease from the locomotive when <paramref name="targetForceN"/> is zero</param>
        public void UpdateForceWithRamp(ref float forceN, float elapsedClockSeconds, float targetForceN, float maxForceN,
            float rampUpNpS = 0, float rampDownNpS = 0, float rampZeroNpS = 0,
            float rampUpWpS = 0, float rampDownWpS = 0, float rampZeroWpS = 0)
        {
            // Limit magnitude of current force and target force to the magnitude of the maximum force
            // Forces may be negative, need to consider magnitudes to properly handle negative forces
            if (Math.Abs(targetForceN) > Math.Abs(maxForceN)) targetForceN = Math.Abs(maxForceN) * Math.Sign(targetForceN);
            if (Math.Abs(forceN) > Math.Abs(maxForceN)) forceN = Math.Abs(maxForceN) * Math.Sign(forceN);
            // If target has a different sign from current force, we must cross (or exactly reach) 0 force
            bool toZero = Math.Sign(forceN) != Math.Sign(targetForceN);

            // Consider influence of power rate of change
            if (float.IsNormal((float)AxleSpeedMpS))
            {
                float powerW = forceN * (float)PreviousAxleSpeedMpS;
                float targetPowerW = targetForceN * (float)AxleSpeedMpS;

                // If current power is negative, ramp rate behavior needs to be flipped
                // Ie: Use the ramp "up" if power is positive and increasing, or negative and decreasing (getting more negative)
                bool powerUp = (targetPowerW > powerW) ^ (powerW < 0);
                float rampW = powerUp ? rampUpWpS : toZero ? rampZeroWpS : rampDownWpS;

                // If no power ramp rate was given, then skip smooth power changes (force ramp rates will be used instead)
                if (rampW > 0)
                {
                    // Ramp rates are specified at the locomotive level, convert to axle level by multiplying by force fraction
                    rampW *= elapsedClockSeconds * TractiveForceFraction;

                    if (targetPowerW < powerW) // Power needs to decrease (get less positive, or more negative)
                        targetPowerW = Math.Max(powerW - rampW, targetPowerW);
                    else if (targetPowerW > powerW) // Power needs to increase (get more positive, or less negative)
                        targetPowerW = Math.Min(powerW + rampW, targetPowerW);
                    // Recalculate target force accounting for power ramp
                    targetForceN = targetPowerW / (float)AxleSpeedMpS;
                }
            }
            // If current force is negative, ramp rate behavior needs to be flipped
            // Ie: Use the ramp "up" if force is positive and increasing, or negative and decreasing (getting more negative)
            bool rampUp = (targetForceN > forceN) ^ (forceN < 0);
            float rampN = rampUp ? rampUpNpS : toZero ? rampZeroNpS : rampDownNpS;

            // Finally, update actual force value
            if (rampN > 0)
            {
                // Ramp rates are specified at the locomotive level, convert to axle level by multiplying by force fraction
                rampN *= elapsedClockSeconds * TractiveForceFraction;

                if (targetForceN < forceN) // Force needs to decrease (get less positive, or more negative)
                    forceN = Math.Max(forceN - rampN, targetForceN);
                else if (targetForceN > forceN) // Force needs to increase (get more positive, or less negative)
                    forceN = Math.Min(forceN + rampN, targetForceN);
            }
            else // No ramp rate given, immediately update force
                forceN = targetForceN;
        }

        class PolachCalculator
        {
            Axle Axle;
            double StiffnessPreFactors1;
            double StiffnessPreFactors2;
            double polach_A;
            double wheelLoadN;
            double polach_B;
            double polach_Ka;
            double polach_Ks;
            double umax;
            double trainSpeedMpS;
            double spinM1;
            double Sy = 0;
            double Sy2 = 0;
            double Syc = 0;
            double Syc2 = 0;
            double kalker_C11;
            double kalker_C22;
            double zeroSpeedAdhesion;
            double a_HertzianMM;

            public PolachCalculator(Axle axle)
            {
                Axle = axle;
            }
            public void Update()
            {
                umax = Axle.AdhesionLimit;
                trainSpeedMpS = Math.Abs(Axle.TrainSpeedMpS);
                zeroSpeedAdhesion = Axle.CurtiusKnifflerZeroSpeed;

                var wheelRadiusMM = Axle.WheelRadiusM * 1000;
                var wheelDistanceGaugeMM = Axle.WheelDistanceGaugeM * 1000;
                var GNm2 = 8.40E+10;
                // Prevent wheel load from going negative, negative wheel load would indicate wheel has lifted off rail which otherwise leads to NaN errors
                wheelLoadN = Math.Max(Axle.AxleGradientForceN / (Axle.NumWheelsetAxles * 2), 0.1); // Assume two wheels per axle, and thus wheel weight will be half the value - multiple axles????
                var wheelLoadkN = wheelLoadN / 1000;
                var Young_ModulusMPa = 207000;

                // Calculate Hertzian values - assume 2b = 12mm.
                var b_HertzianMM = 6.0;
                a_HertzianMM = (3.04f / 2) * Math.Sqrt(((wheelLoadkN * wheelRadiusMM * 1000) / (2 * b_HertzianMM * Young_ModulusMPa)));
                var a_HertzianM = a_HertzianMM / 1000;

                var hertzianMM = a_HertzianMM / b_HertzianMM;
                var hertzianMM2 = hertzianMM * hertzianMM;
                // Calculate Kalker values
                kalker_C11 = 0.32955 * hertzianMM2 + 0.48538 * hertzianMM + 3.4992;
                kalker_C22 = 0.90909 * hertzianMM2 + 1.2594 * hertzianMM + 2.3853;

                StiffnessPreFactors1 = (GNm2 * Math.PI * a_HertzianMM * b_HertzianMM) / (4.0 * wheelLoadN);

                // Calculate slip and creep values
                var wheelProfileConicityRad = 0.5f;
                var wheelContactAngleRad = MathHelper.ToRadians(3); // Assume that on straight track wheel runs on the tread which has a 1 in 20 slope = 3 deg 
                // At a later date this could be changed when in a curve to run on the flange at a steeper angle.
                var wheelCentreDeviationMM = 3.0f;

                spinM1 = Math.Sin(wheelContactAngleRad) / Axle.WheelRadiusM; // set spin assuming wheel running on tread

                double YawAngleRad = 0;
                if (Axle.CurrentCurveRadiusM > 0)
                {
                    YawAngleRad = Math.Asin(2.0f * Axle.BogieRigidWheelBaseM / Axle.CurrentCurveRadiusM);
                    spinM1 = Math.Sin(Axle.WheelFlangeAngleRad) / Axle.WheelRadiusM; // Overwrite spin if locomotive is on a curve. Assume wheel running on flange
                }

                if (float.IsNaN((float)spinM1)) spinM1 = 0;//avoid NaN when first starting OR

                var supplenessFactor = (wheelDistanceGaugeMM * wheelRadiusMM) / (wheelProfileConicityRad * wheelCentreDeviationMM);
                var lateralSlipVelocityMpS = Math.Abs(((-1 * Axle.CurrentCurveRadiusM * YawAngleRad) / supplenessFactor) * trainSpeedMpS);
                Sy = lateralSlipVelocityMpS / trainSpeedMpS;
                if (float.IsNaN((float)Sy)) Sy = 0;//avoid NaN when first starting OR
                Sy2 = Sy * Sy;

                Syc = Sy + (spinM1 * a_HertzianM);
                Syc2 = Syc * Syc;

                // calculate "standard" Polach adhesion parameters as straight line approximations as u varies - these values are capped at the moment at the u=0.3 level
                // Taking them lower may reduce the stability of the calculations
                polach_A = 0.4;
                polach_B = (1.6 * zeroSpeedAdhesion) - 0.28;
                if (polach_B < 0.2) polach_B = 0.2f;

                polach_Ka = (2.8 * zeroSpeedAdhesion) - 0.54;
                if (polach_Ka < 0.3) polach_Ka = 0.3f;

                polach_Ks = (1.2 * zeroSpeedAdhesion) - 0.26;
                if (polach_Ks < 0.1) polach_Ks = 0.1f;
            }

            public double SlipCharacteristics(double slipSpeedMpS, out double polach_uAdhesion)
            {
                polach_uAdhesion = SlipBaseline(slipSpeedMpS);

                var Sx = slipSpeedMpS / trainSpeedMpS;
                var Sx2 = Sx * Sx;
                var S = Math.Sqrt(Sx2 + Sy2);
                var Sc = Math.Sqrt(Sx2 + Syc2);

                var kalker_Cjj = 1.0;
                if (S != 0) // prevents NaN calculation if slip values are zero
                {
                    var coef1 = kalker_C11 * Sx / S;
                    var coef2 = kalker_C22 * Sy / S;
                    kalker_Cjj = Math.Sqrt(coef1 * coef1 + coef2 * coef2);
                }

                // Calculate adhesion forces
                var Stiffness = StiffnessPreFactors1 * kalker_Cjj * Sc / polach_uAdhesion;
                StiffnessPreFactors2 = (2.0f * wheelLoadN) / Math.PI;
                var Stiffness2 = StiffnessPreFactors2 * polach_uAdhesion;
                var KaStiffness = polach_Ka * Stiffness;
                var adhesionComponent = KaStiffness / (1 + (polach_Ka * Stiffness * Stiffness));
                var slipComponent = Math.Atan(polach_Ks * Stiffness);
                var f = Stiffness2 * (adhesionComponent + slipComponent);

                var fx = (f * Sx / Sc) / wheelLoadN;

                return fx;
            }

            public double SlipBaseline(double slipSpeedMpS)
            {
                return zeroSpeedAdhesion * (((1 - polach_A) * Math.Exp(-polach_B * slipSpeedMpS)) + polach_A);
            }
        }

        /// <summary>
        /// ***** Polach Adhesion *****
        /// Uses the Polach creep force curves calculation described in the following document
        ///	"Creep forces in simulations of traction vehicles running on adhesion limit" by O. Polach 2005 Wear - http://www.sze.hu/~szenasy/VILLVONT/polachslipvizsg.pdf
        /// 
        /// To calculate the Polach curves the Hertzian, and Kalker values also need to be calculated as inputs into the Polach formula.
        /// The following paper describes a methodology for calculating these values -
        /// 
        /// "Determination of Wheel-Rail Contact Characteristics by Creating a Special Program for Calculation" by Ioan Sebesan and Yahia Zakaria 
        ///  - https://www.researchgate.net/publication/273303594_Determination_of_Wheel-Rail_Contact_Characteristics_by_Creating_a_Special_Program_for_Calculation
        /// 
        /// </summary>
        /// <param name="slipSpeedMpS">Difference between train speed and wheel speed</param>
        /// <param name="approximate">(Default true) True if low speed approximation should be applied</param>
        /// <returns>Relative force transmitted to the rail</returns>
        public double SlipCharacteristicsPolach(double slipSpeedMpS, bool approximate = true)
        {
            slipSpeedMpS = Math.Abs(slipSpeedMpS);

            double fx;
            if (TrainSpeedMpS == 0)
            {
                // 0 speed causes division by 0, use base adhesion
                fx = Polach.SlipBaseline(slipSpeedMpS);
            }
            else
            {
                fx = Polach.SlipCharacteristics(slipSpeedMpS, out double fxBase);

                // Results tend to be unstable when slip threshold is low,
                // mix calculated adhesion with base adhesion
                if (approximate)
                {
                    // Use baseline adhesion at min slip threshold,
                    // use calculated adhesion 0.02 m/s above min slip threshold
                    double blend = Math.Min(Math.Max((WheelSlipThresholdMpS - MinWheelSlipThresholdMpS) / 0.02, 0), 1);

                    fx = fx * blend + fxBase * (1 - blend);
                }
            }
            return fx;
        }


        /// <summary>
        /// ***** Pacha Adhesion *****
        /// Slip characteristics computation
        /// - Uses adhesion limit calculated by Curtius-Kniffler formula:
        ///                 7.5
        ///     umax = ---------------------  + 0.161
        ///             speed * 3.6 + 44.0
        /// - Computes slip speed
        /// - Computes relative adhesion force as a result of slip characteristics:
        ///             2*K*umax^2*dV
        ///     u = ---------------------
        ///           umax^2*dv^2 + K^2
        /// 
        /// For high slip speeds the formula is replaced with an exponentially 
        /// decaying function (with smooth coupling) which reaches 40% of
        /// maximum adhesion at infinity. The transition point between equations
        /// is at dV = sqrt(3)*K/umax (inflection point)
        /// 
        /// </summary>
        /// <param name="slipSpeedMpS">Difference between train speed and wheel speed</param>
        /// <param name="speedMpS">Current speed</param>
        /// <param name="K">Slip speed correction</param>
        /// <param name="umax">Relative weather conditions, usually from 0.2 to 1.0</param>
        /// <returns>Relative force transmitted to the rail</returns>
        public float SlipCharacteristicsPacha(float slipSpeedMpS, float speedMpS, float K, float umax)
        {
            var slipSpeedKpH = MpS.ToKpH(slipSpeedMpS);
            float x = slipSpeedKpH * umax / K; // Slip percentage
            float absx = Math.Abs(x);
            float sqrt3 = (float)Math.Sqrt(3);
            if (absx > sqrt3)
            {
                // At infinity, adhesion is 40% of maximum (Polach, 2005)
                // The value must be lower than 85% for the formula to work
                float inftyFactor = 0.4f;
                return Math.Sign(slipSpeedKpH) * umax * ((sqrt3 / 2 - inftyFactor) * (float)Math.Exp((sqrt3 - absx) / (2 * sqrt3 - 4 * inftyFactor)) + inftyFactor);
            }
            return 2.0f * umax * x / (1 + x * x);
        }


    }
}
