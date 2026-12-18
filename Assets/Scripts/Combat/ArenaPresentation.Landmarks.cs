using UnityEngine;

namespace EvaVr.Combat
{
    public partial class ArenaPresentation
    {
        private void BuildArenaLandmarks()
        {
            var landmarks = new GameObject("Ориентиры торговой площади").transform;
            landmarks.SetParent(_city, false);
            var structures = new GameObject("Крепления и разметка").transform;
            structures.SetParent(landmarks, false);
            var trim = Material("Графитовые крепления указателей", new Color(.05f, .061f, .088f), city: true);
            var paper = Material("Тёплый свет бумажных фонарей", new Color(.86f, .46f, .20f), true, city: true);
            var parkingYellow = Material("Жёлтая разметка паркинга", new Color(.85f, .54f, .09f), city: true);
            var stationCyan = Material("Бирюзовая кромка входа в станцию", new Color(.15f, .57f, .58f), true, city: true);

            // The authored FBX puts the parking at positive X and the station at negative X.
            AddArenaLandmark(landmarks, structures, "Торговый переулок", "MarketWayfinding",
                new Vector3(-5.0f, 4.65f, -30.64f), new Vector2(3.0f, .84f),
                trim, new Color(.67f, .45f, .29f));
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 3; i++)
            {
                float x = side * (3.4f + i * .72f);
                Part(structures, "Кронштейн фонаря у переулка", PrimitiveType.Cube,
                    new Vector3(x, 3.86f, -30.77f), new Vector3(.045f, .055f, .48f), trim);
                Part(structures, "Бумажный фонарь у переулка", PrimitiveType.Cylinder,
                    new Vector3(x, 3.57f, -30.56f), new Vector3(.27f, .22f, .27f), paper);
                Part(structures, "Окантовка бумажного фонаря", PrimitiveType.Cylinder,
                    new Vector3(x, 3.36f, -30.56f), new Vector3(.29f, .025f, .29f), trim);
            }

            AddArenaLandmark(landmarks, structures, "Многоуровневый паркинг", "ParkingWayfinding",
                new Vector3(21f, 4.09f, -29.82f), new Vector2(5.3f, 1.49f),
                trim, new Color(.75f, .51f, .25f));
            for (int side = -1; side <= 1; side += 2)
            for (int stripe = 0; stripe < 3; stripe++)
            {
                Part(structures, "Жёлтая разметка въезда", PrimitiveType.Cube,
                    new Vector3(21f + side * (1.55f + stripe * .17f), .095f, -29.12f),
                    new Vector3(.112f, .012f, 1.45f), parkingYellow);
            }

            AddArenaLandmark(landmarks, structures, "Вход в станцию", "StationWayfinding",
                new Vector3(-21f, 3.60f, -30.97f), new Vector2(3.05f, .855f),
                trim, new Color(.39f, .68f, .76f));
            for (int side = -1; side <= 1; side += 2)
            {
                Part(structures, "Крепление указателя станции", PrimitiveType.Cube,
                    new Vector3(-21f + side * 1.03f, 3.17f, -31.09f), new Vector3(.12f, .42f, .19f), trim);
                Part(structures, "Световая кромка козырька", PrimitiveType.Cube,
                    new Vector3(-21f + side * 1.39f, 2.92f, -31.09f), new Vector3(2.42f, .073f, .11f), stationCyan);
            }
            CombineCityParts(structures, false);
        }

        private void AddArenaLandmark(Transform signs, Transform structures, string name, string texture,
            Vector3 position, Vector2 size, Material mount, Color glow)
        {
            Part(structures, "Корпус — " + name, PrimitiveType.Cube, position - Vector3.forward * .075f,
                new Vector3(size.x + .14f, size.y + .14f, .14f), mount);
            AddAlleyPrint(signs, name, texture, position, Vector3.forward, size, glow);
        }
    }
}
