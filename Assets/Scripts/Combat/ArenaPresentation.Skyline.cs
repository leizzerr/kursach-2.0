using UnityEngine;

namespace EvaVr.Combat
{
    public partial class ArenaPresentation
    {
        private void BuildSkyline(Transform backdrop, Material asphalt, Material[] facades, Material roof, Material glass)
        {
            var warmWindows = Material("Редкие окна на дальних высотках", new Color(.56f, .32f, .14f), true, city: true);
            var markings = Material("Выцветшая разметка боковых улиц", new Color(.49f, .52f, .49f), city: true);
            for (int side = -1; side <= 1; side += 2)
            {
                var cluster = new GameObject(side < 0 ? "Северо-западная группа высоток" : "Северо-восточная группа высоток").transform;
                cluster.SetParent(backdrop, false);
                AddSkylineTower(cluster, new Vector2(side * 28f, 70.5f),
                    new Vector3(6.7f, side < 0 ? 23f : 20f, 4.8f), facades[0], roof, glass, warmWindows);
                AddSkylineTower(cluster, new Vector2(side * 36.2f, 71.8f),
                    new Vector3(7.7f, side < 0 ? 27f : 29f, 5.3f), facades[1], roof, glass, warmWindows);
                AddSkylineTower(cluster, new Vector2(side * 44.6f, 70.6f),
                    new Vector3(7.1f, side < 0 ? 16f : 22f, 5f), facades[2], roof, glass, warmWindows);
                CombineCityParts(cluster, false);

                var street = new GameObject(side < 0 ? "Западная боковая улица" : "Восточная боковая улица").transform;
                street.SetParent(backdrop, false);
                const float streetStart = 51.5f;
                const float streetEnd = 77.5f;
                const float centerZ = -10f;
                Part(street, "Асфальт боковой улицы", PrimitiveType.Cube,
                    new Vector3(side * (streetStart + streetEnd) * .5f, -.018f, centerZ),
                    new Vector3(streetEnd - streetStart, .09f, 3.68f), asphalt);
                for (int edge = -1; edge <= 1; edge += 2)
                    Part(street, "Кромка тротуара", PrimitiveType.Cube,
                        new Vector3(side * (streetStart + streetEnd) * .5f, .028f, centerZ + edge * 1.94f),
                        new Vector3(streetEnd - streetStart, .10f, .19f), facades[2]);
                for (float distance = 53f; distance < 77f; distance += 3.3f)
                    Part(street, "Осевой штрих", PrimitiveType.Cube,
                        new Vector3(side * distance, .034f, centerZ), new Vector3(1.05f, .013f, .085f), markings);
                CombineCityParts(street, false);
            }
        }

        private void AddSkylineTower(Transform parent, Vector2 center, Vector3 size,
            Material facade, Material roof, Material glass, Material warmWindows)
        {
            Part(parent, "Корпус высотки", PrimitiveType.Cube,
                new Vector3(center.x, size.y * .5f - .14f, center.y), size, facade);
            var roofStep = Part(parent, "Уступ крыши", PrimitiveType.Cube,
                new Vector3(center.x, size.y + .33f, center.y + .55f),
                new Vector3(size.x * .65f, .94f, size.z * .65f), roof);
            CapWithSnow(roofStep, .18f);
            float front = center.y - size.z * .5f - .035f;
            for (float y = 4.2f; y < size.y - .78f; y += 1.62f)
            {
                for (int bay = -1; bay <= 1; bay++)
                {
                    bool lit = (Mathf.RoundToInt(y * 10f) + bay * 3 + Mathf.RoundToInt(center.x)) % 11 == 0;
                    Part(parent, "Оконная лента", PrimitiveType.Cube,
                        new Vector3(center.x + bay * size.x * .29f, y, front),
                        new Vector3(size.x * .23f, .63f, .073f), lit ? warmWindows : glass);
                }
            }
        }
    }
}
