using System;
using System.Collections.Generic;
using Kingdoms.Core;

namespace Kingdoms.World
{
    /// <summary>A rectangle turned by an angle: landmark footprints and bridges.</summary>
    public readonly struct GroundRect
    {
        public readonly double X;
        public readonly double Z;
        public readonly double HalfX;
        public readonly double HalfZ;
        private readonly double sin;
        private readonly double cos;

        public GroundRect(double x, double z, double sizeX, double sizeZ, double yaw)
        {
            X = x;
            Z = z;
            HalfX = sizeX / 2;
            HalfZ = sizeZ / 2;
            sin = Math.Sin(yaw);
            cos = Math.Cos(yaw);
        }

        /// <summary>Sine of the turn, for placing a model on the rectangle.</summary>
        public double Sin => sin;

        /// <summary>Position along the own X axis, or NaN outside.</summary>
        public double Along(double x, double z)
        {
            double dx = x - X;
            double dz = z - Z;
            double u = dx * cos - dz * sin;
            double v = dx * sin + dz * cos;
            return Math.Abs(u) <= HalfX && Math.Abs(v) <= HalfZ ? u : double.NaN;
        }

        public bool Contains(double x, double z) => !double.IsNaN(Along(x, z));
    }

    /// <summary>Height field of a hand-made map with water, bridges and landmarks.</summary>
    public sealed class MapTerrain : ITerrain
    {
        private readonly float[] heights;
        private readonly int cells;
        private readonly double size;
        private readonly double water;

        /// <summary>Heights run row by row from -Z to +Z and from -X to +X, (cells + 1) values each.</summary>
        public MapTerrain(float[] heights, int cells, double size, double waterLevel)
        {
            if (heights.Length != (cells + 1) * (cells + 1)) throw new ArgumentException("Height count does not match the grid.");
            this.heights = heights;
            this.cells = cells;
            this.size = size;
            water = waterLevel;
        }

        public List<GroundRect> Landmarks { get; } = new List<GroundRect>();

        public List<GroundRect> Bridges { get; } = new List<GroundRect>();

        /// <summary>Centre and radius of places that stay open.</summary>
        public List<(Point Centre, double Radius)> Squares { get; } = new List<(Point, double)>();

        public double HalfSize => size / 2 - 4;

        public double WaterLevel => water;

        public double GroundAt(double x, double z)
        {
            double fx = Math.Max(0, Math.Min(cells - 1e-6, (x / size + 0.5) * cells));
            double fz = Math.Max(0, Math.Min(cells - 1e-6, (z / size + 0.5) * cells));
            int i = (int)fx;
            int j = (int)fz;
            double tx = fx - i;
            double tz = fz - j;
            int row = cells + 1;
            double a = heights[j * row + i] * (1 - tx) + heights[j * row + i + 1] * tx;
            double b = heights[(j + 1) * row + i] * (1 - tx) + heights[(j + 1) * row + i + 1] * tx;
            return a * (1 - tz) + b * tz;
        }

        public double HeightAt(double x, double z)
        {
            double ground = GroundAt(x, z);
            foreach (GroundRect bridge in Bridges)
            {
                double along = bridge.Along(x, z);
                if (double.IsNaN(along)) continue;
                double t = along / bridge.HalfX;
                return Math.Max(ground, 0.05 + 1.55 - 0.95 * t * t);
            }
            return ground;
        }

        public bool IsWater(double x, double z)
        {
            foreach (GroundRect bridge in Bridges)
            {
                if (bridge.Contains(x, z)) return false;
            }
            return GroundAt(x, z) < water + 0.12;
        }

        public bool IsBlocked(double x, double z)
        {
            foreach (GroundRect rect in Landmarks)
            {
                if (rect.Contains(x, z)) return true;
            }
            return false;
        }

        public bool IsReserved(double x, double z)
        {
            foreach ((Point centre, double radius) in Squares)
            {
                if (centre.DistanceTo(new Point(x, z)) < radius) return true;
            }
            return false;
        }
    }

    /// <summary>Gentle generated land for kingdoms whose own map does not exist yet.</summary>
    public sealed class OpenTerrain : ITerrain
    {
        private readonly double phase;
        private readonly double relief;

        public OpenTerrain(RegionId region)
        {
            phase = (int)region * 1.7;
            relief = region == RegionId.Varkhen || region == RegionId.Drakhmar ? 5 : 2.4;
        }

        public double HalfSize => 100;

        public double HeightAt(double x, double z)
        {
            double edge = Math.Max(0, (Math.Sqrt(x * x + z * z) - 45) / 55);
            return (Math.Sin(x * 0.045 + phase) * Math.Cos(z * 0.04 - phase) + 0.4 * Math.Sin(x * 0.11 - z * 0.09)) * relief * Math.Min(1, 0.25 + edge);
        }

        public bool IsWater(double x, double z) => false;

        public bool IsBlocked(double x, double z) => false;

        public bool IsReserved(double x, double z) => false;
    }
}
