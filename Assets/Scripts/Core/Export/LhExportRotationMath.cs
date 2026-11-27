using System;
using UnityEngine;

// Managed rotation maths for builds without the Unity engine. Products and vector rotation use the formulas of
// Unity's published C# source. FromToRotation, Inverse and eulerAngles are native in Unity, so these
// implementations agree with it only to within float rounding (LhExportRotationMathTests measures the gap).
public sealed class LhExportRotationMath : ILhExportRotationMath
{
    private const double ParallelEpsilon = 1e-6;
    // Unity keeps an angle negative while it is above -0.0001 radians, so noise around zero stays near zero.
    private const float NegativeFlip = -0.0001f * 57.29578f;
    private const float PositiveFlip = 360f + NegativeFlip;

    public static readonly LhExportRotationMath Instance = new LhExportRotationMath();

    public LhExportRotation FromToRotation(Vector3 from, Vector3 to)
    {
        double fx = from.x, fy = from.y, fz = from.z;
        double tx = to.x, ty = to.y, tz = to.z;
        double fromLength = Math.Sqrt(fx * fx + fy * fy + fz * fz);
        double toLength = Math.Sqrt(tx * tx + ty * ty + tz * tz);
        if (fromLength < ParallelEpsilon || toLength < ParallelEpsilon)
        {
            return LhExportRotation.Identity;
        }

        fx /= fromLength;
        fy /= fromLength;
        fz /= fromLength;
        tx /= toLength;
        ty /= toLength;
        tz /= toLength;
        double dot = fx * tx + fy * ty + fz * tz;
        if (dot >= 1.0 - ParallelEpsilon)
        {
            return LhExportRotation.Identity;
        }

        if (dot <= -1.0 + ParallelEpsilon)
        {
            // Half turn about the axis closest to up that is perpendicular to the direction, so a wall turned
            // around stays upright.
            double ax = -fy * fx;
            double ay = 1.0 - fy * fy;
            double az = -fy * fz;
            double axisLength = Math.Sqrt(ax * ax + ay * ay + az * az);
            if (axisLength < ParallelEpsilon)
            {
                ax = 1.0 - fx * fx;
                ay = -fx * fy;
                az = -fx * fz;
                axisLength = Math.Sqrt(ax * ax + ay * ay + az * az);
            }

            return new LhExportRotation((float)(ax / axisLength), (float)(ay / axisLength), (float)(az / axisLength), 0f);
        }

        double cx = fy * tz - fz * ty;
        double cy = fz * tx - fx * tz;
        double cz = fx * ty - fy * tx;
        double cw = 1.0 + dot;
        double length = Math.Sqrt(cx * cx + cy * cy + cz * cz + cw * cw);
        return new LhExportRotation((float)(cx / length), (float)(cy / length), (float)(cz / length), (float)(cw / length));
    }

    // Unity's Euler order: Z first, then X, then Y.
    public Vector3 EulerAngles(LhExportRotation rotation)
    {
        double x = rotation.x, y = rotation.y, z = rotation.z, w = rotation.w;
        double sinX = 2.0 * (w * x - y * z);
        double angleX;
        double angleY;
        double angleZ;
        if (Math.Abs(sinX) >= 0.9999999)
        {
            angleX = Math.PI * 0.5 * Math.Sign(sinX);
            angleY = Math.Atan2(2.0 * (x * z - w * y) * -Math.Sign(sinX), 1.0 - 2.0 * (y * y + z * z));
            angleZ = 0.0;
        }
        else
        {
            angleX = Math.Asin(sinX);
            angleY = Math.Atan2(2.0 * (w * y + x * z), 1.0 - 2.0 * (x * x + y * y));
            angleZ = Math.Atan2(2.0 * (w * z + x * y), 1.0 - 2.0 * (x * x + z * z));
        }

        const double RadiansToDegrees = 180.0 / Math.PI;
        return new Vector3(
            MakePositive((float)(angleX * RadiansToDegrees)),
            MakePositive((float)(angleY * RadiansToDegrees)),
            MakePositive((float)(angleZ * RadiansToDegrees)));
    }

    public Vector3 InverseRotate(LhExportRotation rotation, Vector3 vector)
    {
        return Rotate(Inverse(rotation), vector);
    }

    public LhExportRotation InverseMultiply(LhExportRotation root, LhExportRotation target)
    {
        return Multiply(Inverse(root), target);
    }

    private static LhExportRotation Inverse(LhExportRotation rotation)
    {
        float lengthSquared = rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w;
        if (lengthSquared <= 0f)
        {
            return LhExportRotation.Identity;
        }

        float scale = 1f / lengthSquared;
        return new LhExportRotation(-rotation.x * scale, -rotation.y * scale, -rotation.z * scale, rotation.w * scale);
    }

    private static LhExportRotation Multiply(LhExportRotation lhs, LhExportRotation rhs)
    {
        return new LhExportRotation(
            lhs.w * rhs.x + lhs.x * rhs.w + lhs.y * rhs.z - lhs.z * rhs.y,
            lhs.w * rhs.y + lhs.y * rhs.w + lhs.z * rhs.x - lhs.x * rhs.z,
            lhs.w * rhs.z + lhs.z * rhs.w + lhs.x * rhs.y - lhs.y * rhs.x,
            lhs.w * rhs.w - lhs.x * rhs.x - lhs.y * rhs.y - lhs.z * rhs.z);
    }

    private static Vector3 Rotate(LhExportRotation rotation, Vector3 point)
    {
        float x = rotation.x * 2f;
        float y = rotation.y * 2f;
        float z = rotation.z * 2f;
        float xx = rotation.x * x;
        float yy = rotation.y * y;
        float zz = rotation.z * z;
        float xy = rotation.x * y;
        float xz = rotation.x * z;
        float yz = rotation.y * z;
        float wx = rotation.w * x;
        float wy = rotation.w * y;
        float wz = rotation.w * z;
        return new Vector3(
            (1f - (yy + zz)) * point.x + (xy - wz) * point.y + (xz + wy) * point.z,
            (xy + wz) * point.x + (1f - (xx + zz)) * point.y + (yz - wx) * point.z,
            (xz - wy) * point.x + (yz + wx) * point.y + (1f - (xx + yy)) * point.z);
    }

    private static float MakePositive(float degrees)
    {
        if (degrees < NegativeFlip)
        {
            return degrees + 360f;
        }

        return degrees > PositiveFlip ? degrees - 360f : degrees;
    }
}
