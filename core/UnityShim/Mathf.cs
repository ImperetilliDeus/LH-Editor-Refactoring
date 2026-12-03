// Built only outside Unity, so code in Assets/Scripts/Core compiles without the engine. Every member must
// compute exactly what UnityEngine.Mathf computes (see Unity's published C# reference source).
using System;

namespace UnityEngine
{
    public static class Mathf
    {
        // Unity uses the smallest denormal float unless the platform flushes denormals to zero (not on x86/x64).
        public static readonly float Epsilon = float.Epsilon;

        public const float PI = (float)Math.PI;

        public const float Deg2Rad = PI * 2F / 360F;
    public const float Rad2Deg = 1F / Deg2Rad;

        public static float Sin(float f) => (float)Math.Sin(f);

        public static float Cos(float f) => (float)Math.Cos(f);

        // Unity returns 1 for zero.
        public static float Sign(float f) => f >= 0F ? 1F : -1F;

        public static int FloorToInt(float f) => (int)Math.Floor(f);

        public static int CeilToInt(float f) => (int)Math.Ceiling(f);

        public static float Abs(float f) => Math.Abs(f);

        public static bool Approximately(float a, float b)
        {
            return Abs(b - a) < Max(0.000001f * Max(Abs(a), Abs(b)), Epsilon * 8);
        }

        public static int Abs(int value) => Math.Abs(value);

        public static float Min(float a, float b) => a < b ? a : b;

        public static int Min(int a, int b) => a < b ? a : b;

        public static float Max(float a, float b) => a > b ? a : b;

        public static int Max(int a, int b) => a > b ? a : b;

        public static float Min(params float[] values)
        {
            int len = values.Length;
            if (len == 0)
            {
                return 0;
            }

            float m = values[0];
            for (int i = 1; i < len; i++)
            {
                if (values[i] < m)
                {
                    m = values[i];
                }
            }

            return m;
        }

        public static float Max(params float[] values)
        {
            int len = values.Length;
            if (len == 0)
            {
                return 0;
            }

            float m = values[0];
            for (int i = 1; i < len; i++)
            {
                if (values[i] > m)
                {
                    m = values[i];
                }
            }

            return m;
        }

        public static float Clamp(float value, float min, float max)
        {
            if (value < min)
            {
                value = min;
            }
            else if (value > max)
            {
                value = max;
            }

            return value;
        }

        public static int Clamp(int value, int min, int max)
        {
            if (value < min)
            {
                value = min;
            }
            else if (value > max)
            {
                value = max;
            }

            return value;
        }

        public static float Clamp01(float value)
        {
            if (value < 0F)
            {
                return 0F;
            }

            return value > 1F ? 1F : value;
        }

        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);

        // Math.Round rounds halves to even, exactly like Unity's implementation.
        public static int RoundToInt(float f) => (int)Math.Round(f);

        public static float Round(float f) => (float)Math.Round(f);
    public static float Floor(float f) => (float)Math.Floor(f);

    public static float Repeat(float t, float length)
    {
        return Clamp(t - Floor(t / length) * length, 0.0f, length);
    }

    public static float DeltaAngle(float current, float target)
    {
        float delta = Repeat(target - current, 360.0F);
        if (delta > 180.0F)
        {
            delta -= 360.0F;
        }

        return delta;
    }
    }
}
