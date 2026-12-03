using System;
using System.Collections.Generic;
using UnityEngine;

namespace LH.Web.Plan
{
    // Where a door or window model goes, as WallOpening.ApplyModelPrefab and ParametricOpeningModel place it in the
    // editor: the prefab root's world matrix and, for parametric models, each part's local transform. Everything is
    // in Unity's left-handed space; the page turns it right-handed.
    //
    // The editor's chain: the opening (at its centre, facing along the wall or against it when flipped, scaled to
    // depth x height x width) > ModelRoot (the catalog offset in opening units, scaled back to world units) >
    // ModelRotationRoot (the catalog turn, then -90 degrees about Y so the model's X runs along the wall) >
    // ModelScaleRoot (the multiplier, or for plain models size / reference size on the fitted axes) > the prefab
    // root's own transform.
    public static class OpeningModelPose
    {
        private const float MinimumSize = 0.0001f;

        public static bool TryBuild(LhWebOpeningType type, Vector3 wallDirection, Vector3 center, float width, float height, float depth, bool flipped, PlanOpening target)
        {
            if (type == null || string.IsNullOrEmpty(type.model))
            {
                return false;
            }

            Vector3 forward = flipped ? -wallDirection : wallDirection;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            Vector3 modelOffset = type.modelLocalPosition.ToVector3();
            var openingScale = new Vector3(depth, height, width);
            Vector3 multiplier = Max(type.modelScaleMultiplier.ToVector3());
            Vector3 scaleRoot = type.parametricModel ? multiplier : FitScale(type, multiplier, new Vector3(width, height, depth));

            double[] matrix = Translation(center);
            matrix = Multiply(matrix, Rotation(Euler(new Vector3(0f, yaw, 0f))));
            matrix = Multiply(matrix, Translation(Vector3.Scale(openingScale, modelOffset)));
            matrix = Multiply(matrix, Rotation(Multiply(Euler(type.modelLocalEulerAngles.ToVector3()), Euler(new Vector3(0f, -90f, 0f)))));
            matrix = Multiply(matrix, Scale(scaleRoot));
            matrix = Multiply(matrix, Translation(type.rootPosition.ToVector3()));
            matrix = Multiply(matrix, Rotation(ToTuple(type.rootRotation)));
            matrix = Multiply(matrix, Scale(type.rootScale.ToVector3()));

            target.Model = type.model;
            target.ModelMatrix = new List<float>(16);
            foreach (double value in matrix)
            {
                target.ModelMatrix.Add((float)value);
            }

            if (type.parametricModel && type.parts.Count > 0)
            {
                var rotations = new Dictionary<string, LhWebQuaternion>(StringComparer.Ordinal);
                var sources = new List<ParametricPartSource>(type.parts.Count);
                foreach (LhWebOpeningPart part in type.parts)
                {
                    rotations[part.name] = part.localRotation;
                    sources.Add(part.ToSource());
                }

                string profileKey = ParametricOpeningProfiles.NormalizeProfileKey(type.parametricProfileKey);
                List<ParametricPartPose> poses = ParametricOpeningSolver.Solve(
                    type.parametricProfileKey,
                    type.usesBlenderLocalAxes,
                    type.rootScale.ToVector3(),
                    type.railingBarPitch,
                    sources,
                    new Vector3(width, height, depth),
                    type.modelReferenceSize.ToVector3());
                foreach (ParametricPartPose pose in poses)
                {
                    (double x, double y, double z, double w) rotation = pose.Rotation switch
                    {
                        ParametricPartRotation.Identity => (0, 0, 0, 1),
                        ParametricPartRotation.Euler => Euler(pose.EulerAngles),
                        _ => rotations.TryGetValue(pose.Source, out LhWebQuaternion? authored) ? ToTuple(authored) : (0, 0, 0, 1),
                    };
                    target.ModelParts.Add(new PlanModelPart
                    {
                        Name = pose.Name,
                        Source = pose.Source,
                        Active = pose.Active,
                        Position = PlanVector3.From(pose.Position),
                        Rotation = new List<float> { (float)rotation.x, (float)rotation.y, (float)rotation.z, (float)rotation.w },
                        Scale = PlanVector3.From(pose.Scale),
                        Material = PlanPartMaterial.From(ParametricOpeningPartMaterials.Resolve(pose.Name, profileKey)),
                    });
                }
            }

            return true;
        }

        // WallOpening.CalculateReferenceModelScale.
        private static Vector3 FitScale(LhWebOpeningType type, Vector3 multiplier, Vector3 size)
        {
            Vector3 reference = Max(type.modelReferenceSize.ToVector3());
            return new Vector3(
                type.fitWidth ? multiplier.x * size.x / reference.x : multiplier.x,
                type.fitHeight ? multiplier.y * size.y / reference.y : multiplier.y,
                type.fitDepth ? multiplier.z * size.z / reference.z : multiplier.z);
        }

        private static Vector3 Max(Vector3 value)
        {
            return new Vector3(Mathf.Max(MinimumSize, value.x), Mathf.Max(MinimumSize, value.y), Mathf.Max(MinimumSize, value.z));
        }

        private static (double x, double y, double z, double w) ToTuple(LhWebQuaternion q)
        {
            return q == null ? (0, 0, 0, 1) : (q.x, q.y, q.z, q.w);
        }

        // Unity's Quaternion.Euler: Z, then X, then Y.
        private static (double x, double y, double z, double w) Euler(Vector3 degrees)
        {
            return Multiply(Multiply(Axis(0, 1, 0, degrees.y), Axis(1, 0, 0, degrees.x)), Axis(0, 0, 1, degrees.z));
        }

        private static (double x, double y, double z, double w) Axis(double ax, double ay, double az, double degrees)
        {
            double half = degrees * Math.PI / 360.0;
            double s = Math.Sin(half);
            return (ax * s, ay * s, az * s, Math.Cos(half));
        }

        private static (double x, double y, double z, double w) Multiply((double x, double y, double z, double w) a, (double x, double y, double z, double w) b)
        {
            return (
                a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
                a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
                a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
                a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        }

        // 4 x 4 matrices for column vectors, stored column by column (as glTF and three.js read them).
        private static double[] Translation(Vector3 t)
        {
            return new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, t.x, t.y, t.z, 1 };
        }

        private static double[] Scale(Vector3 s)
        {
            return new double[] { s.x, 0, 0, 0, 0, s.y, 0, 0, 0, 0, s.z, 0, 0, 0, 0, 1 };
        }

        private static double[] Rotation((double x, double y, double z, double w) q)
        {
            double length = Math.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            double x = q.x / length, y = q.y / length, z = q.z / length, w = q.w / length;
            return new double[]
            {
                1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w), 0,
                2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w), 0,
                2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y), 0,
                0, 0, 0, 1,
            };
        }

        private static double[] Multiply(double[] a, double[] b)
        {
            var result = new double[16];
            for (int column = 0; column < 4; column++)
            {
                for (int row = 0; row < 4; row++)
                {
                    double sum = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        sum += a[k * 4 + row] * b[column * 4 + k];
                    }

                    result[column * 4 + row] = sum;
                }
            }

            return result;
        }
    }
}
