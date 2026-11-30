using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;

// The web export reads web/data/lh-catalog.json instead of Unity assets, so the committed file must match them.
public class WebCatalogDataTests
{
    private static Type Exporter => Type.GetType("LhWebCatalogExporter, Assembly-CSharp-Editor", true);

    [Test]
    public void CommittedWebCatalog_MatchesTheEditorAssets()
    {
        string path = (string)Exporter.GetProperty("OutputPath", BindingFlags.Public | BindingFlags.Static).GetValue(null);
        string expected = (string)Exporter.GetMethod("BuildJson", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);

        Assert.That(File.Exists(path), Is.True, $"{path} is missing: run LH/Web/Export Catalog Data and commit it.");
        string committed = File.ReadAllText(path).Replace("\r\n", "\n");
        Assert.That(committed, Is.EqualTo(expected), "web/data/lh-catalog.json is out of date: run LH/Web/Export Catalog Data and commit it.");
    }

    [Test]
    public void WebCatalog_HoldsEveryCatalogAndTheSceneDefaults()
    {
        var data = (LhWebCatalogData)Exporter.GetMethod("Build", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);

        Assert.That(data.openingTypes, Is.Not.Empty);
        Assert.That(data.furniture, Is.Not.Empty);
        Assert.That(data.roomTypes, Is.Not.Empty);
        Assert.That(data.furniture.TrueForAll(item => item.rendererBoxes.TrueForAll(box => box.corners.Count == 8)), Is.True);
        Assert.That(data.defaultFloorTextureCode, Is.Not.Empty);
        Assert.That(data.defaultWallTopY, Is.GreaterThan(0f));
    }
}
