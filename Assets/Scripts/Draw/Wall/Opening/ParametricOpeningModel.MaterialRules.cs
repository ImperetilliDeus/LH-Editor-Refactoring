using System;
using System.Collections.Generic;
using UnityEngine;

// Unity materials for ParametricOpeningPartMaterials, shared across instances.
internal static class ParametricOpeningMaterialRules
{
    private static readonly Dictionary<string, Material> SharedProfileMaterials = new Dictionary<string, Material>();

    public static bool ShouldApply(string activeProfileKey)
    {
        return ParametricOpeningPartMaterials.ShouldApply(activeProfileKey);
    }

    public static bool CastsShadows(string activeProfileKey)
    {
        return ParametricOpeningPartMaterials.CastsShadows(activeProfileKey);
    }

    public static Material ResolveMaterial(string partName, string activeProfileKey)
    {
        ParametricOpeningPartMaterial spec = ParametricOpeningPartMaterials.Resolve(partName, activeProfileKey);
        if (spec == null)
        {
            return null;
        }

        var color = new Color(spec.R, spec.G, spec.B, spec.A);
        return GetResourceProfileMaterial(spec.ResourcePath) ??
               (spec.Transparent
                   ? GetTransparentProfileMaterial(spec.Name, color, spec.Metallic, spec.Smoothness)
                   : GetProfileMaterial(spec.Name, color, spec.Metallic, spec.Smoothness));
    }

    private static Material GetResourceProfileMaterial(string resourcePath)
    {
        if (string.IsNullOrWhiteSpace(resourcePath))
        {
            return null;
        }

        if (SharedProfileMaterials.TryGetValue(resourcePath, out Material cachedMaterial) && cachedMaterial != null)
        {
            if (IsCompatibleProfileShader(cachedMaterial.shader))
            {
                return cachedMaterial;
            }

            SharedProfileMaterials.Remove(resourcePath);
        }

        Material material = Resources.Load<Material>(resourcePath);
        if (material != null && IsCompatibleProfileShader(material.shader))
        {
            SharedProfileMaterials[resourcePath] = material;
            return material;
        }

        return null;
    }

    private static Material GetProfileMaterial(string materialName, Color color, float metallic, float smoothness)
    {
        if (SharedProfileMaterials.TryGetValue(materialName, out Material cachedMaterial) && cachedMaterial != null)
        {
            if (IsCompatibleProfileShader(cachedMaterial.shader))
            {
                return cachedMaterial;
            }

            SharedProfileMaterials.Remove(materialName);
        }

        Shader shader = FindSupportedProfileShader();
        if (shader == null)
        {
            Debug.LogWarning($"Parametric opening material '{materialName}' could not be created because no compatible shader was found.");
            return null;
        }

        Material material = new Material(shader)
        {
            name = materialName,
        };

        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", color);
        }

        if (material.HasProperty("_Metallic"))
        {
            material.SetFloat("_Metallic", metallic);
        }

        if (material.HasProperty("_Smoothness"))
        {
            material.SetFloat("_Smoothness", smoothness);
        }

        SharedProfileMaterials[materialName] = material;
        return material;
    }

    private static Shader FindSupportedProfileShader()
    {
        bool usesScriptableRenderPipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
        string[] shaderNames = usesScriptableRenderPipeline
            ? new[]
            {
                "Universal Render Pipeline/Lit",
                "Universal Render Pipeline/Unlit",
                "Sprites/Default",
                "Standard",
                "Unlit/Color",
            }
            : new[]
            {
                "Standard",
                "Unlit/Color",
                "Sprites/Default",
                "Universal Render Pipeline/Lit",
                "Universal Render Pipeline/Unlit",
            };

        for (int i = 0; i < shaderNames.Length; i++)
        {
            Shader shader = Shader.Find(shaderNames[i]);
            if (IsCompatibleProfileShader(shader))
            {
                return shader;
            }
        }

        return null;
    }

    private static bool IsCompatibleProfileShader(Shader shader)
    {
        if (shader == null || !shader.isSupported)
        {
            return false;
        }

        bool usesScriptableRenderPipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
        bool isUrpShader = shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal);
        return usesScriptableRenderPipeline ? isUrpShader : !isUrpShader;
    }

    private static Material GetTransparentProfileMaterial(string materialName, Color color, float metallic, float smoothness)
    {
        Material material = GetProfileMaterial(materialName, color, metallic, smoothness);
        if (material == null)
        {
            return null;
        }

        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
        }

        if (material.HasProperty("_Mode"))
        {
            material.SetFloat("_Mode", 3f);
        }

        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHATEST_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.SetOverrideTag("RenderType", "Transparent");

        if (material.HasProperty("_AlphaClip"))
        {
            material.SetFloat("_AlphaClip", 0f);
        }

        if (material.HasProperty("_Blend"))
        {
            material.SetFloat("_Blend", 0f);
        }

        if (material.HasProperty("_SrcBlend"))
        {
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        }

        if (material.HasProperty("_DstBlend"))
        {
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        }

        if (material.HasProperty("_ZWrite"))
        {
            material.SetFloat("_ZWrite", 0f);
        }

        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return material;
    }
}

public sealed partial class ParametricOpeningModel
{
    private void ApplyProfileMaterials(string activeProfileKey)
    {
        if (!ParametricOpeningMaterialRules.ShouldApply(activeProfileKey))
        {
            return;
        }

        for (int i = 0; i < parts.Count; i++)
        {
            Transform partTransform = parts[i].Transform;
            if (partTransform == null)
            {
                continue;
            }

            Renderer renderer = partTransform.GetComponent<Renderer>();
            if (renderer == null)
            {
                continue;
            }

            Material material = ParametricOpeningMaterialRules.ResolveMaterial(partTransform.name, activeProfileKey);
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }

            if (!ParametricOpeningMaterialRules.CastsShadows(activeProfileKey))
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
