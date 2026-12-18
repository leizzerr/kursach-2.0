using UnityEngine;

namespace EvaVr.Combat
{
    public partial class ArenaPresentation
    {
        internal const float AlleyEndZ = -47.35f;
        private const float AlleyHalfRoad = 2.68f;

        private void BuildAlleyEnd()
        {
            var end = new GameObject("Граница торгового переулка").transform;
            end.SetParent(_city, false);
            var curb = Material("Бетон торцевого бордюра", new Color(.32f, .35f, .43f), city: true);
            var edge = Part(end, "Торцевой бордюр", PrimitiveType.Cube,
                new Vector3(0f, .067f, AlleyEndZ),
                new Vector3(2f * AlleyHalfRoad, .15f, .28f), curb);
            CapWithSnow(edge, .115f);
            var market = new GameObject("Крытый рынок в тупике").transform;
            market.SetParent(_city, false);
            const float hallZ = -53.15f;
            market.localPosition = new Vector3(0f, 0f, hallZ);
            var paving = Material("Камень торгового двора", new Color(.32f, .34f, .41f), city: true, groundSnow: .68f);
            var wall = Material("Штукатурка рынка", new Color(.55f, .46f, .37f), city: true, roofSnow: .70f);
            var timber = Material("Тёмное дерево рынка", new Color(.112f, .075f, .071f), city: true);
            var teal = Material("Сине-зелёная черепица рынка", new Color(.087f, .20f, .23f), city: true);
            var crimson = Material("Бордовая ткань рынка", new Color(.47f, .10f, .104f), city: true);
            var brass = Material("Тёплые фонари рынка", new Color(.91f, .59f, .28f), glow: true, city: true);
            var glass = Material("Холодные окна галереи рынка", new Color(.056f, .11f, .16f), city: true);

            Part(market, "Пешеходный двор", PrimitiveType.Cube,
                new Vector3(0f, .024f, 2.92f), new Vector3(8.7f, .11f, 5.84f), paving);
            for (int row = 1; row <= 5; row++)
                Part(market, "Шов мощения", PrimitiveType.Cube,
                    new Vector3(0f, .081f, row * 1.02f), new Vector3(8.64f, .005f, .026f), curb);
            for (int post = -2; post <= 2; post++)
            {
                var feet = new Vector3(post * 1.10f, .095f, AlleyEndZ - .33f);
                Part(end, "Тумба у входа на рынок", PrimitiveType.Cube, feet + Vector3.up * .32f,
                    new Vector3(.21f, .64f, .22f), timber);
                Part(end, "Светлая полоса тумбы", PrimitiveType.Cube, feet + Vector3.up * .51f,
                    new Vector3(.225f, .085f, .23f), brass);
            }
            CombineCityParts(end, false);

            Part(market, "Торцевой корпус рынка", PrimitiveType.Cube,
                new Vector3(0f, 4.12f, -1.32f), new Vector3(15.8f, 8.24f, 2.64f), wall);
            var roof = Part(market, "Снежная кровля торгового корпуса", PrimitiveType.Cube,
                new Vector3(0f, 8.23f, -1.25f), new Vector3(16.2f, .28f, 3.10f), teal);
            CapWithSnow(roof, .32f);
            Part(market, "Ряд деревянных переплётов", PrimitiveType.Cube,
                new Vector3(0f, 5.97f, .042f), new Vector3(15.6f, 2.24f, .12f), timber);
            for (int bay = -4; bay <= 4; bay++)
            {
                float x = bay * 1.67f;
                Part(market, "Окно верхней галереи", PrimitiveType.Cube,
                    new Vector3(x, 6.05f, .113f), new Vector3(1.40f, 1.58f, .041f), bay == -2 || bay == 3 ? brass : glass);
                Part(market, "Импост верхнего окна", PrimitiveType.Cube,
                    new Vector3(x, 6.05f, .15f), new Vector3(.060f, 1.58f, .09f), timber);
            }
            Part(market, "Рама запертых ворот", PrimitiveType.Cube,
                new Vector3(0f, 1.52f, .14f), new Vector3(4.70f, 2.92f, .22f), timber);
            for (int slat = 0; slat < 13; slat++)
                Part(market, "Ламель закрытых ворот", PrimitiveType.Cube,
                    new Vector3(0f, .35f + .178f * slat, .26f), new Vector3(4.28f, .155f, .05f), teal);
            Part(market, "Корпус вывески над воротами", PrimitiveType.Cube,
                new Vector3(0f, 3.92f, .14f), new Vector3(4.80f, .8f, .23f), timber);
            AddAlleyPrint(market, "Торговый павильон Аоба", "AobaShop", new Vector3(0f, 3.92f, .265f),
                Vector3.forward, new Vector2(4.56f, .68f), new Color(.54f, .34f, .18f));
            var marquee = Part(market, "Карниз над воротами", PrimitiveType.Cube,
                new Vector3(0f, 3.18f, .65f), new Vector3(6f, .14f, 1.40f), teal);
            marquee.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
            CapWithSnow(marquee, .18f);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(market, "Стойка ворот", PrimitiveType.Cube,
                    new Vector3(side * 2.56f, 1.63f, .32f), new Vector3(.28f, 3.14f, .35f), timber);
                Part(market, "Фонарь у ворот", PrimitiveType.Cube,
                    new Vector3(side * 2.68f, 2.72f, .64f), new Vector3(.25f, .38f, .26f), brass);

                var shop = new GameObject(side < 0 ? "Книжная лавка" : "Рыночное кафе").transform;
                shop.SetParent(market, false);
                shop.SetLocalPositionAndRotation(new Vector3(side * 4.08f, 0f, 2.37f),
                    Quaternion.LookRotation(Vector3.left * side));
                Part(shop, "Корпус лавки", PrimitiveType.Cube,
                    new Vector3(0f, 2.17f, -1.02f), new Vector3(4.54f, 4.28f, 2.04f), wall);
                var shopRoof = Part(shop, "Кровля лавки", PrimitiveType.Cube,
                    new Vector3(0f, 4.29f, -1.01f), new Vector3(4.74f, .17f, 2.25f), teal);
                CapWithSnow(shopRoof, .24f);
                Part(shop, "Витрина", PrimitiveType.Cube,
                    new Vector3(-.49f, 1.48f, .039f), new Vector3(2.46f, 1.63f, .13f), timber);
                for (int pane = 0; pane < 3; pane++)
                    Part(shop, "Стекло витрины", PrimitiveType.Cube,
                        new Vector3(-1.27f + pane * .79f, 1.50f, .113f), new Vector3(.70f, 1.39f, .04f),
                        pane == 0 ? glass : brass);
                Part(shop, "Дверь торговой лавки", PrimitiveType.Cube,
                    new Vector3(1.28f, 1.19f, .095f), new Vector3(.82f, 2.16f, .15f), timber);
                var awning = Part(shop, "Навес витрины", PrimitiveType.Cube,
                    new Vector3(0f, 2.67f, .39f), new Vector3(3.96f, .11f, .82f), side < 0 ? crimson : teal);
                awning.transform.localRotation = Quaternion.Euler(13f, 0f, 0f);
                CapWithSnow(awning, .145f);
                Part(shop, "Основа вывески лавки", PrimitiveType.Cube,
                    new Vector3(0f, 3.37f, .10f), new Vector3(3.42f, .55f, .19f), timber);
                AddAlleyPrint(shop, "Вывеска лавки", side < 0 ? "SakuraBooks" : "YokazeCafe",
                    new Vector3(0f, 3.37f, .203f), Vector3.forward,
                    new Vector2(3.26f, .46f), new Color(.49f, .31f, .16f));
            }
            CombineCityParts(market, false);
        }

        private void AddWinterGarlandCable(Transform root, Vector3 start, Vector3 end, Material material)
        {
            var cable = Part(root, "Кабель над улицей", PrimitiveType.Cube, (start + end) * .5f,
                new Vector3(.038f, .038f, Vector3.Distance(start, end)), material);
            cable.transform.localRotation = Quaternion.LookRotation(end - start);
        }
    }
}
