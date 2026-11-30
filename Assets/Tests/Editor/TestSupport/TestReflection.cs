using System;
using NUnit.Framework;

// Runtime scripts compile into Assembly-CSharp, which test asmdefs cannot reference directly. Types that moved
// to the engine-independent core live in LH.Core, so both assemblies are searched.
public static class TestReflection
{
    private static readonly string[] RuntimeAssemblies = { "Assembly-CSharp", "LH.Core" };

    public static Type GetAssemblyType(string typeName)
    {
        for (int i = 0; i < RuntimeAssemblies.Length; i++)
        {
            Type type = Type.GetType($"{typeName}, {RuntimeAssemblies[i]}");
            if (type != null)
            {
                return type;
            }
        }

        Assert.Fail($"Failed to resolve type '{typeName}' from {string.Join(" or ", RuntimeAssemblies)}.");
        return null;
    }
}
