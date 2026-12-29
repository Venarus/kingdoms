using System;
using System.Collections.Generic;

namespace Kingdoms.Core
{
    public readonly struct Point
    {
        public readonly double X;
        public readonly double Z;

        public Point(double x, double z)
        {
            X = x;
            Z = z;
        }

        public double DistanceTo(Point other)
        {
            double dx = other.X - X;
            double dz = other.Z - Z;
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>Walkable cells of the map and A* search on them. Buildings block and free cells at runtime.</summary>
    public sealed class PathGrid
    {
        public const double MaxSlope = 0.95;

        private readonly int size;
        private readonly double cell;
        private readonly double half;
        private readonly bool[] ground;
        private readonly byte[] obstacles;
        private double[] cost;
        private int[] parent;
        private int[] seen;
        private int[] closed;
        private Node[] heap;
        private int heapCount;
        private int stamp;

        public PathGrid(ITerrain terrain, double cellSize = 2.5)
        {
            half = terrain.HalfSize;
            size = (int)Math.Ceiling(half * 2 / cellSize);
            cell = half * 2 / size;
            ground = new bool[size * size];
            obstacles = new byte[size * size];
            for (int j = 0; j < size; j += 1)
            {
                for (int i = 0; i < size; i += 1)
                {
                    Point p = Center(j * size + i);
                    double e = cell / 2;
                    double dx = Math.Abs(terrain.HeightAt(p.X + e, p.Z) - terrain.HeightAt(p.X - e, p.Z)) / cell;
                    double dz = Math.Abs(terrain.HeightAt(p.X, p.Z + e) - terrain.HeightAt(p.X, p.Z - e)) / cell;
                    ground[j * size + i] = !terrain.IsWater(p.X, p.Z) && !terrain.IsBlocked(p.X, p.Z) && Math.Sqrt(dx * dx + dz * dz) <= MaxSlope;
                }
            }
        }

        public bool IsWalkable(Point p)
        {
            return Free(IndexOf(p));
        }

        public void Block(double x, double z, double sizeX, double sizeZ)
        {
            Mark(x, z, sizeX, sizeZ, 1);
        }

        public void Unblock(double x, double z, double sizeX, double sizeZ)
        {
            Mark(x, z, sizeX, sizeZ, -1);
        }

        /// <summary>Corner points from start to goal without the start, or null when there is no way.</summary>
        public List<Point> Find(Point from, Point to)
        {
            int start = Nearest(IndexOf(from));
            int goal = Nearest(IndexOf(to));
            if (start < 0 || goal < 0) return null;
            if (Visible(from, to) && Free(IndexOf(to))) return new List<Point> { to };

            // Arrays with a stamp instead of dictionaries: nothing is allocated or cleared per search.
            if (cost == null)
            {
                cost = new double[size * size];
                parent = new int[size * size];
                seen = new int[size * size];
                closed = new int[size * size];
                heap = new Node[1024];
            }
            stamp += 1;
            heapCount = 0;
            cost[start] = 0;
            seen[start] = stamp;
            Push(new Node(Estimate(start, goal), start));
            while (heapCount > 0)
            {
                Node node = Pop();
                if (closed[node.Cell] == stamp) continue;
                closed[node.Cell] = stamp;
                if (node.Cell == goal) return Smooth(from, to, goal, start);
                int cx = node.Cell % size;
                int cz = node.Cell / size;
                for (int dz = -1; dz <= 1; dz += 1)
                {
                    for (int dx = -1; dx <= 1; dx += 1)
                    {
                        if ((dx == 0 && dz == 0) || !Free(cx + dx, cz + dz)) continue;
                        // No squeezing diagonally between two blocked corners.
                        if (dx != 0 && dz != 0 && (!Free(cx + dx, cz) || !Free(cx, cz + dz))) continue;
                        int next = (cz + dz) * size + cx + dx;
                        double total = cost[node.Cell] + (dx != 0 && dz != 0 ? 1.41421356 : 1);
                        if (seen[next] == stamp && cost[next] <= total) continue;
                        cost[next] = total;
                        seen[next] = stamp;
                        parent[next] = node.Cell;
                        Push(new Node(total + Estimate(next, goal), next));
                    }
                }
            }
            return null;
        }

        private void Push(Node node)
        {
            if (heapCount == heap.Length) Array.Resize(ref heap, heap.Length * 2);
            int at = heapCount;
            heapCount += 1;
            while (at > 0)
            {
                int above = (at - 1) / 2;
                if (heap[above].CompareTo(node) <= 0) break;
                heap[at] = heap[above];
                at = above;
            }
            heap[at] = node;
        }

        private Node Pop()
        {
            Node top = heap[0];
            heapCount -= 1;
            Node last = heap[heapCount];
            int at = 0;
            while (at * 2 + 1 < heapCount)
            {
                int below = at * 2 + 1;
                if (below + 1 < heapCount && heap[below + 1].CompareTo(heap[below]) < 0) below += 1;
                if (last.CompareTo(heap[below]) <= 0) break;
                heap[at] = heap[below];
                at = below;
            }
            heap[at] = last;
            return top;
        }

        private List<Point> Smooth(Point from, Point to, int goal, int start)
        {
            var cells = new List<Point>();
            for (int at = goal; at != start; at = parent[at]) cells.Add(Center(at));
            cells.Reverse();
            if (Free(IndexOf(to))) cells.Add(to);
            var result = new List<Point>();
            Point corner = from;
            for (int i = 0; i < cells.Count; i += 1)
            {
                if (i + 1 < cells.Count && Visible(corner, cells[i + 1])) continue;
                corner = cells[i];
                result.Add(corner);
            }
            return result;
        }

        private bool Visible(Point a, Point b)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / (cell * 0.4)));
            for (int i = 1; i <= steps; i += 1)
            {
                double t = (double)i / steps;
                if (!Free(IndexOf(new Point(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t)))) return false;
            }
            return true;
        }

        private void Mark(double x, double z, double sizeX, double sizeZ, int change)
        {
            for (int j = Clamp(z - sizeZ / 2); j <= Clamp(z + sizeZ / 2); j += 1)
            {
                for (int i = Clamp(x - sizeX / 2); i <= Clamp(x + sizeX / 2); i += 1)
                {
                    Point p = Center(j * size + i);
                    if (Math.Abs(p.X - x) > sizeX / 2 || Math.Abs(p.Z - z) > sizeZ / 2) continue;
                    obstacles[j * size + i] = (byte)Math.Max(0, obstacles[j * size + i] + change);
                }
            }
        }

        private int Nearest(int index)
        {
            if (Free(index)) return index;
            int cx = index % size;
            int cz = index / size;
            for (int r = 1; r < 16; r += 1)
            {
                int best = -1;
                int distance = int.MaxValue;
                for (int dz = -r; dz <= r; dz += 1)
                {
                    for (int dx = -r; dx <= r; dx += 1)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r || !Free(cx + dx, cz + dz)) continue;
                        int d = dx * dx + dz * dz;
                        if (d >= distance) continue;
                        distance = d;
                        best = (cz + dz) * size + cx + dx;
                    }
                }
                if (best >= 0) return best;
            }
            return -1;
        }

        private int Clamp(double value)
        {
            return Math.Max(0, Math.Min(size - 1, (int)Math.Floor((value + half) / cell)));
        }

        private int IndexOf(Point p)
        {
            return Clamp(p.Z) * size + Clamp(p.X);
        }

        private Point Center(int index)
        {
            return new Point((index % size + 0.5) * cell - half, (index / size + 0.5) * cell - half);
        }

        private bool Free(int index)
        {
            return ground[index] && obstacles[index] == 0;
        }

        private bool Free(int x, int z)
        {
            return x >= 0 && z >= 0 && x < size && z < size && Free(z * size + x);
        }

        private double Estimate(int a, int b)
        {
            int dx = Math.Abs(a % size - b % size);
            int dz = Math.Abs(a / size - b / size);
            return Math.Max(dx, dz) + 0.41421356 * Math.Min(dx, dz);
        }

        private readonly struct Node : IComparable<Node>
        {
            public readonly double Priority;
            public readonly int Cell;

            public Node(double priority, int cell)
            {
                Priority = priority;
                Cell = cell;
            }

            public int CompareTo(Node other)
            {
                int order = Priority.CompareTo(other.Priority);
                return order != 0 ? order : Cell.CompareTo(other.Cell);
            }
        }
    }
}
