// A rotation as a unit quaternion, with the same component layout as UnityEngine.Quaternion.
public struct LhExportRotation
{
    public float x;
    public float y;
    public float z;
    public float w;

    public LhExportRotation(float x, float y, float z, float w)
    {
        this.x = x;
        this.y = y;
        this.z = z;
        this.w = w;
    }

    public static LhExportRotation Identity => new LhExportRotation(0f, 0f, 0f, 1f);
}

// The rotation operations the export needs. The desktop passes Unity's own Quaternion maths so its output stays
// byte-identical with earlier exports; LhExportRotationMath is a managed stand-in whose results can differ
// from Unity's native code in the last float bits.
public interface ILhExportRotationMath
{
    LhExportRotation FromToRotation(UnityEngine.Vector3 from, UnityEngine.Vector3 to);

    // Euler angles in degrees, as Quaternion.eulerAngles returns them.
    UnityEngine.Vector3 EulerAngles(LhExportRotation rotation);

    // Quaternion.Inverse(rotation) * vector.
    UnityEngine.Vector3 InverseRotate(LhExportRotation rotation, UnityEngine.Vector3 vector);

    // Quaternion.Inverse(root) * target.
    LhExportRotation InverseMultiply(LhExportRotation root, LhExportRotation target);
}
