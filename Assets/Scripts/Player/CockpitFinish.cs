using UnityEngine;

namespace EvaVr.Player
{
    internal static class CockpitFinish
    {
        private const string TextureFolder = "Textures/Cockpit/";

        internal static Material Apply(Material material, string finish, float repeats,
            float metallic, float smoothness, float relief = .44f)
        {
            var albedo = Resources.Load<Texture2D>(TextureFolder + finish);
            if (albedo != null)
            {
                var tiling = Vector2.one * repeats;
                SetMap(material, "_BaseMap", albedo, tiling);
                SetMap(material, "_MainTex", albedo, tiling);
                var surface = Resources.Load<Texture2D>(TextureFolder + finish + "Surface");
                if (surface != null && material.HasProperty("_MetallicGlossMap"))
                {
                    // Standard and URP Lit use red for metalness and alpha for smoothness.
                    SetMap(material, "_MetallicGlossMap", surface, tiling);
                    material.EnableKeyword(material.HasProperty("_WorkflowMode")
                        ? "_METALLICSPECGLOSSMAP" : "_METALLICGLOSSMAP");
                    if (material.HasProperty("_GlossMapScale")) material.SetFloat("_GlossMapScale", smoothness);
                }
                var normal = Resources.Load<Texture2D>(TextureFolder + finish + "Normal");
                if (normal != null && material.HasProperty("_BumpMap"))
                {
                    SetMap(material, "_BumpMap", normal, tiling);
                    material.EnableKeyword("_NORMALMAP");
                    if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", relief);
                }
            }
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            return material;
        }

        internal static Material ApplyPlacard(Material material)
        {
            Apply(material, "ServicePlates", 1f, 0f, .34f);
            var atlas = Resources.Load<Texture2D>(TextureFolder + "ServicePlates");
            if (atlas != null && material.HasProperty("_EmissionMap"))
            {
                SetMap(material, "_EmissionMap", atlas, Vector2.one);
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.white * .07f);
            }
            return material;
        }

        private static void SetMap(Material material, string property, Texture texture, Vector2 tiling)
        {
            if (!material.HasProperty(property)) return;
            material.SetTexture(property, texture);
            material.SetTextureScale(property, tiling);
        }
    }
}
