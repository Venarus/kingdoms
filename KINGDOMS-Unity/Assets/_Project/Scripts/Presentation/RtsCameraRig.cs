using System;

namespace Kingdoms.Presentation
{
    public readonly struct CameraPose
    {
        public readonly double X;
        public readonly double Y;
        public readonly double Z;
        public readonly double PitchDegrees;
        public readonly double YawDegrees;

        public CameraPose(double x, double y, double z, double pitch, double yaw)
        {
            X = x;
            Y = y;
            Z = z;
            PitchDegrees = pitch;
            YawDegrees = yaw;
        }
    }

    /// <summary>
    /// Strategy camera without engine types: a target on the ground, a yaw and a distance.
    /// Unity axes: +Z forward, yaw clockwise seen from above. A thin component feeds it input
    /// and copies the pose to the camera.
    /// </summary>
    public sealed class RtsCameraRig
    {
        public const double MinPitch = 32;
        public const double MaxPitch = 50;

        private double goalX;
        private double goalZ;
        private double goalYaw;
        private double goalDistance;

        public RtsCameraRig(double bounds, double minDistance = 16, double maxDistance = 210)
        {
            if (bounds <= 0 || minDistance <= 0 || maxDistance <= minDistance) throw new ArgumentException("Invalid camera limits");
            Bounds = bounds;
            MinDistance = minDistance;
            MaxDistance = maxDistance;
            JumpTo(0, 0, 45, 90);
        }

        /// <summary>Half size of the ground the camera may look at. Changes with the map.</summary>
        public double Bounds { get; set; }

        public double MinDistance { get; }

        public double MaxDistance { get; }

        public double X { get; private set; }

        public double Z { get; private set; }

        public double YawDegrees { get; private set; }

        public double Distance { get; private set; }

        public void JumpTo(double x, double z, double yawDegrees, double distance)
        {
            goalX = X = Clamp(x, -Bounds, Bounds);
            goalZ = Z = Clamp(z, -Bounds, Bounds);
            goalYaw = YawDegrees = yawDegrees;
            goalDistance = Distance = Clamp(distance, MinDistance, MaxDistance);
        }

        /// <summary>right and forward are -1 to 1. Speed grows with height, diagonals are not faster.</summary>
        public void Pan(double right, double forward, double deltaTime)
        {
            double size = Math.Sqrt(right * right + forward * forward);
            if (size < 1e-9) return;
            double step = goalDistance * 0.85 * deltaTime / Math.Max(size, 1);
            double yaw = goalYaw * Math.PI / 180;
            goalX = Clamp(goalX + (right * Math.Cos(yaw) + forward * Math.Sin(yaw)) * step, -Bounds, Bounds);
            goalZ = Clamp(goalZ + (-right * Math.Sin(yaw) + forward * Math.Cos(yaw)) * step, -Bounds, Bounds);
        }

        public void Rotate(double degrees)
        {
            goalYaw += degrees;
        }

        /// <summary>One wheel notch is 1. Positive values move closer.</summary>
        public void Zoom(double notches)
        {
            goalDistance = Clamp(goalDistance * Math.Exp(-notches * 0.13), MinDistance, MaxDistance);
        }

        /// <summary>Frame-rate independent smoothing towards the goal.</summary>
        public void Update(double deltaTime)
        {
            double k = 1 - Math.Exp(-9 * deltaTime);
            X += (goalX - X) * k;
            Z += (goalZ - Z) * k;
            YawDegrees += (goalYaw - YawDegrees) * k;
            Distance += (goalDistance - Distance) * k;
        }

        public CameraPose GetPose(double groundHeight)
        {
            double t = Math.Log(Distance / MinDistance) / Math.Log(MaxDistance / MinDistance);
            double pitch = MinPitch + (MaxPitch - MinPitch) * Clamp(t, 0, 1);
            double radians = pitch * Math.PI / 180;
            double yaw = YawDegrees * Math.PI / 180;
            double flat = Math.Cos(radians) * Distance;
            return new CameraPose(X - Math.Sin(yaw) * flat, groundHeight + 2 + Math.Sin(radians) * Distance, Z - Math.Cos(yaw) * flat, pitch, YawDegrees);
        }

        /// <summary>-1, 0 or 1 for a pointer coordinate near the lower or upper screen edge.</summary>
        public static int EdgeScroll(double position, double size, double margin)
        {
            if (position < 0 || position > size) return 0;
            if (position <= margin) return -1;
            return position >= size - margin ? 1 : 0;
        }

        private static double Clamp(double value, double min, double max)
        {
            return Math.Max(min, Math.Min(max, value));
        }
    }
}
