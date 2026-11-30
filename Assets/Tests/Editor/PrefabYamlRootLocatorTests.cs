using System;
using System.Reflection;
using NUnit.Framework;

public class PrefabYamlRootLocatorTests
{
    private const string ChildFirstPrefab =
        "%YAML 1.1\n" +
        "%TAG !u! tag:unity3d.com,2011:\n" +
        "--- !u!1 &111\n" +
        "GameObject:\n" +
        "  m_Name: Fixed_Frame_Left\n" +
        "--- !u!4 &112\n" +
        "Transform:\n" +
        "  m_GameObject: {fileID: 111}\n" +
        "  m_Children: []\n" +
        "  m_Father: {fileID: 222}\n" +
        "--- !u!1 &221\n" +
        "GameObject:\n" +
        "  m_Name: A004\n" +
        "--- !u!4 &222\n" +
        "Transform:\n" +
        "  m_GameObject: {fileID: 221}\n" +
        "  m_Children:\n" +
        "  - {fileID: 112}\n" +
        "  m_Father: {fileID: 0}\n";

    [Test]
    public void TryFindRootGameObjectFileId_SkipsChildThatComesFirst()
    {
        Assert.That(TryFind(ChildFirstPrefab, out long fileId), Is.True);
        Assert.That(fileId, Is.EqualTo(221L));
    }

    [Test]
    public void TryFindRootGameObjectFileId_HandlesCrlfAndRectTransform()
    {
        string text = ChildFirstPrefab
            .Replace("--- !u!4 &222\nTransform:", "--- !u!224 &222\nRectTransform:")
            .Replace("\n", "\r\n");

        Assert.That(TryFind(text, out long fileId), Is.True);
        Assert.That(fileId, Is.EqualTo(221L));
    }

    [Test]
    public void TryFindRootGameObjectFileId_ReturnsFalseWithoutRootTransform()
    {
        string text = ChildFirstPrefab.Replace("m_Father: {fileID: 0}", "m_Father: {fileID: 999}");

        Assert.That(TryFind(text, out long fileId), Is.False);
        Assert.That(fileId, Is.EqualTo(0L));
    }

    private static bool TryFind(string text, out long fileId)
    {
        Type locatorType = Type.GetType("PrefabYamlRootLocator, Assembly-CSharp-Editor");
        Assert.That(locatorType, Is.Not.Null, "Failed to resolve PrefabYamlRootLocator from Assembly-CSharp-Editor.");
        MethodInfo method = locatorType.GetMethod("TryFindRootGameObjectFileId", BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);

        object[] arguments = { text, 0L };
        bool found = (bool)method.Invoke(null, arguments);
        fileId = (long)arguments[1];
        return found;
    }
}
