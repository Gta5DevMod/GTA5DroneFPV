// GTA5DroneFPV - pure 3D vector & 4D unit quaternion math (zero gimbal lock). No game types here.
// Body frame convention (matches GTA V RAGE entity frame): +X Right, +Y Forward, +Z Up.
// Licensed CC BY-NC-SA 4.0.

using System;

namespace GTA5DroneFPV
{
    public struct Vec3
    {
        public float X;
        public float Y;
        public float Z;

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Vec3 Zero { get { return new Vec3(0f, 0f, 0f); } }

        public float LengthSq() { return X * X + Y * Y + Z * Z; }
        public float Length() { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); }

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator -(Vec3 a) { return new Vec3(-a.X, -a.Y, -a.Z); }
        public static Vec3 operator *(Vec3 a, float s) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static Vec3 operator *(float s, Vec3 a) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static float Dot(Vec3 a, Vec3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }

        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X
            );
        }

        public static float Distance(Vec3 a, Vec3 b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public static Vec3 Lerp(Vec3 a, Vec3 b, float t)
        {
            return new Vec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
        }

        public Vec3 Normalized()
        {
            float len = Length();
            return len > 1e-6f ? new Vec3(X / len, Y / len, Z / len) : Zero;
        }
    }

    public struct Quat
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public Quat(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public static Quat Identity { get { return new Quat(0f, 0f, 0f, 1f); } }

        public Quat Conjugate() { return new Quat(-X, -Y, -Z, W); }

        public Quat Normalized()
        {
            float len = (float)Math.Sqrt(X * X + Y * Y + Z * Z + W * W);
            if (len < 1e-6f) return Identity;
            float inv = 1f / len;
            return new Quat(X * inv, Y * inv, Z * inv, W * inv);
        }

        public static Quat FromAxisAngle(Vec3 axis, float radians)
        {
            Vec3 n = axis.Normalized();
            float half = radians * 0.5f;
            float s = (float)Math.Sin(half);
            float c = (float)Math.Cos(half);
            return new Quat(n.X * s, n.Y * s, n.Z * s, c).Normalized();
        }

        public static Quat Multiply(Quat a, Quat b)
        {
            return new Quat(
                a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
                a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z
            );
        }

        public static Quat Slerp(Quat a, Quat b, float t)
        {
            float dot = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;
            if (dot < 0f)
            {
                dot = -dot;
                b = new Quat(-b.X, -b.Y, -b.Z, -b.W);
            }
            if (dot > 0.9995f)
            {
                return new Quat(
                    a.X + (b.X - a.X) * t,
                    a.Y + (b.Y - a.Y) * t,
                    a.Z + (b.Z - a.Z) * t,
                    a.W + (b.W - a.W) * t).Normalized();
            }
            double theta0 = Math.Acos(dot);
            double theta = theta0 * t;
            double sinTheta = Math.Sin(theta);
            double sinTheta0 = Math.Sin(theta0);
            float s0 = (float)(Math.Cos(theta) - dot * sinTheta / sinTheta0);
            float s1 = (float)(sinTheta / sinTheta0);
            return new Quat(
                s0 * a.X + s1 * b.X,
                s0 * a.Y + s1 * b.Y,
                s0 * a.Z + s1 * b.Z,
                s0 * a.W + s1 * b.W).Normalized();
        }

        /// <summary>Transforms a vector from local/body frame to world frame.</summary>
        public Vec3 Rotate(Vec3 v)
        {
            float tx = 2f * (Y * v.Z - Z * v.Y);
            float ty = 2f * (Z * v.X - X * v.Z);
            float tz = 2f * (X * v.Y - Y * v.X);
            return new Vec3(
                v.X + W * tx + (Y * tz - Z * ty),
                v.Y + W * ty + (Z * tx - X * tz),
                v.Z + W * tz + (X * ty - Y * tx)
            );
        }

        /// <summary>Transforms a vector from world frame into local/body frame.</summary>
        public Vec3 InverseRotate(Vec3 v)
        {
            return Conjugate().Rotate(v);
        }

        /// <summary>Builds a quaternion matching GTA V rotation order 2: Rz(yaw) * Rx(pitch) * Ry(roll), in degrees.</summary>
        public static Quat FromGtaEuler(float pitchDeg, float rollDeg, float yawDeg)
        {
            const float Deg2Rad = (float)(Math.PI / 180.0);
            Quat qz = FromAxisAngle(new Vec3(0f, 0f, 1f), yawDeg * Deg2Rad);
            Quat qx = FromAxisAngle(new Vec3(1f, 0f, 0f), pitchDeg * Deg2Rad);
            Quat qy = FromAxisAngle(new Vec3(0f, 1f, 0f), rollDeg * Deg2Rad);
            return Multiply(Multiply(qz, qx), qy).Normalized();
        }

        /// <summary>Extracts GTA V rotation order 2 Euler angles (Pitch, Roll, Yaw) in degrees.</summary>
        public void ToGtaEuler(out float pitchDeg, out float rollDeg, out float yawDeg)
        {
            const float Rad2Deg = (float)(180.0 / Math.PI);
            Vec3 right = Rotate(new Vec3(1f, 0f, 0f));
            Vec3 forward = Rotate(new Vec3(0f, 1f, 0f));
            Vec3 up = Rotate(new Vec3(0f, 0f, 1f));

            float fz = forward.Z;
            if (fz > 1f) fz = 1f;
            if (fz < -1f) fz = -1f;
            pitchDeg = (float)Math.Asin(fz) * Rad2Deg;

            if (Math.Abs(fz) < 0.9999f)
            {
                yawDeg = (float)Math.Atan2(-forward.X, forward.Y) * Rad2Deg;
                rollDeg = (float)Math.Atan2(-right.Z, up.Z) * Rad2Deg;
            }
            else
            {
                rollDeg = 0f;
                yawDeg = (float)Math.Atan2(right.Y, right.X) * Rad2Deg;
            }
        }
    }

    public static class DroneMath
    {
        public const float Deg2Rad = (float)(Math.PI / 180.0);
        public const float Rad2Deg = (float)(180.0 / Math.PI);

        public static float Clamp(float v, float min, float max)
        {
            return v < min ? min : v > max ? max : v;
        }

        public static float NormalizeAngle(float deg)
        {
            while (deg > 180f) deg -= 360f;
            while (deg <= -180f) deg += 360f;
            return deg;
        }

        /// <summary>
        /// Projects a 3D world target into the tilted FPV camera's 1280x720 screen space.
        /// Returns true when the target lies inside the visible screen frustum; when false,
        /// (edgeX, edgeY) and (dirX, dirY) give the exact edge-of-screen navigation arrow position and direction.
        /// </summary>
        public static bool ProjectTargetToFpvScreen(
            Vec3 camPos, Quat droneOrientation, float camUptiltDeg, float fovVertDeg,
            Vec3 targetWorld, out float screenX, out float screenY, out float dirX, out float dirY, out bool inFront)
        {
            Quat camRot = Quat.Multiply(droneOrientation, Quat.FromAxisAngle(new Vec3(1f, 0f, 0f), camUptiltDeg * Deg2Rad)).Normalized();
            Vec3 rel = camRot.InverseRotate(targetWorld - camPos);

            // Camera frame: +X right, +Y forward (depth), +Z up
            inFront = rel.Y > 0.15f;
            float aspect = 16f / 9f;
            float tanHalfV = (float)Math.Tan(fovVertDeg * 0.5f * Deg2Rad);
            float tanHalfH = tanHalfV * aspect;

            float depth = Math.Abs(rel.Y) < 0.05f ? 0.05f : Math.Abs(rel.Y);
            float ndcX = (rel.X / depth) / tanHalfH;
            float ndcY = (rel.Z / depth) / tanHalfV; // +1 = top of screen, -1 = bottom

            if (!inFront)
            {
                // Behind camera: push direction outward to screen edge along mirrored radial vector
                ndcX = rel.X >= 0f ? Math.Max(1.4f, Math.Abs(ndcX) + 1.2f) : -Math.Max(1.4f, Math.Abs(ndcX) + 1.2f);
                ndcY = -ndcY;
            }

            float rawX = 640f + ndcX * 640f;
            float rawY = 360f - ndcY * 360f;

            float vx = rawX - 640f;
            float vy = rawY - 360f;
            float vLen = (float)Math.Sqrt(vx * vx + vy * vy);
            if (vLen < 1e-4f) { dirX = 0f; dirY = -1f; }
            else { dirX = vx / vLen; dirY = vy / vLen; }

            bool onScreen = inFront && rawX >= 90f && rawX <= 1190f && rawY >= 95f && rawY <= 610f;
            if (onScreen)
            {
                screenX = rawX;
                screenY = rawY;
                return true;
            }

            // Clamp onto a clean inset navigation ellipse/box so off-screen gates always have an unmistakable arrow
            float maxRx = 520f;
            float maxRy = 250f;
            float scale = Math.Max(Math.Abs(vx) / maxRx, Math.Abs(vy) / maxRy);
            if (scale < 1f) scale = 1f;
            screenX = 640f + vx / scale;
            screenY = 360f + vy / scale;
            return false;
        }
    }
}
