using UnityEngine;

namespace EvaVr.Combat
{
    public partial class ArenaPresentation
    {
        private void BuildArenaChristmasTree(Transform winter, Material bark, Material pine,
            Material powder, Material gold, Material red)
        {
            var tree = new GameObject("Новогодняя ёлка у площади").transform;
            tree.SetParent(winter, false);
            tree.localPosition = new Vector3(-24.6f, .075f, 32.35f);

            var needles = BuildChristmasBough();
            Part(tree, "Ствол новогодней ёлки", PrimitiveType.Cylinder,
                new Vector3(0f, .75f, 0f), new Vector3(.26f, .75f, .26f), bark);
            Part(tree, "Круглая подставка", PrimitiveType.Cylinder,
                new Vector3(0f, .09f, 0f), new Vector3(1.34f, .09f, 1.34f), bark);
            Part(tree, "Снег на подставке", PrimitiveType.Cylinder,
                new Vector3(0f, .18f, 0f), new Vector3(1.38f, .038f, 1.38f), powder);

            for (int tier = 0; tier < 5; tier++)
            {
                float y = .88f + tier * .85f;
                float radius = 1.66f - tier * .267f;
                float height = tier == 4 ? 1.25f : 1.42f;
                AddWinterMesh(tree, "Хвойные ветви", needles, Vector3.up * y,
                    new Vector3(radius, height, radius), pine);
                AddWinterMesh(tree, "Снег на хвое", needles, new Vector3(.08f, y + .17f, -.06f),
                    new Vector3(radius * .77f, height * .92f, radius * .77f), powder);

                int lights = 17 - tier * 2;
                for (int i = 0; i < lights; i++)
                {
                    float angle = 2f * Mathf.PI * i / lights + tier * .77f;
                    var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    float dip = .12f + .065f * Mathf.Sin(angle * 2.0f + tier);
                    Vector3 bulb = direction * (radius * .94f) + Vector3.up * (y + dip);
                    Part(tree, "Лампочка на ёлке", PrimitiveType.Cube, bulb,
                        Vector3.one * (i % 3 == 0 ? .112f : .082f), gold);
                    if (i % 4 == 1)
                    {
                        Vector3 ornament = direction * (radius * .86f) + Vector3.up * (y + .24f);
                        Part(tree, "Ёлочный шар", PrimitiveType.Sphere, ornament,
                            Vector3.one * (i % 8 == 1 ? .23f : .18f), i % 8 == 1 ? red : gold);
                    }
                }
            }

            Mesh star = BuildChristmasStar();
            AddWinterMesh(tree, "Звезда на верхушке", star, new Vector3(0f, 5.86f, 0f),
                Vector3.one * .52f, gold);
            for (int box = 0; box < 3; box++)
            {
                var point = new Vector3((box - 1) * .61f, .26f + box * .032f, -.76f - .14f * (box % 2));
                var size = new Vector3(.41f + .13f * (box % 2), .34f + box * .07f, .48f);
                Part(tree, "Подарок под ёлкой", PrimitiveType.Cube, point, size, box == 1 ? pine : red);
                Part(tree, "Лента подарка", PrimitiveType.Cube, point,
                    new Vector3(.071f, size.y + .012f, size.z + .015f), gold);
                Part(tree, "Поперечная лента подарка", PrimitiveType.Cube, point + Vector3.up * (size.y * .5f),
                    new Vector3(size.x + .015f, .014f, .072f), gold);
            }
            CombineCityParts(tree, false);
        }

        private Mesh BuildChristmasBough()
        {
            const int count = 14;
            var vertices = new Vector3[count * 2 + 2];
            var indices = new int[count * 12];
            int apex = count * 2;
            vertices[apex] = Vector3.up;
            vertices[apex + 1] = Vector3.up * .01f;
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float edge = i % 2 == 0 ? 1f : .85f;
                vertices[i] = radial * edge + Vector3.up * (i % 2 == 0 ? 0f : .055f);
                vertices[i + count] = radial * (edge * .63f) + Vector3.up * .33f;
                int next = (i + 1) % count;
                int face = i * 12;
                indices[face] = i;
                indices[face + 1] = i + count;
                indices[face + 2] = next;
                indices[face + 3] = i + count;
                indices[face + 4] = next + count;
                indices[face + 5] = next;
                indices[face + 6] = apex;
                indices[face + 7] = next + count;
                indices[face + 8] = i + count;
                indices[face + 9] = apex + 1;
                indices[face + 10] = i;
                indices[face + 11] = next;
            }
            var bough = new Mesh { name = "Профиль хвойного яруса", vertices = vertices, triangles = indices };
            bough.RecalculateNormals();
            bough.RecalculateBounds();
            _cityMeshes.Add(bough);
            return bough;
        }

        private Mesh BuildChristmasStar()
        {
            const int points = 10;
            var vertices = new Vector3[points + 2];
            var indices = new int[points * 6];
            vertices[points] = Vector3.back * .24f;
            vertices[points + 1] = Vector3.forward * .24f;
            for (int i = 0; i < points; i++)
            {
                float angle = (90f - 36f * i) * Mathf.Deg2Rad;
                float radius = i % 2 == 0 ? 1f : .46f;
                vertices[i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                int next = (i + 1) % points;
                int face = i * 6;
                indices[face] = points;
                indices[face + 1] = i;
                indices[face + 2] = next;
                indices[face + 3] = points + 1;
                indices[face + 4] = next;
                indices[face + 5] = i;
            }
            var star = new Mesh { name = "Объёмная пятилучевая звезда", vertices = vertices, triangles = indices };
            star.RecalculateNormals();
            star.RecalculateBounds();
            _cityMeshes.Add(star);
            return star;
        }
    }
}
