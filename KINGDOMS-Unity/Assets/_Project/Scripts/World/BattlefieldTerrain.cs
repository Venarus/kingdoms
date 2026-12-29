using System;
using System.Collections.Generic;
using Kingdoms.Core;

namespace Kingdoms.World
{
    /// <summary>
    /// Shared battlefield for 2 to 8 kingdoms. A river cuts the land in two; three bridges and two fords
    /// cross it. Hills with banners lie between the towns, woods cover the flanks, roads lead from every
    /// gate to the bridges. The land is the same after half a turn, so nobody has the better side.
    /// </summary>
    public sealed class BattlefieldTerrain : IBattleGround, ILandscape
    {
        public const double SeatHalfX = 19;
        public const double SeatHalfZ = 16.5;
        private const double River = 7;

        private readonly double half;
        private readonly double swing;
        private readonly double ripple;
        private readonly double woodPhase;
        private readonly double rollPhase;
        private readonly double crossing;
        private readonly double ford;
        private readonly Point[] starts;
        private readonly List<(Point A, Point B)> roads = new List<(Point, Point)>();
        private readonly List<GroundRect> bridges = new List<GroundRect>();
        private readonly Point[] hills;
        private readonly Point[] ruins;
        private const double Step = 1.25;
        private float[] heights;
        private bool[] woods;
        private bool[] tracks;
        private int cells;

        public BattlefieldTerrain(MatchSettings settings)
        {
            Theme = settings.Theme;
            half = settings.RealSize == MapSize.Small ? 112 : settings.RealSize == MapSize.Medium ? 146 : 186;
            var random = new DeterministicRandom((ulong)(uint)settings.Seed * 7919 + 17);
            double Value() => random.Range(0, 1001) / 1000.0;
            swing = half * (0.1 + 0.08 * Value()) * (Value() < 0.5 ? -1 : 1);
            ripple = half * 0.035 * (Value() < 0.5 ? -1 : 1);
            woodPhase = Value() * 6;
            rollPhase = Value() * 6;
            crossing = half * 0.6;
            ford = half * 0.31;
            starts = Places(settings.Realms);
            foreach (double z in new[] { 0, crossing, -crossing })
            {
                bridges.Add(new GroundRect(RiverX(z), z, 18, 7, Math.Atan(RiverSlope(z))));
            }
            double side = Value() < 0.5 ? -1 : 1;
            var iron = new Point(half * 0.31, half * 0.3 * side);
            var gold = new Point(half * 0.3, half * 0.8 * -side);
            hills = new[] { iron, Turn(iron), gold, Turn(gold) };
            BuildRoads();
            // Two broken towers watch the middle, wherever the ground lets them stand.
            for (int i = 0; i < 24 && ruins == null; i += 1)
            {
                double angle = 0.5 + i * 0.26;
                var place = new Point(Math.Cos(angle) * half * 0.25, Math.Sin(angle) * half * 0.25);
                if (RoadDistance(place.X, place.Z) > 8 && RiverDistance(place.X, place.Z) > 17 && Array.TrueForAll(hills, h => h.DistanceTo(place) > 22)) ruins = new[] { place, Turn(place) };
            }
            ruins ??= new Point[0];
            Survey();
        }

        // Soldiers ask for heights thousands of times a second, so the formulas are sampled once.
        private void Survey()
        {
            cells = (int)Math.Ceiling(half * 2 / Step);
            int row = cells + 1;
            var sampled = new float[row * row];
            woods = new bool[row * row];
            tracks = new bool[row * row];
            for (int j = 0; j < row; j += 1)
            {
                for (int i = 0; i < row; i += 1)
                {
                    double x = i * Step - half;
                    double z = j * Step - half;
                    sampled[j * row + i] = (float)Formula(x, z);
                    woods[j * row + i] = WoodAt(x, z) > 0.5;
                    tracks[j * row + i] = RoadDistance(x, z) < 3.2;
                }
            }
            heights = sampled;
        }

        private double Bare(double x, double z)
        {
            double fx = (x + half) / Step;
            double fz = (z + half) / Step;
            if (fx < 0 || fz < 0 || fx >= cells || fz >= cells) return Formula(x, z);
            int i = (int)fx;
            int j = (int)fz;
            double tx = fx - i;
            double tz = fz - j;
            int at = j * (cells + 1) + i;
            double a = heights[at] * (1 - tx) + heights[at + 1] * tx;
            double b = heights[at + cells + 1] * (1 - tx) + heights[at + cells + 2] * tx;
            return a * (1 - tz) + b * tz;
        }

        private int CellOf(double x, double z)
        {
            int i = Math.Max(0, Math.Min(cells, (int)Math.Round((x + half) / Step)));
            int j = Math.Max(0, Math.Min(cells, (int)Math.Round((z + half) / Step)));
            return j * (cells + 1) + i;
        }

        public RegionId Theme { get; }

        public double HalfSize => half - 4;

        public bool HasWater => true;

        public double WaterLevel => -0.9;

        /// <summary>Centres of the strongholds, opposite pairs first.</summary>
        public IReadOnlyList<Point> Starts => starts;

        public IReadOnlyList<GroundRect> Bridges => bridges;

        public IReadOnlyList<Point> Ruins => ruins;

        public List<Banner> CreateBanners()
        {
            return new List<Banner>
            {
                new Banner { Id = 0, Name = "The Old Crossing", Kind = BannerKind.Crossing, Place = new Point(0, 0) },
                new Banner { Id = 1, Name = "Ironrise", Kind = BannerKind.Iron, Place = hills[0] },
                new Banner { Id = 2, Name = "Ironmoor", Kind = BannerKind.Iron, Place = hills[1] },
                new Banner { Id = 3, Name = "Shrine of Aetheryn", Kind = BannerKind.Gold, Place = hills[2] },
                new Banner { Id = 4, Name = "Shrine of the Sundering", Kind = BannerKind.Gold, Place = hills[3] },
            };
        }

        /// <summary>The model on a hill stands a little behind its banner and blocks the way.</summary>
        public static Point MonumentOf(Banner banner) => new Point(banner.Place.X, banner.Place.Z - 7);

        // ---- ground --------------------------------------------------------------

        public double HeightAt(double x, double z)
        {
            double ground = Bare(x, z);
            foreach (GroundRect bridge in bridges)
            {
                double along = bridge.Along(x, z);
                if (double.IsNaN(along)) continue;
                double t = along / bridge.HalfX;
                return Math.Max(ground, 2.35 - 1.1 * t * t);
            }
            return ground;
        }

        public double GroundAt(double x, double z) => Bare(x, z);

        public bool IsWater(double x, double z)
        {
            if (OnBridge(x, z) || InFord(x, z)) return false;
            return Bare(x, z) < WaterLevel + 0.12;
        }

        public bool IsBlocked(double x, double z)
        {
            foreach (Point hill in hills)
            {
                if (Math.Abs(x - hill.X) < 4.5 && Math.Abs(z - hill.Z + 7) < 3.5) return true;
            }
            foreach (Point ruin in ruins)
            {
                if (Math.Abs(x - ruin.X) < 3.4 && Math.Abs(z - ruin.Z) < 3.6) return true;
            }
            return false;
        }

        /// <summary>Roads and banners stay free of buildings.</summary>
        public bool IsReserved(double x, double z)
        {
            if (Math.Sqrt(x * x + z * z) < 13) return true;
            foreach (Point hill in hills)
            {
                if (hill.DistanceTo(new Point(x, z)) < 12) return true;
            }
            return RoadDistance(x, z) < 1.6 || RiverDistance(x, z) < 9;
        }

        public double PaceAt(double x, double z)
        {
            if (InFord(x, z) && Bare(x, z) < WaterLevel + 0.4) return 0.5;
            int cell = CellOf(x, z);
            return tracks[cell] ? 1.18 : woods[cell] ? 0.62 : 1;
        }

        public double CoverAt(double x, double z) => woods[CellOf(x, z)] ? 0.55 : 0;

        public double RoadDistance(double x, double z)
        {
            // Bends the straight stretches a little.
            double px = x + 3.2 * Math.Sin(z * 0.07);
            double pz = z + 3.2 * Math.Sin(x * 0.06);
            double best = double.MaxValue;
            foreach ((Point a, Point b) in roads)
            {
                double dx = b.X - a.X;
                double dz = b.Z - a.Z;
                double t = Math.Max(0, Math.Min(1, ((px - a.X) * dx + (pz - a.Z) * dz) / (dx * dx + dz * dz)));
                double ex = px - a.X - dx * t;
                double ez = pz - a.Z - dz * t;
                best = Math.Min(best, ex * ex + ez * ez);
            }
            return Math.Sqrt(best);
        }

        public double TownDistance(double x, double z)
        {
            double best = double.MaxValue;
            foreach (Point start in starts)
            {
                double dx = Math.Max(0, Math.Abs(x - start.X) - SeatHalfX);
                double dz = Math.Max(0, Math.Abs(z - start.Z) - SeatHalfZ);
                best = Math.Min(best, Math.Sqrt(dx * dx + dz * dz));
            }
            return best;
        }

        public double WoodAt(double x, double z)
        {
            double value = (Grove(x, z) + Grove(-x, -z)) / 2;
            double edge = Math.Max(Math.Abs(x), Math.Abs(z)) / half;
            value += Smooth(0.86, 1.15, edge) * 0.5;
            value *= Smooth(18, 36, TownDistance(x, z)) * Smooth(5, 11, RoadDistance(x, z)) * Smooth(12, 20, RiverDistance(x, z));
            foreach (Point hill in hills) value *= Smooth(13, 24, hill.DistanceTo(new Point(x, z)));
            foreach (Point ruin in ruins ?? new Point[0]) value *= Smooth(6, 12, ruin.DistanceTo(new Point(x, z)));
            return Smooth(0.5, 0.68, value);
        }

        public double RiverDistance(double x, double z)
        {
            double slope = RiverSlope(z);
            return Math.Abs(x - RiverX(z)) / Math.Sqrt(1 + slope * slope);
        }

        private bool OnBridge(double x, double z)
        {
            foreach (GroundRect bridge in bridges)
            {
                if (bridge.Contains(x, z)) return true;
            }
            return false;
        }

        private bool InFord(double x, double z) => Math.Abs(Math.Abs(z) - ford) < 6.5 && RiverDistance(x, z) < 15;

        private double Formula(double x, double z)
        {
            double roll = Roll(x, z) + Roll(-x, -z);
            double calm = Smooth(2, 26, TownDistance(x, z));
            double height = 1.9 + roll * (0.12 + 0.88 * calm);
            foreach (Point hill in hills)
            {
                double distance = hill.DistanceTo(new Point(x, z));
                double rise = 1 - Smooth(10, 31, distance);
                height += (8.2 - height) * rise;
            }
            double out1 = Math.Max(Math.Abs(x), Math.Abs(z)) - half;
            if (out1 > 0) height += Smooth(0, 110, out1) * (Theme == RegionId.Varkhen || Theme == RegionId.Drakhmar ? 46 : 20) * (0.7 + 0.3 * Math.Sin(x * 0.03 + z * 0.021 + rollPhase)) * (1 - 0.75 * Smooth(0, 60, z - half));
            double distanceToRiver = RiverDistance(x, z);
            // The banks step closer at the bridges, and the bed rises at the fords.
            double narrow = 1;
            foreach (GroundRect bridge in bridges) narrow = Math.Min(narrow, 0.5 + 0.5 * Smooth(5, 15, Math.Abs(z - bridge.Z)));
            double shallow = 1 - Smooth(4.5, 11, Math.Abs(Math.Abs(z) - ford));
            double bed = -2.9 + 1.75 * shallow;
            double bank = Smooth(River * 0.42 * narrow, River * 1.9 * narrow, distanceToRiver);
            height = Math.Max(height, 0.7);
            return bed + (height - bed) * bank;
        }

        private double Roll(double x, double z)
        {
            return 0.75 * Math.Sin(x * 0.043 + rollPhase) * Math.Cos(z * 0.037 - rollPhase * 0.6) + 0.3 * Math.Sin(x * 0.097 - z * 0.083 + rollPhase * 2);
        }

        private double Grove(double x, double z)
        {
            return 0.5 + 0.5 * Math.Sin(x * 0.047 + 1.6 * Math.Sin(z * 0.031 + woodPhase) + woodPhase) * Math.Cos(z * 0.052 + 1.4 * Math.Sin(x * 0.027));
        }

        private double RiverX(double z) => swing * Math.Sin(z * Math.PI / half * 1.05) + ripple * Math.Sin(z * Math.PI / half * 3.1);

        private double RiverSlope(double z)
        {
            double a = Math.PI / half * 1.05;
            double b = Math.PI / half * 3.1;
            return swing * a * Math.Cos(z * a) + ripple * b * Math.Cos(z * b);
        }

        // ---- layout ------------------------------------------------------------------

        private Point[] Places(int count)
        {
            var pattern = new List<(double X, double Z)>();
            if (count <= 2) pattern.Add((-0.68, -0.22));
            else if (count <= 4)
            {
                pattern.Add((-0.7, -0.52));
                pattern.Add((-0.7, 0.52));
            }
            else if (count <= 6)
            {
                pattern.Add((-0.76, -0.02));
                pattern.Add((-0.64, -0.68));
                pattern.Add((-0.64, 0.68));
            }
            else
            {
                pattern.Add((-0.8, -0.27));
                pattern.Add((-0.8, 0.27));
                pattern.Add((-0.56, -0.78));
                pattern.Add((-0.56, 0.78));
            }
            var list = new List<Point>();
            foreach ((double x, double z) in pattern)
            {
                var place = new Point(Math.Round(x * half), Math.Round(z * half));
                list.Add(place);
                list.Add(Turn(place));
            }
            return list.GetRange(0, count).ToArray();
        }

        private static Point Turn(Point p) => new Point(-p.X, -p.Z);

        private void BuildRoads()
        {
            foreach (GroundRect bridge in bridges)
            {
                double cos = Math.Cos(Math.Atan(RiverSlope(bridge.Z)));
                double sin = Math.Sin(Math.Atan(RiverSlope(bridge.Z)));
                foreach (int side in new[] { -1, 1 }) roads.Add((Bend(new Point(bridge.X, bridge.Z)), Bend(new Point(bridge.X + side * 15 * cos, bridge.Z - side * 15 * sin))));
            }
            var all = new List<Point>(starts);
            // Empty seats keep their roads, so the land stays symmetrical.
            foreach (Point start in starts)
            {
                if (!all.Exists(p => p.DistanceTo(Turn(start)) < 1)) all.Add(Turn(start));
            }
            foreach (Point start in all)
            {
                double side = start.X < 0 ? -1 : 1;
                var gate = new Point(start.X, start.Z + SeatHalfZ + 3);
                var corner = new Point(start.X - side * (SeatHalfX + 6), start.Z + SeatHalfZ + 3);
                roads.Add((Bend(gate), Bend(corner)));
                var ends = new List<Point>();
                foreach (GroundRect bridge in bridges)
                {
                    double angle = Math.Atan(RiverSlope(bridge.Z));
                    ends.Add(new Point(bridge.X + side * 15 * Math.Cos(angle), bridge.Z - side * 15 * Math.Sin(angle)));
                }
                ends.Sort((a, b) => a.DistanceTo(start).CompareTo(b.DistanceTo(start)));
                for (int i = 0; i < 2; i += 1) roads.Add((Bend(corner), Bend(ends[i])));
            }
        }

        // Inverse of the bend in RoadDistance, close enough at the ends of a road.
        private static Point Bend(Point p) => new Point(p.X + 3.2 * Math.Sin(p.Z * 0.07), p.Z + 3.2 * Math.Sin(p.X * 0.06));

        private static double Smooth(double from, double to, double value)
        {
            double t = Math.Max(0, Math.Min(1, (value - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }
    }
}
