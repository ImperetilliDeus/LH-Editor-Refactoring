using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using static TestReflection;
using Object = UnityEngine.Object;

// White doors let the character pass, so they are drawn see-through like the other pass-through doors.
public class WhiteDoorTransparencyTests
{
    private GameObject instance;

    [TearDown]
    public void TearDown()
    {
        if (instance != null)
        {
            Object.DestroyImmediate(instance);
            instance = null;
        }
    }

    [TestCase("S002")]
    [TestCase("F002")]
    public void WhiteDoor_IsPassThroughAndEveryPartIsSeeThroughWithoutShadows(string typeKey)
    {
        object item = FindItem(typeKey);
        Assert.That(GetProperty<object>(item, "CollisionPolicy").ToString(), Is.EqualTo("PassThrough"));

        string profileKey = GetProperty<string>(item, "ParametricProfileKey");
        Vector3 reference = GetProperty<Vector3>(item, "AuthoredSize");
        bool usesBlenderLocalAxes = GetProperty<bool>(item, "UsesBlenderLocalAxes");

        Type modelType = GetAssemblyType("ParametricOpeningModel");
        instance = Object.Instantiate(GetProperty<GameObject>(item, "ModelPrefab"));
        Component model = instance.GetComponentInChildren(modelType, true);
        if (model == null)
        {
            model = instance.AddComponent(modelType);
        }

        MethodInfo apply = modelType.GetMethod(
            "ApplyOpeningSize",
            new[] { typeof(Vector3), typeof(Vector3), typeof(bool), typeof(string) });
        apply.Invoke(model, new object[] { reference, reference, usesBlenderLocalAxes, profileKey });

        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
        Assert.That(renderers, Is.Not.Empty);
        foreach (Renderer renderer in renderers)
        {
            Material material = renderer.sharedMaterial;
            Assert.That(material, Is.Not.Null, renderer.name);
            Assert.That(material.renderQueue, Is.GreaterThanOrEqualTo((int)RenderQueue.Transparent), renderer.name);
            Assert.That(material.color.a, Is.LessThan(1f), renderer.name);
            Assert.That(renderer.shadowCastingMode, Is.EqualTo(ShadowCastingMode.Off), renderer.name);
        }
    }

    private static object FindItem(string typeKey)
    {
        Object catalog = Resources.Load("OpeningTypeCatalog", GetAssemblyType("OpeningTypeCatalog"));
        Assert.That(catalog, Is.Not.Null);
        foreach (object item in (IList)GetProperty<object>(catalog, "Items"))
        {
            if (typeKey == GetProperty<string>(item, "TypeKey"))
            {
                return item;
            }
        }

        Assert.Fail($"Catalog item {typeKey} not found.");
        return null;
    }

    private static T GetProperty<T>(object target, string propertyName)
    {
        PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(property, Is.Not.Null, $"Property '{propertyName}' was not found on {target.GetType().Name}.");
        return (T)property.GetValue(target);
    }
}
