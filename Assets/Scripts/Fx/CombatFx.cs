using UnityEngine;

namespace EvaVr.Fx
{
    /// <summary>
    /// Procedural hit feedback (flash + tone) so combat has some juice without needing
    /// art or audio assets — everything here is generated at runtime from code.
    /// </summary>
    public static class CombatFx
    {
        public static void SpawnHitFlash(Vector3 position, Color color, float size = 0.05f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "HitFlash";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.position = position;
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<Renderer>().material.color = color;
            go.AddComponent<HitFlash>();
        }

        public static void PlayTone(AudioSource source, float frequency, float duration, float volume = 0.4f)
        {
            if (source == null) return;
            source.PlayOneShot(BuildTone(frequency, duration, volume));
        }

        private static AudioClip BuildTone(float frequency, float duration, float volume)
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            var clip = AudioClip.Create("ProceduralTone", sampleCount, 1, sampleRate, false);

            var data = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleRate;
                float envelope = 1f - (float)i / sampleCount; // linear decay avoids a clicky cutoff
                data[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * volume * envelope;
            }

            clip.SetData(data, 0);
            return clip;
        }
    }
}
