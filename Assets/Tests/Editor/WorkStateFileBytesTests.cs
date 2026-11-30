using System;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

// Saved work states and exports are UTF-8 with a byte order mark, and loading accepts files with or without
// one. Existing files and the viewer depend on these bytes, so they stay fixed when file access changes.
public class WorkStateFileBytesTests
{
    private static readonly byte[] Utf8Bom = { 0xEF, 0xBB, 0xBF };

    private GameObject wallRoot;
    private GameObject controllerObject;
    private string directory;

    [SetUp]
    public void SetUp()
    {
        wallRoot = new GameObject("Walls");
        controllerObject = new GameObject("FileBytesController");
        directory = Path.Combine(Path.GetTempPath(), "lh-file-bytes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(controllerObject);
        UnityEngine.Object.DestroyImmediate(wallRoot);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public void SaveToPath_WritesBomThenTheWorkStateJson()
    {
        Component controller = CreatePersistenceController();
        string path = Path.Combine(directory, "state.lhscene");

        Invoke(controller, "SaveToPath", path);

        byte[] bytes = File.ReadAllBytes(path);
        string expectedJson = BuildEmptyStateJson();
        Assert.That(bytes, Is.EqualTo(Concat(Utf8Bom, new UTF8Encoding(false).GetBytes(expectedJson))));
    }

    [Test]
    public void SaveToPath_CreatesMissingFolders()
    {
        Component controller = CreatePersistenceController();
        string path = Path.Combine(directory, "nested", "deeper", "state.lhscene");

        Invoke(controller, "SaveToPath", path);

        Assert.That(File.Exists(path), Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LoadFromPath_ReadsFilesWithOrWithoutBom(bool withBom)
    {
        string path = Path.Combine(directory, "state.lhscene");
        byte[] body = new UTF8Encoding(false).GetBytes(BuildEmptyStateJson());
        File.WriteAllBytes(path, withBom ? Concat(Utf8Bom, body) : body);
        Component controller = CreatePersistenceController();

        object result = Invoke(controller, "LoadFromPath", path);

        Assert.That(result.GetType().GetProperty("Success").GetValue(result), Is.True, (string)result.GetType().GetProperty("Message").GetValue(result));
    }

    [Test]
    public void LoadFromPath_ReportsUnreadableContent()
    {
        string path = Path.Combine(directory, "broken.lhscene");
        File.WriteAllText(path, "{ not json", Encoding.UTF8);
        Component controller = CreatePersistenceController();

        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        object result = Invoke(controller, "LoadFromPath", path);
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;

        Assert.That(result.GetType().GetProperty("Success").GetValue(result), Is.False);
        Assert.That(result.GetType().GetProperty("Message").GetValue(result), Is.EqualTo($"Failed to read work-state file: {path}"));
    }

    [Test]
    public void ExportToPath_WritesBomThenTheExportJson()
    {
        Component exporter = controllerObject.AddComponent(GetAssemblyType("LH.Export.LhSceneExporter"));
        SetPrivateField(exporter, "wallRoot", wallRoot.transform);
        // The legacy default rejects an empty scene in validation and writes nothing.
        SetPrivateField(exporter, "exportMode", Enum.Parse(GetAssemblyType("LH.Export.LhSceneExportBuilder+ExportMode"), "Extended"));
        string path = Path.Combine(directory, "export", "scene.json");

        Invoke(exporter, "ExportToPath", path);

        byte[] bytes = File.ReadAllBytes(path);
        Assert.That(bytes.Length, Is.GreaterThan(Utf8Bom.Length));
        Assert.That(new[] { bytes[0], bytes[1], bytes[2] }, Is.EqualTo(Utf8Bom));
        string text = new UTF8Encoding(false).GetString(bytes, Utf8Bom.Length, bytes.Length - Utf8Bom.Length);
        Assert.That(text[0], Is.EqualTo('{'), "exactly one byte order mark");
    }

    private Component CreatePersistenceController()
    {
        Component controller = controllerObject.AddComponent(GetAssemblyType("LhWorkStatePersistenceController"));
        controller.GetType()
            .GetMethod("SetReferencesForTests", BindingFlags.Public | BindingFlags.Instance)
            .Invoke(controller, new object[] { wallRoot.transform, null, null, null });
        return controller;
    }

    private string BuildEmptyStateJson()
    {
        object state = GetAssemblyType("LhWorkStateBuilder")
            .GetMethod("Build", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { wallRoot.transform, null, null });
        return (string)GetAssemblyType("LhWorkStateJson")
            .GetMethod("ToJson", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new[] { state, true });
    }

    private static object Invoke(Component target, string methodName, string path)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null);
        Assert.That(method, Is.Not.Null, methodName);
        return method.Invoke(target, new object[] { path });
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, fieldName);
        field.SetValue(target, value);
    }

    private static byte[] Concat(byte[] first, byte[] second)
    {
        byte[] result = new byte[first.Length + second.Length];
        Buffer.BlockCopy(first, 0, result, 0, first.Length);
        Buffer.BlockCopy(second, 0, result, first.Length, second.Length);
        return result;
    }
}
