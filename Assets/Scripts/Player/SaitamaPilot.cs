using System;
using System.Collections.Generic;
using EvaVr.Visuals;
using UnityEngine;

namespace EvaVr.Player
{
    internal static class SaitamaPilot
    {
        private const string AssetFolder = "Models/Pilot/";

        [Serializable]
        private sealed class Palette { public Entry[] materials; }

        [Serializable]
        private sealed class Entry
        {
            public string name;
            public Color color;
            public string texture;
        }

        public static Transform Create(Transform parent, Vector3 position, List<Material> ownedMaterials)
        {
            var model = Resources.Load<GameObject>(AssetFolder + "Saitama");
            if (model == null) return null;

            var pilot = UnityEngine.Object.Instantiate(model, parent, false).transform;
            pilot.name = "Saitama — pilot";
            pilot.localPosition = position;
            Transform forward = pilot.Find("PilotForward");
            if (forward != null)
            {
                Vector3 direction = pilot.InverseTransformPoint(forward.position);
                direction.y = 0f;
                if (direction.sqrMagnitude > .001f)
                    pilot.localRotation = Quaternion.FromToRotation(direction, Vector3.forward);
            }

            var paletteAsset = Resources.Load<TextAsset>(AssetFolder + "Palette");
            if (paletteAsset == null) return pilot;

            var palette = JsonUtility.FromJson<Palette>(paletteAsset.text);
            var materials = new Dictionary<string, Material>();
            foreach (Entry entry in palette.materials)
            {
                var material = new Material(RuntimeShader.SelectLit()) { name = entry.name };
                ownedMaterials.Add(material);
                bool textured = !string.IsNullOrEmpty(entry.texture);
                Texture2D texture = textured ? Resources.Load<Texture2D>(AssetFolder + entry.texture) : null;
                Color color = texture != null ? Color.white : entry.color.gamma;
                color.a = 1f;
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .2f);
                if (texture != null)
                {
                    if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                    if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
                }
                materials.Add(entry.name, material);
            }
            foreach (var renderer in pilot.GetComponentsInChildren<Renderer>())
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] != null && materials.TryGetValue(slots[i].name, out Material replacement))
                        slots[i] = replacement;
                renderer.sharedMaterials = slots;
            }
            return pilot;
        }
    }
}
