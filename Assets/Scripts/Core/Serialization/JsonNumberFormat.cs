using System;
using System.Globalization;
using System.Numerics;
using System.Text;

// Writes numbers exactly as Unity's JsonUtility does. JsonUtility widens a float to double and formats it with
// an old RapidJSON Grisu2 build: the digits round-trip but are not always the closest ones, so .NET's "R" format
// differs in the last digit for about one value in twenty. That build scales the final rounding step by a
// 10-entry power-of-ten table indexed by the number of fractional digits generated, and reads past its end
// once that number reaches 10. What it finds there is reproduced below (TableOverrunScale). The value was
// solved from about 800,000 numbers written by Unity 6000.0: every value in [3333852843, 3333988297] for
// index 10 and zero beyond it reproduce all of them, along with every number in the golden files.
public static class JsonNumberFormat
{
    private const int CachedPowerCount = 87;
    private const int MinDecimalExponent = -348;
    private const int DecimalExponentStep = 8;
    private const ulong HiddenBit = 1UL << 52;
    private const ulong SignificandMask = HiddenBit - 1;
    private const int ExponentBias = 0x3FF + 52;

    private const ulong TableOverrunScale10 = 3333920570;

    private static readonly uint[] Pow10 = { 1, 10, 100, 1000, 10000, 100000, 1000000, 10000000, 100000000, 1000000000 };
    private static readonly ulong[] CachedPowerSignificands = new ulong[CachedPowerCount];
    private static readonly int[] CachedPowerExponents = new int[CachedPowerCount];

    static JsonNumberFormat()
    {
        for (int i = 0; i < CachedPowerCount; i++)
        {
            ComputeCachedPower(MinDecimalExponent + i * DecimalExponentStep, out CachedPowerSignificands[i], out CachedPowerExponents[i]);
        }
    }

    public static void AppendFloat(StringBuilder builder, float value)
    {
        AppendDouble(builder, value);
    }

    public static void AppendDouble(StringBuilder builder, double value)
    {
        if (double.IsNaN(value))
        {
            builder.Append("NaN");
            return;
        }

        if (double.IsInfinity(value))
        {
            builder.Append(value > 0 ? "Infinity" : "-Infinity");
            return;
        }

        // Negative zero loses its sign, as in JsonUtility.
        if (value == 0)
        {
            builder.Append("0.0");
            return;
        }

        if (value < 0)
        {
            builder.Append('-');
            value = -value;
        }

        char[] digits = new char[20];
        Grisu2(value, digits, out int length, out int decimalExponent);
        Prettify(builder, digits, length, decimalExponent);
    }

    public static void AppendInteger(StringBuilder builder, long value)
    {
        builder.Append(value.ToString(CultureInfo.InvariantCulture));
    }

    public static void AppendInteger(StringBuilder builder, ulong value)
    {
        builder.Append(value.ToString(CultureInfo.InvariantCulture));
    }

    private struct DiyFp
    {
        public ulong F;
        public int E;

        public DiyFp(ulong f, int e)
        {
            F = f;
            E = e;
        }

        public static DiyFp FromDouble(double value)
        {
            ulong bits = (ulong)BitConverter.DoubleToInt64Bits(value);
            int biasedExponent = (int)((bits >> 52) & 0x7FF);
            ulong significand = bits & SignificandMask;
            return biasedExponent != 0
                ? new DiyFp(significand + HiddenBit, biasedExponent - ExponentBias)
                : new DiyFp(significand, 1 - ExponentBias);
        }

        public DiyFp Normalize()
        {
            DiyFp result = this;
            while ((result.F & (1UL << 63)) == 0)
            {
                result.F <<= 1;
                result.E--;
            }

            return result;
        }

        public void NormalizedBoundaries(out DiyFp minus, out DiyFp plus)
        {
            DiyFp upper = new DiyFp((F << 1) + 1, E - 1);
            while ((upper.F & (HiddenBit << 1)) == 0)
            {
                upper.F <<= 1;
                upper.E--;
            }

            upper.F <<= 64 - 52 - 2;
            upper.E -= 64 - 52 - 2;

            DiyFp lower = F == HiddenBit ? new DiyFp((F << 2) - 1, E - 2) : new DiyFp((F << 1) - 1, E - 1);
            lower.F <<= lower.E - upper.E;
            lower.E = upper.E;

            minus = lower;
            plus = upper;
        }

        public static DiyFp Multiply(DiyFp left, DiyFp right)
        {
            const ulong Mask32 = 0xFFFFFFFF;
            ulong a = left.F >> 32;
            ulong b = left.F & Mask32;
            ulong c = right.F >> 32;
            ulong d = right.F & Mask32;
            ulong ac = a * c;
            ulong bc = b * c;
            ulong ad = a * d;
            ulong bd = b * d;
            ulong middle = (bd >> 32) + (ad & Mask32) + (bc & Mask32);
            middle += 1UL << 31;
            return new DiyFp(ac + (ad >> 32) + (bc >> 32) + (middle >> 32), left.E + right.E + 64);
        }
    }

    private static void Grisu2(double value, char[] buffer, out int length, out int decimalExponent)
    {
        DiyFp v = DiyFp.FromDouble(value);
        v.NormalizedBoundaries(out DiyFp minus, out DiyFp plus);

        DiyFp cached = GetCachedPower(plus.E, out decimalExponent);
        DiyFp w = DiyFp.Multiply(v.Normalize(), cached);
        DiyFp wPlus = DiyFp.Multiply(plus, cached);
        DiyFp wMinus = DiyFp.Multiply(minus, cached);
        wMinus.F++;
        wPlus.F--;
        DigitGen(w, wPlus, wPlus.F - wMinus.F, buffer, out length, ref decimalExponent);
    }

    private static DiyFp GetCachedPower(int binaryExponent, out int decimalExponent)
    {
        double dk = (-61 - binaryExponent) * 0.30102999566398114 + 347;
        int k = (int)dk;
        if (dk - k > 0.0)
        {
            k++;
        }

        int index = (k >> 3) + 1;
        decimalExponent = -(MinDecimalExponent + index * DecimalExponentStep);
        return new DiyFp(CachedPowerSignificands[index], CachedPowerExponents[index]);
    }

    private static void DigitGen(DiyFp w, DiyFp mPlus, ulong delta, char[] buffer, out int length, ref int decimalExponent)
    {
        DiyFp one = new DiyFp(1UL << -mPlus.E, mPlus.E);
        ulong wpW = mPlus.F - w.F;
        uint p1 = (uint)(mPlus.F >> -one.E);
        ulong p2 = mPlus.F & (one.F - 1);
        int kappa = CountDecimalDigits(p1);
        length = 0;

        while (kappa > 0)
        {
            uint divisor = Pow10[kappa - 1];
            uint digit = p1 / divisor;
            p1 %= divisor;
            if (digit != 0 || length != 0)
            {
                buffer[length++] = (char)('0' + digit);
            }

            kappa--;
            ulong rest = ((ulong)p1 << -one.E) + p2;
            if (rest <= delta)
            {
                decimalExponent += kappa;
                GrisuRound(buffer, length, delta, rest, (ulong)Pow10[kappa] << -one.E, wpW);
                return;
            }
        }

        while (true)
        {
            p2 *= 10;
            delta *= 10;
            char digit = (char)('0' + (p2 >> -one.E));
            if (digit != '0' || length != 0)
            {
                buffer[length++] = digit;
            }

            p2 &= one.F - 1;
            kappa--;
            if (p2 < delta)
            {
                decimalExponent += kappa;
                int index = -kappa;
                ulong scale = index < Pow10.Length ? Pow10[index] : index == Pow10.Length ? TableOverrunScale10 : 0UL;
                GrisuRound(buffer, length, delta, p2, one.F, wpW * scale);
                return;
            }
        }
    }

    private static void GrisuRound(char[] buffer, int length, ulong delta, ulong rest, ulong tenKappa, ulong wpW)
    {
        while (rest < wpW && delta - rest >= tenKappa &&
               (rest + tenKappa < wpW || wpW - rest > rest + tenKappa - wpW))
        {
            buffer[length - 1]--;
            rest += tenKappa;
        }
    }

    private static int CountDecimalDigits(uint value)
    {
        int count = 1;
        while (count < 10 && value >= Pow10[count])
        {
            count++;
        }

        return count;
    }

    private static void Prettify(StringBuilder builder, char[] digits, int length, int k)
    {
        int kk = length + k;
        if (k >= 0 && kk <= 21)
        {
            builder.Append(digits, 0, length);
            builder.Append('0', k);
            builder.Append(".0");
        }
        else if (kk > 0 && kk <= 21)
        {
            builder.Append(digits, 0, kk);
            builder.Append('.');
            builder.Append(digits, kk, length - kk);
        }
        else if (kk > -6 && kk <= 0)
        {
            builder.Append("0.");
            builder.Append('0', -kk);
            builder.Append(digits, 0, length);
        }
        else if (length == 1)
        {
            builder.Append(digits[0]);
            builder.Append('e');
            builder.Append((kk - 1).ToString(CultureInfo.InvariantCulture));
        }
        else
        {
            builder.Append(digits[0]);
            builder.Append('.');
            builder.Append(digits, 1, length - 1);
            builder.Append('e');
            builder.Append((kk - 1).ToString(CultureInfo.InvariantCulture));
        }
    }

    // RapidJSON ships these 64-bit significands as a table; computing them exactly gives the same values.
    private static void ComputeCachedPower(int decimalExponent, out ulong significand, out int binaryExponent)
    {
        BigInteger lowerBound = BigInteger.One << 63;
        BigInteger upperBound = BigInteger.One << 64;
        BigInteger scaled;
        int exponent;
        if (decimalExponent >= 0)
        {
            BigInteger power = BigInteger.Pow(10, decimalExponent);
            exponent = BitLength(power) - 64;
            scaled = exponent > 0 ? RoundedDivide(power, BigInteger.One << exponent) : power << -exponent;
        }
        else
        {
            BigInteger divisor = BigInteger.Pow(10, -decimalExponent);
            int shift = 63 + BitLength(divisor);
            scaled = RoundedDivide(BigInteger.One << shift, divisor);
            exponent = -shift;
            while (scaled >= upperBound)
            {
                shift--;
                scaled = RoundedDivide(BigInteger.One << shift, divisor);
                exponent = -shift;
            }
        }

        if (scaled >= upperBound)
        {
            scaled >>= 1;
            exponent++;
        }

        if (scaled < lowerBound)
        {
            throw new InvalidOperationException("Cached power out of range.");
        }

        significand = (ulong)scaled;
        binaryExponent = exponent;
    }

    private static BigInteger RoundedDivide(BigInteger numerator, BigInteger denominator)
    {
        return (numerator * 2 + denominator) / (denominator * 2);
    }

    private static int BitLength(BigInteger value)
    {
        int length = 0;
        while (value > 0)
        {
            value >>= 1;
            length++;
        }

        return length;
    }
}
