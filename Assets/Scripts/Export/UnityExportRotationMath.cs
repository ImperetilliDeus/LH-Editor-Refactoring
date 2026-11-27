using UnityEngine;

namespace LH.Export
{
    // Unity's own Quaternion maths for the export, so desktop exports keep their exact float output.
    public sealed class UnityExportRotationMath : ILhExportRotationMath
    {
        public static readonly UnityExportRotationMath Instance = new UnityExportRotationMath();

        public LhExportRotation FromToRotation(Vector3 from, Vector3 to)
        {
            return ToExport(Quaternion.FromToRotation(from, to));
        }

        public Vector3 EulerAngles(LhExportRotation rotation)
        {
            return ToUnity(rotation).eulerAngles;
        }

        public Vector3 InverseRotate(LhExportRotation rotation, Vector3 vector)
        {
            return Quaternion.Inverse(ToUnity(rotation)) * vector;
        }

        public LhExportRotation InverseMultiply(LhExportRotation root, LhExportRotation target)
        {
            return ToExport(Quaternion.Inverse(ToUnity(root)) * ToUnity(target));
        }

        public static LhExportRotation ToExport(Quaternion rotation)
        {
            return new LhExportRotation(rotation.x, rotation.y, rotation.z, rotation.w);
        }

        public static Quaternion ToUnity(LhExportRotation rotation)
        {
            return new Quaternion(rotation.x, rotation.y, rotation.z, rotation.w);
        }
    }
}
