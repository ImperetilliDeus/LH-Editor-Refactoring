using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using static TestReflection;

public class OpeningTypeCatalogTests
{
    private const string CatalogPath = "Assets/Resources/OpeningTypeCatalog.asset";

    [Test]
    public void Catalog_HasNoDuplicateTypeKeys()
    {
        object catalog = LoadCatalog();
        HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (object item in GetItems(catalog))
        {
            Assert.That(item, Is.Not.Null);
            string typeKey = GetProperty<string>(item, "TypeKey");
            Assert.That(typeKey, Is.Not.Empty);
            Assert.That(keys.Add(typeKey), Is.True, $"Duplicate opening type key: {typeKey}");
        }
    }

    [Test]
    public void Catalog_ParametricProfilesAreSupportedByRuntimeModel()
    {
        object catalog = LoadCatalog();
        HashSet<string> supportedProfiles = GetSupportedParametricProfiles();

        foreach (object item in GetItems(catalog))
        {
            if (!GetProperty<bool>(item, "UseParametricModel"))
            {
                continue;
            }

            string typeKey = GetProperty<string>(item, "TypeKey");
            string profileKey = GetProperty<string>(item, "ParametricProfileKey");
            Assert.That(profileKey, Is.Not.Empty, $"{typeKey} uses a parametric model but has no profile key.");
            Assert.That(
                supportedProfiles.Contains(profileKey),
                Is.True,
                $"{typeKey} uses unsupported parametric profile '{profileKey}'.");
        }
    }

    [Test]
    public void Catalog_SizeConstraintsAreValid()
    {
        object catalog = LoadCatalog();

        foreach (object item in GetItems(catalog))
        {
            string typeKey = GetProperty<string>(item, "TypeKey");
            object referenceSize = GetProperty<object>(item, "ReferenceSize");
            object authoredSize = GetProperty<object>(item, "AuthoredSize");
            object minSize = GetProperty<object>(item, "MinSize");
            object maxSize = GetProperty<object>(item, "MaxSize");

            Assert.That(GetVectorAxis(referenceSize, "x"), Is.GreaterThan(0f), $"{typeKey} reference width must be positive.");
            Assert.That(GetVectorAxis(referenceSize, "y"), Is.GreaterThan(0f), $"{typeKey} reference height must be positive.");
            Assert.That(GetVectorAxis(referenceSize, "z"), Is.GreaterThan(0f), $"{typeKey} reference depth must be positive.");

            if (GetProperty<bool>(item, "UseParametricModel"))
            {
                Assert.That(GetVectorAxis(authoredSize, "x"), Is.GreaterThan(0f), $"{typeKey} authored width must be positive.");
                Assert.That(GetVectorAxis(authoredSize, "y"), Is.GreaterThan(0f), $"{typeKey} authored height must be positive.");
                Assert.That(GetVectorAxis(authoredSize, "z"), Is.GreaterThan(0f), $"{typeKey} authored depth must be positive.");
            }

            AssertMinMax(typeKey, "width", GetVectorAxis(minSize, "x"), GetVectorAxis(maxSize, "x"));
            AssertMinMax(typeKey, "height", GetVectorAxis(minSize, "y"), GetVectorAxis(maxSize, "y"));
            AssertMinMax(typeKey, "depth", GetVectorAxis(minSize, "z"), GetVectorAxis(maxSize, "z"));
        }
    }

    [Test]
    public void Catalog_S003_IsWindowLikePassThroughWindow()
    {
        object s003 = FindItem("S003");

        Assert.That(GetProperty<object>(s003, "OpeningType").ToString(), Is.EqualTo("Window"));
        Assert.That(GetProperty<object>(s003, "ModelLayoutKind").ToString(), Is.EqualTo("WindowLike"));
        Assert.That(GetProperty<object>(s003, "CollisionPolicy").ToString(), Is.EqualTo("PassThrough"));
        Assert.That(GetProperty<string>(s003, "ParametricProfileKey"), Is.EqualTo(GetProfileKey("WhiteTwoPanelWindow")));
    }

    [Test]
    public void Catalog_A002_IsApartmentVentWindowThatBlocksCharacter()
    {
        object a002 = FindItem("A002");

        Assert.That(GetProperty<object>(a002, "OpeningType").ToString(), Is.EqualTo("Window"));
        Assert.That(GetProperty<object>(a002, "ModelLayoutKind").ToString(), Is.EqualTo("WindowLike"));
        Assert.That(GetProperty<object>(a002, "CollisionPolicy").ToString(), Is.EqualTo("BlockCharacter"));
        Assert.That(GetProperty<string>(a002, "ParametricProfileKey"), Is.EqualTo(GetProfileKey("ApartmentVentWindow")));
    }

    [Test]
    public void Catalog_A003_IsClosedApartmentVentWindowType2ThatBlocksCharacter()
    {
        object a003 = FindItem("A003");

        Assert.That(GetProperty<object>(a003, "OpeningType").ToString(), Is.EqualTo("Window"));
        Assert.That(GetProperty<object>(a003, "ModelLayoutKind").ToString(), Is.EqualTo("WindowLike"));
        Assert.That(GetProperty<object>(a003, "CollisionPolicy").ToString(), Is.EqualTo("BlockCharacter"));
        Assert.That(GetProperty<string>(a003, "ParametricProfileKey"), Is.EqualTo(GetProfileKey("ApartmentVentWindowType2")));
    }

    [Test]
    public void Catalog_A004_IsSplitApartmentVentWindowThatBlocksCharacter()
    {
        object a004 = FindItem("A004");

        Assert.That(GetProperty<object>(a004, "OpeningType").ToString(), Is.EqualTo("Window"));
        Assert.That(GetProperty<object>(a004, "ModelLayoutKind").ToString(), Is.EqualTo("WindowLike"));
        Assert.That(GetProperty<object>(a004, "CollisionPolicy").ToString(), Is.EqualTo("BlockCharacter"));
        Assert.That(GetProperty<string>(a004, "ParametricProfileKey"), Is.EqualTo(GetProfileKey("ApartmentVentWindowSplit")));
        Assert.That(GetProperty<object>(a004, "ModelPrefab"), Is.Not.Null);

        object minSize = GetProperty<object>(a004, "MinSize");
        object maxSize = GetProperty<object>(a004, "MaxSize");
        Assert.That(GetVectorAxis(minSize, "x"), Is.EqualTo(8f));
        Assert.That(GetVectorAxis(maxSize, "x"), Is.EqualTo(14f));
        Assert.That(GetVectorAxis(minSize, "y"), Is.EqualTo(12f));
        Assert.That(GetVectorAxis(maxSize, "y"), Is.EqualTo(24f));
    }

    [Test]
    public void Catalog_S004_IsElevationSplitWindowThatBlocksCharacter()
    {
        object s004 = FindItem("S004");

        Assert.That(GetProperty<object>(s004, "OpeningType").ToString(), Is.EqualTo("Window"));
        Assert.That(GetProperty<object>(s004, "ModelLayoutKind").ToString(), Is.EqualTo("WindowLike"));
        Assert.That(GetProperty<object>(s004, "CollisionPolicy").ToString(), Is.EqualTo("BlockCharacter"));
        Assert.That(GetProperty<string>(s004, "ParametricProfileKey"), Is.EqualTo(GetProfileKey("ElevationSplitWindow")));
        Assert.That(GetProperty<object>(s004, "ModelPrefab"), Is.Not.Null);

        object minSize = GetProperty<object>(s004, "MinSize");
        object maxSize = GetProperty<object>(s004, "MaxSize");
        Assert.That(GetVectorAxis(minSize, "x"), Is.EqualTo(12f));
        Assert.That(GetVectorAxis(maxSize, "x"), Is.EqualTo(40f));
        Assert.That(GetVectorAxis(minSize, "y"), Is.EqualTo(18f));
        Assert.That(GetVectorAxis(maxSize, "y"), Is.EqualTo(24f));
    }

    [Test]
    public void Catalog_S004_StartsAt120By210WithLowSill()
    {
        object s004 = FindItem("S004");

        object referenceSize = GetProperty<object>(s004, "ReferenceSize");
        Assert.That(GetVectorAxis(referenceSize, "x"), Is.EqualTo(12f));
        Assert.That(GetVectorAxis(referenceSize, "y"), Is.EqualTo(21f));
        Assert.That(GetVectorAxis(referenceSize, "z"), Is.EqualTo(1f));

        Assert.That(GetProperty<bool>(s004, "UseDefaultBottomOffset"), Is.True);
        MethodInfo resolveBottomOffset = s004.GetType().GetMethod("ResolveBottomOffset", BindingFlags.Public | BindingFlags.Instance);
        Assert.That(resolveBottomOffset, Is.Not.Null);
        Assert.That((float)resolveBottomOffset.Invoke(s004, new object[] { 8f }), Is.EqualTo(0.5f).Within(0.0001f));
    }

    [Test]
    public void Catalog_F003_IsPantryDoubleSwingDoorThatLetsCharacterPass()
    {
        object f003 = FindItem("F003");

        Assert.That(GetProperty<object>(f003, "OpeningType").ToString(), Is.EqualTo("Door"));
        Assert.That(GetProperty<object>(f003, "ModelLayoutKind").ToString(), Is.EqualTo("DoorLike"));
        Assert.That(GetProperty<object>(f003, "CollisionPolicy").ToString(), Is.EqualTo("PassThrough"));
        Assert.That(GetProperty<string>(f003, "ParametricProfileKey"), Is.EqualTo(GetProfileKey("PantryDoubleSwing")));
        Assert.That(GetProperty<object>(f003, "ModelPrefab"), Is.Not.Null);

        object referenceSize = GetProperty<object>(f003, "ReferenceSize");
        object minSize = GetProperty<object>(f003, "MinSize");
        object maxSize = GetProperty<object>(f003, "MaxSize");
        Assert.That(GetVectorAxis(referenceSize, "x"), Is.EqualTo(12f));
        Assert.That(GetVectorAxis(referenceSize, "y"), Is.EqualTo(23f));
        Assert.That(GetVectorAxis(referenceSize, "z"), Is.EqualTo(0.8f).Within(0.0001f));
        Assert.That(GetVectorAxis(minSize, "x"), Is.EqualTo(8f));
        Assert.That(GetVectorAxis(maxSize, "x"), Is.EqualTo(18f));
        Assert.That(GetVectorAxis(minSize, "y"), Is.EqualTo(20f));
        Assert.That(GetVectorAxis(maxSize, "y"), Is.EqualTo(24f));

        Assert.That(GetProperty<bool>(f003, "UseDefaultBottomOffset"), Is.True);
        MethodInfo resolveBottomOffset = f003.GetType().GetMethod("ResolveBottomOffset", BindingFlags.Public | BindingFlags.Instance);
        Assert.That((float)resolveBottomOffset.Invoke(f003, new object[] { 0.5f }), Is.EqualTo(0f));
    }

    [Test]
    public void Catalog_S005_IsTripleSlidingPartitionThatLetsCharacterPass()
    {
        object s005 = FindItem("S005");

        Assert.That(GetProperty<object>(s005, "OpeningType").ToString(), Is.EqualTo("Door"));
        Assert.That(GetProperty<object>(s005, "ModelLayoutKind").ToString(), Is.EqualTo("DoorLike"));
        Assert.That(GetProperty<object>(s005, "CollisionPolicy").ToString(), Is.EqualTo("PassThrough"));
        Assert.That(GetProperty<string>(s005, "ParametricProfileKey"), Is.EqualTo(GetProfileKey("TripleSlidingPartition")));
        Assert.That(GetProperty<object>(s005, "ModelPrefab"), Is.Not.Null);

        // Same size options as S003 (창호).
        object referenceSize = GetProperty<object>(s005, "ReferenceSize");
        object minSize = GetProperty<object>(s005, "MinSize");
        object maxSize = GetProperty<object>(s005, "MaxSize");
        Assert.That(GetVectorAxis(referenceSize, "x"), Is.EqualTo(18f));
        Assert.That(GetVectorAxis(referenceSize, "y"), Is.EqualTo(21f));
        Assert.That(GetVectorAxis(referenceSize, "z"), Is.EqualTo(1f));
        Assert.That(GetVectorAxis(minSize, "x"), Is.EqualTo(12f));
        Assert.That(GetVectorAxis(maxSize, "x"), Is.EqualTo(24f));
        Assert.That(GetVectorAxis(minSize, "y"), Is.EqualTo(18f));
        Assert.That(GetVectorAxis(maxSize, "y"), Is.EqualTo(24f));
        Assert.That(GetVectorAxis(minSize, "z"), Is.EqualTo(0.5f));
        Assert.That(GetVectorAxis(maxSize, "z"), Is.EqualTo(1.5f));

        Assert.That(GetProperty<bool>(s005, "UseDefaultBottomOffset"), Is.True);
        MethodInfo resolveBottomOffset = s005.GetType().GetMethod("ResolveBottomOffset", BindingFlags.Public | BindingFlags.Instance);
        Assert.That((float)resolveBottomOffset.Invoke(s005, new object[] { 0.5f }), Is.EqualTo(0f));
    }

    [Test]
    public void Catalog_E003_AllowsAnEightHundredMillimetreWideDoor()
    {
        object e003 = FindItem("E003");

        Assert.That(GetVectorAxis(GetProperty<object>(e003, "MinSize"), "x"), Is.EqualTo(8f));
        Assert.That(GetVectorAxis(GetProperty<object>(e003, "MaxSize"), "x"), Is.EqualTo(11f));
    }

    [Test]
    public void Catalog_E004_IsIvoryEntranceDoorThatBlocksCharacter()
    {
        object e004 = FindItem("E004");

        Assert.That(GetProperty<object>(e004, "OpeningType").ToString(), Is.EqualTo("Door"));
        Assert.That(GetProperty<object>(e004, "ModelLayoutKind").ToString(), Is.EqualTo("DoorLike"));
        Assert.That(GetProperty<object>(e004, "CollisionPolicy").ToString(), Is.EqualTo("BlockCharacter"));
        Assert.That(GetProperty<string>(e004, "ParametricProfileKey"), Is.EqualTo(GetProfileKey("IvoryEntranceKeypad")));
        Assert.That(GetProperty<object>(e004, "ModelPrefab"), Is.Not.Null);

        // Same size options as E003; 800mm is the narrowest entrance door.
        object referenceSize = GetProperty<object>(e004, "ReferenceSize");
        object minSize = GetProperty<object>(e004, "MinSize");
        object maxSize = GetProperty<object>(e004, "MaxSize");
        Assert.That(GetVectorAxis(referenceSize, "x"), Is.EqualTo(9.5f));
        Assert.That(GetVectorAxis(referenceSize, "y"), Is.EqualTo(21f));
        Assert.That(GetVectorAxis(referenceSize, "z"), Is.EqualTo(1f));
        Assert.That(GetVectorAxis(minSize, "x"), Is.EqualTo(8f));
        Assert.That(GetVectorAxis(maxSize, "x"), Is.EqualTo(11f));
        Assert.That(GetVectorAxis(minSize, "y"), Is.EqualTo(20f));
        Assert.That(GetVectorAxis(maxSize, "y"), Is.EqualTo(22f));
        Assert.That(GetVectorAxis(minSize, "z"), Is.EqualTo(0.5f));
        Assert.That(GetVectorAxis(maxSize, "z"), Is.EqualTo(1.5f));

        Assert.That(GetProperty<bool>(e004, "UseDefaultBottomOffset"), Is.True);
        MethodInfo resolveBottomOffset = e004.GetType().GetMethod("ResolveBottomOffset", BindingFlags.Public | BindingFlags.Instance);
        Assert.That((float)resolveBottomOffset.Invoke(e004, new object[] { 0.5f }), Is.EqualTo(0f));
    }

    [Test]
    public void CatalogItem_WithoutDefaultBottomOffset_UsesFallback()
    {
        object item = Activator.CreateInstance(GetAssemblyType("OpeningTypeCatalogItem"));
        MethodInfo resolveBottomOffset = item.GetType().GetMethod("ResolveBottomOffset", BindingFlags.Public | BindingFlags.Instance);

        Assert.That((float)resolveBottomOffset.Invoke(item, new object[] { 8f }), Is.EqualTo(8f));
    }

    private static object LoadCatalog()
    {
        Type catalogType = GetAssemblyType("OpeningTypeCatalog");
        object catalog = AssetDatabase.LoadAssetAtPath(CatalogPath, catalogType);
        Assert.That(catalog, Is.Not.Null, $"Opening type catalog not found at {CatalogPath}.");
        Assert.That(GetItems(catalog), Is.Not.Null);
        Assert.That(GetItems(catalog).Count, Is.GreaterThan(0));
        return catalog;
    }

    private static object FindItem(string typeKey)
    {
        object catalog = LoadCatalog();
        foreach (object item in GetItems(catalog))
        {
            if (item != null && string.Equals(GetProperty<string>(item, "TypeKey"), typeKey, StringComparison.Ordinal))
            {
                return item;
            }
        }

        Assert.Fail($"Opening type key not found: {typeKey}");
        return null;
    }

    private static HashSet<string> GetSupportedParametricProfiles()
    {
        Type profileKeysType = GetAssemblyType("ParametricOpeningProfileKeys");
        FieldInfo[] fields = profileKeysType.GetFields(BindingFlags.Public | BindingFlags.Static);
        HashSet<string> supportedProfiles = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < fields.Length; i++)
        {
            if (fields[i].FieldType == typeof(string))
            {
                supportedProfiles.Add((string)fields[i].GetValue(null));
            }
        }

        Assert.That(supportedProfiles.Count, Is.GreaterThan(0), "No supported parametric profiles were found.");
        return supportedProfiles;
    }

    private static string GetProfileKey(string fieldName)
    {
        Type profileKeysType = GetAssemblyType("ParametricOpeningProfileKeys");
        FieldInfo field = profileKeysType.GetField(fieldName, BindingFlags.Public | BindingFlags.Static);
        Assert.That(field, Is.Not.Null, $"Missing profile key field: {fieldName}");
        Assert.That(field.FieldType, Is.EqualTo(typeof(string)), $"Profile key field {fieldName} must be a string.");
        return (string)field.GetValue(null);
    }

    private static IList GetItems(object catalog)
    {
        return GetProperty<IList>(catalog, "Items");
    }

    private static T GetProperty<T>(object target, string propertyName)
    {
        PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(property, Is.Not.Null, $"Missing property {propertyName} on {target.GetType().Name}.");
        return (T)property.GetValue(target);
    }

    private static float GetVectorAxis(object vector, string axisName)
    {
        FieldInfo field = vector.GetType().GetField(axisName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, $"Missing vector axis {axisName}.");
        return (float)field.GetValue(vector);
    }

    private static void AssertMinMax(string typeKey, string axisName, float min, float max)
    {
        Assert.That(min, Is.GreaterThanOrEqualTo(0f), $"{typeKey} minimum {axisName} must not be negative.");
        Assert.That(max, Is.GreaterThanOrEqualTo(0f), $"{typeKey} maximum {axisName} must not be negative.");

        if (min > 0f && max > 0f)
        {
            Assert.That(min, Is.LessThanOrEqualTo(max), $"{typeKey} minimum {axisName} must be <= maximum {axisName}.");
        }
    }
}
