using System;
using Kingdoms.Core;

namespace Kingdoms.World
{
    /// <summary>
    /// Land of a kingdom without a hand-made map, described by formulas: open ground for the town around
    /// the origin, the ruler's seat on a rise to the north, a road between them, and what marks the region.
    /// The same on every computer, so matches stay in step.
    /// </summary>
    public sealed class RegionTerrain : ILandscape
    {
        public const double SeatX = 0;
        public const double SeatZ = -54;
        public const double SeatHalfX = 19;
        public const double SeatHalfZ = 16;
        private const double NoWater = -1000;

        private readonly double phase;
        private readonly double seatHeight;

        public RegionTerrain(RegionId region)
        {
            Region = region;
            phase = (int)region * 1.7;
            seatHeight = region == RegionId.Varkhen ? 7 : region == RegionId.Drakhmar ? 5 : region == RegionId.Thalmor ? 4 : 2;
            WaterLevel = region == RegionId.Thalmor ? -1 : region == RegionId.Eldraeth ? -0.7 : region == RegionId.Drakhmar ? -0.8 : NoWater;
        }

        public RegionId Region { get; }

        public RegionId Theme => Region;

        /// <summary>Surface of the sea in Thalmor, of the pond in Eldraeth and of the lava in Drakhmar.</summary>
        public double WaterLevel { get; }

        public bool HasWater => WaterLevel > NoWater;

        public double HalfSize => 100;

        public double HeightAt(double x, double z)
        {
            double far = Math.Sqrt(x * x + z * z);
            double calm = 0.18 + 0.82 * Smooth(38, 85, far);
            double roll = Math.Sin(x * 0.045 + phase) * Math.Cos(z * 0.04 - phase) + 0.4 * Math.Sin(x * 0.11 - z * 0.09 + phase);
            double height = roll * calm * (Region == RegionId.Varkhen || Region == RegionId.Drakhmar ? 3 : 1.7);
            height += Horizon(x, z, far);
            // Hollows stay dry, so water lies only where the region means it to.
            if (HasWater) height = Math.Max(height, WaterLevel + 0.6);
            double seat = 1 - Smooth(2, 30, DistanceToSeat(x, z));
            height += (seatHeight - height) * seat;
            if (Region == RegionId.Thalmor)
            {
                double beach = x - Coast(z);
                if (beach > -14) height += (-7 - height) * Smooth(-14, 26, beach);
            }
            else if (HasWater)
            {
                double basin = 1 - Smooth(0.55, 1.35, PondDistance(x, z));
                height += (WaterLevel - 2.2 - height) * basin;
            }
            return height;
        }

        public double GroundAt(double x, double z) => HeightAt(x, z);

        public bool IsWater(double x, double z) => HasWater && HeightAt(x, z) < WaterLevel + 0.15;

        public bool IsBlocked(double x, double z)
        {
            return Math.Abs(x - SeatX) < SeatHalfX && Math.Abs(z - SeatZ) < SeatHalfZ;
        }

        /// <summary>The road from the seat to the town stays free.</summary>
        public bool IsReserved(double x, double z) => z < -9 && RoadDistance(x, z) < 2.4;

        /// <summary>Distance to the middle of the road from the gate to the town square.</summary>
        public double RoadDistance(double x, double z)
        {
            double first = SeatZ + SeatHalfZ - 2;
            if (z < first) return Math.Sqrt((x - SeatX) * (x - SeatX) + (z - first) * (z - first));
            const double End = 34;
            double at = Math.Min(z, End);
            double along = (at - first) / (End - first);
            double centre = SeatX + (10 * Math.Sin(along * Math.PI) + 9 * along) * Smooth(0, 0.35, along);
            return Math.Sqrt((x - centre) * (x - centre) + (z - at) * (z - at));
        }

        public double TownDistance(double x, double z) => Math.Min(DistanceToSeat(x, z) + 12, Math.Sqrt(x * x + z * z) - 14);

        /// <summary>The campaign has groves for the eye only.</summary>
        public double WoodAt(double x, double z) => 0;

        public static double DistanceToSeat(double x, double z)
        {
            double dx = Math.Max(0, Math.Abs(x - SeatX) - SeatHalfX);
            double dz = Math.Max(0, Math.Abs(z - SeatZ) - SeatHalfZ);
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>X of the shore of Thalmor. The sea lies towards +X.</summary>
        public static double Coast(double z) => 64 + 9 * Math.Sin(z * 0.035 + 0.6) + 4 * Math.Sin(z * 0.09);

        // Pond or lava lake: 1 on its shore.
        private double PondDistance(double x, double z)
        {
            double cx = Region == RegionId.Drakhmar ? 60 : -58;
            double cz = Region == RegionId.Drakhmar ? 2 : 6;
            double dx = (x - cx) / 17;
            double dz = (z - cz) / 23;
            return Math.Sqrt(dx * dx + dz * dz) * (1 + 0.12 * Math.Sin(Math.Atan2(dz, dx) * 5 + phase));
        }

        // What closes the view: peaks around Varkhen, a volcano over Drakhmar, wooded hills elsewhere.
        // The side of the camera (+Z) stays low.
        private double Horizon(double x, double z, double far)
        {
            double open = 1 - 0.8 * Smooth(-40, 90, z);
            double ridge = 0.55 + 0.3 * Math.Sin(x * 0.031 + phase * 3) * Math.Cos(z * 0.027) + 0.25 * Math.Abs(Math.Sin(x * 0.052 - z * 0.046 + phase));
            if (Region == RegionId.Varkhen) return 78 * Smooth(98, 250, far) * ridge * open;
            if (Region == RegionId.Drakhmar)
            {
                double cone = Math.Sqrt((x + 118) * (x + 118) + (z + 205) * (z + 205));
                double volcano = Math.Max(0, 92 - cone * 0.86);
                if (cone < 20) volcano = Math.Min(volcano, 63 + cone * 0.6);
                return Math.Max(volcano, 24 * Smooth(98, 230, far) * ridge * open);
            }
            return (Region == RegionId.Eldraeth ? 20 : 13) * Smooth(95, 240, far) * ridge * open;
        }

        private static double Smooth(double from, double to, double value)
        {
            double t = Math.Max(0, Math.Min(1, (value - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }
    }
}
