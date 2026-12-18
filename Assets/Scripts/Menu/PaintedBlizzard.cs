using UnityEngine;
using UnityEngine.UI;

namespace EvaVr.Menu
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class PaintedBlizzard : MaskableGraphic
    {
        private struct Stroke
        {
            public Vector2 Position;
            public float Width;
            public float Speed;
            public float Angle;
            public float Opacity;
        }

        private const int GustCount = 10;
        private readonly Stroke[] strokes = new Stroke[GustCount + 128];
        private Texture2D brush;
        private float timeInStorm;

        public override Texture mainTexture => brush != null ? brush : base.mainTexture;

        public void Initialize(Texture2D texture)
        {
            brush = texture;
            raycastTarget = false;
            var random = new System.Random(101);
            for (int i = 0; i < strokes.Length; i++)
            {
                bool gust = i < GustCount;
                float variation = (float)random.NextDouble();
                strokes[i] = new Stroke
                {
                    Position = new Vector2((float)random.NextDouble(),
                        gust ? (i + .45f) / GustCount : (float)random.NextDouble()),
                    Width = gust ? .25f + variation * .26f : .004f + variation * .016f,
                    Speed = gust ? .024f + variation * .039f : .057f + variation * .135f,
                    Angle = gust ? -.13f - variation * .18f : -.15f - variation * .20f,
                    Opacity = gust ? .40f + variation * .30f : .60f + variation * .40f
                };
            }
            SetMaterialDirty();
            SetVerticesDirty();
        }

        private float Wind => .62f + .38f * Mathf.Sin(timeInStorm * 1.25f) * Mathf.Sin(timeInStorm * .42f + .4f);

        private void Update()
        {
            float delta = Mathf.Min(.045f, Time.unscaledDeltaTime);
            timeInStorm += delta;
            float wind = Wind;
            for (int i = 0; i < strokes.Length; i++)
            {
                ref var stroke = ref strokes[i];
                bool gust = i < GustCount;
                float speed = stroke.Speed * (gust ? 1f + wind : .52f + .72f * wind);
                float y = stroke.Position.y;
                if (!gust)
                    y -= delta * (speed * .48f + .014f * Mathf.Sin(timeInStorm * 1.3f + i));

                float margin = stroke.Width * .6f;
                stroke.Position = new Vector2(
                    Mathf.Repeat(stroke.Position.x + margin + speed * delta, 1f + margin * 2f) - margin,
                    Mathf.Repeat(y + .03f, 1.06f) - .03f);
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (brush == null) return;
            Rect bounds = rectTransform.rect;
            float wind = Wind;
            for (int i = 0; i < strokes.Length; i++)
            {
                var stroke = strokes[i];
                bool gust = i < GustCount;
                float sway = gust ? .017f * Mathf.Sin(.64f * timeInStorm + i * 1.08f) : 0f;
                var center = bounds.min + Vector2.Scale(bounds.size, stroke.Position + new Vector2(0f, sway));
                var direction = new Vector2(Mathf.Cos(stroke.Angle), Mathf.Sin(stroke.Angle));
                var along = direction * (bounds.width * stroke.Width * .5f);
                var up = new Vector2(-along.y, along.x) * (gust ? .156f : .26f);
                var tint = new Color(1f, .97f, .96f, stroke.Opacity * (gust ? .61f + .39f * wind : 1f));

                int vertex = mesh.currentVertCount;
                mesh.AddVert(center - along - up, tint, new Vector2(0f, .20f));
                mesh.AddVert(center - along + up, tint, new Vector2(0f, .77f));
                mesh.AddVert(center + along + up, tint, new Vector2(1f, .77f));
                mesh.AddVert(center + along - up, tint, new Vector2(1f, .20f));
                mesh.AddTriangle(vertex, vertex + 1, vertex + 2);
                mesh.AddTriangle(vertex, vertex + 2, vertex + 3);
            }
        }
    }
}
