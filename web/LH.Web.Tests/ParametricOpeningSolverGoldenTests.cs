using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;
using Quaternion = System.Numerics.Quaternion;

// ParametricOpeningSolver, fed only the authored parts the catalog export wrote, poses the parametric door and
// window models as the editor's ParametricOpeningModel does: compared with the editor's golden part transforms
// (Assets/Tests/Editor/Fixtures/Golden/parametric-*.txt). The golden runs five sizes one after another on one
// instance, while the solver always starts from the prefab, so the first size is compared in full and later sizes
// by transform only; models that copy louver blades from an already moved blade are compared at the first size.
public class ParametricOpeningSolverGoldenTests
{
    private const float Tolerance = 2e-4f;
    private static readonly string[] CopiesFromMovedParts = { "A002", "A004" };

    private static IEnumerable<string> ParametricTypes()
    {
        return SceneExporter.Catalog.openingTypes.Where(type => type.parametricModel && type.parts.Count > 0).Select(type => type.typeKey);
    }

    [TestCaseSource(nameof(ParametricTypes))]
    public void Solve_MatchesTheEditorsGoldenPartTransforms(string typeKey)
    {
        LhWebOpeningType type = SceneExporter.Catalog.openingTypes.Single(candidate => candidate.typeKey == typeKey);
        string path = Path.Combine(RepositoryRoot(), "Assets", "Tests", "Editor", "Fixtures", "Golden", $"parametric-{typeKey}.txt");
        Assume.That(File.Exists(path), Is.True, path);
        List<ParametricPartSource> sources = type.parts.Select(part => part.ToSource()).ToList();
        Dictionary<string, Quaternion> rotations = type.parts.ToDictionary(part => part.name, part => new Quaternion(part.localRotation.x, part.localRotation.y, part.localRotation.z, part.localRotation.w));
        int steps = CopiesFromMovedParts.Contains(typeKey) ? 1 : 5;
        var failures = new List<string>();
        foreach ((int step, Vector3 target, List<string[]> lines) in ReadSteps(path).Take(steps))
        {
            List<ParametricPartPose> poses = ParametricOpeningSolver.Solve(
                type.parametricProfileKey,
                type.usesBlenderLocalAxes,
                type.rootScale.ToVector3(),
                type.railingBarPitch,
                sources,
                target,
                type.modelReferenceSize.ToVector3());
            foreach (string[] line in lines)
            {
                string name = line[1];
                ParametricPartPose? pose = poses.FirstOrDefault(candidate => candidate.Name == name);
                bool goldenActive = line[2] == "True";
                if (pose == null)
                {
                    if (goldenActive && step == 0)
                    {
                        failures.Add($"step {step} {name}: missing");
                    }

                    continue;
                }

                if (step == 0 && pose.Active != goldenActive)
                {
                    failures.Add($"step {step} {name}: active {pose.Active} != {goldenActive}");
                }

                if (!goldenActive || !pose.Active)
                {
                    continue;
                }

                Compare(failures, step, name, "position", pose.Position, Vector(line[3]));
                Compare(failures, step, name, "scale", pose.Scale, Vector(line[5]));
                Quaternion expected = Rotation(line[4]);
                Quaternion actual = pose.Rotation switch
                {
                    ParametricPartRotation.Identity => new Quaternion(0f, 0f, 0f, 1f),
                    ParametricPartRotation.Euler => UnityEuler(pose.EulerAngles),
                    _ => rotations[pose.Source],
                };
                float dot = Math.Abs(Quaternion.Dot(expected, actual));
                if (dot < 1f - 1e-4f)
                {
                    failures.Add($"step {step} {name}: rotation {actual} != {expected}");
                }
            }
        }

        Assert.That(failures, Is.Empty, string.Join("\n", failures.Take(20)));
    }

    private static void Compare(List<string> failures, int step, string name, string what, Vector3 actual, Vector3 expected)
    {
        float scale = Math.Max(1f, Math.Max(Math.Abs(expected.x), Math.Max(Math.Abs(expected.y), Math.Abs(expected.z))));
        if (Math.Abs(actual.x - expected.x) > Tolerance * scale || Math.Abs(actual.y - expected.y) > Tolerance * scale || Math.Abs(actual.z - expected.z) > Tolerance * scale)
        {
            failures.Add($"step {step} {name}: {what} {actual.x},{actual.y},{actual.z} != {expected.x},{expected.y},{expected.z}");
        }
    }

    // Unity's Quaternion.Euler: Z, then X, then Y.
    private static Quaternion UnityEuler(Vector3 degrees)
    {
        static (double x, double y, double z, double w) Axis(double ax, double ay, double az, double angle)
        {
            double half = angle * Math.PI / 360.0;
            double s = Math.Sin(half);
            return (ax * s, ay * s, az * s, Math.Cos(half));
        }

        static (double x, double y, double z, double w) Multiply((double x, double y, double z, double w) a, (double x, double y, double z, double w) b)
        {
            return (
                a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
                a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
                a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
                a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        }

        var q = Multiply(Multiply(Axis(0, 1, 0, degrees.y), Axis(1, 0, 0, degrees.x)), Axis(0, 0, 1, degrees.z));
        return new Quaternion((float)q.x, (float)q.y, (float)q.z, (float)q.w);
    }

    private static IEnumerable<(int Step, Vector3 Target, List<string[]> Lines)> ReadSteps(string path)
    {
        int step = -1;
        Vector3 target = Vector3.zero;
        var lines = new List<string[]>();
        foreach (string raw in File.ReadAllLines(path))
        {
            if (raw.StartsWith("step ", StringComparison.Ordinal))
            {
                if (step >= 0)
                {
                    yield return (step, target, lines);
                }

                string[] header = raw.Split(' ');
                step = int.Parse(header[1], CultureInfo.InvariantCulture);
                target = Vector(header[2].Substring("target=".Length));
                lines = new List<string[]>();
            }
            else if (raw.Contains('|'))
            {
                lines.Add(raw.Split('|'));
            }
        }

        if (step >= 0)
        {
            yield return (step, target, lines);
        }
    }

    private static Vector3 Vector(string text)
    {
        float[] values = text.Split(',').Select(value => float.Parse(value, CultureInfo.InvariantCulture)).ToArray();
        return new Vector3(values[0], values[1], values[2]);
    }

    private static Quaternion Rotation(string text)
    {
        float[] values = text.Split(',').Select(value => float.Parse(value, CultureInfo.InvariantCulture)).ToArray();
        return new Quaternion(values[0], values[1], values[2], values[3]);
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); directory != null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "Assets")) && Directory.Exists(Path.Combine(directory.FullName, "web")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("repository root");
    }
}
