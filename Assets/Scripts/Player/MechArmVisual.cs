using System.Collections.Generic;
using UnityEngine;
using EvaVr.Visuals;

namespace EvaVr.Player
{
    /// <summary>Imported exterior arm. Cockpit overlay remains in front of the weapon.</summary>
    public sealed class MechArmVisual : MonoBehaviour
    {
        private readonly List<Material> _materials = new List<Material>();

        public void Initialize(Transform pivot, Renderer placeholder)
        {
            var prefab = Resources.Load<GameObject>("Models/MechArm/IronSeraphArm");
            if (prefab == null) return;
            var model = Instantiate(prefab, pivot, false);
            model.name = "Mech_RightArm_Visual";
            model.transform.localPosition = new Vector3(0.35f, 0.12f, 1.15f);
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            var spearPrefab = Resources.Load<GameObject>("Models/Spear/IronSeraphSpear");
            if (spearPrefab != null)
            {
                foreach (var child in model.GetComponentsInChildren<Transform>())
                    if (child.name.StartsWith("Knife_") || child.name.StartsWith("Grip_")
                        || child.name.StartsWith("Blade_") || child.name.StartsWith("Progressive_"))
                        child.gameObject.SetActive(false);
                var spear = Instantiate(spearPrefab, model.transform, false);
                spear.name = "Spear_Visual";
                spear.transform.localPosition = new Vector3(0f, 0f, 0.065f);
                spear.transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
                spear.transform.localScale = Vector3.one * 1.6f;
            }
            var palette = new Dictionary<string, Material>();
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                renderer.gameObject.layer = 2; // Exterior geometry, excluded from cockpit overlay.
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string key = slots[i] != null ? slots[i].name.Replace(" (Instance)", "") : "Graphite";
                    if (!palette.TryGetValue(key, out var material))
                    {
                        Color color = new Color(0.035f, 0.045f, 0.058f);
                        if (key.Contains("SpearEdge")) color = new Color(0.68f, 0.075f, 0.09f);
                        else if (key.Contains("SpearRed")) color = new Color(0.38f, 0.018f, 0.032f);
                        else if (key.Contains("KnifeEdge")) color = new Color(0.95f, 0.95f, 0.79f);
                        else if (key.Contains("KnifeRed")) color = new Color(0.48f, 0.055f, 0.035f);
                        else if (key.Contains("KnifeGrip")) color = new Color(0.28f, 0.30f, 0.29f);
                        else if (key.Contains("ArmorViolet")) color = new Color(0.28f, 0.10f, 0.48f);
                        else if (key.Contains("Lime")) color = new Color(0.34f, 0.9f, 0.035f);
                        else if (key.Contains("Blade")) color = new Color(0.65f, 0.73f, 0.80f);
                        else if (key.Contains("Steel")) color = new Color(0.31f, 0.36f, 0.40f);
                        material = new Material(RuntimeShader.SelectLit()) { name = "Arm_" + key, color = color };
                        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", key.Contains("Blade") ? 0.8f : 0.4f);
                        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.5f);
                        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.5f);
                        if (key.Contains("Lime"))
                        {
                            material.EnableKeyword("_EMISSION");
                            material.SetColor("_EmissionColor", color * 0.4f);
                        }
                        palette.Add(key, material);
                        _materials.Add(material);
                    }
                    slots[i] = material;
                }
                renderer.sharedMaterials = slots;
            }
            if (placeholder != null) placeholder.enabled = false;
        }

        private void OnDestroy()
        {
            foreach (var material in _materials) if (material != null) Destroy(material);
        }
    }
}
