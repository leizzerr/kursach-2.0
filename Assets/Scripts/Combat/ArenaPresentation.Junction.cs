using UnityEngine;

namespace EvaVr.Combat
{
    public partial class ArenaPresentation
    {
        private void BuildMarketJunction()
        {
            var junction = new GameObject("Стык переулка с площадью").transform;
            junction.SetParent(_city, false);
            var paving = Material("Камень тротуара у площади", new Color(.32f, .34f, .39f), city: true, groundSnow: .69f);
            var curb = Material("Светлая кромка бордюра", new Color(.48f, .47f, .45f), city: true);
            var paint = Material("Белая разметка перехода", new Color(.80f, .79f, .69f), city: true);
            var tactile = Material("Жёлтая тактильная плитка у перехода", new Color(.72f, .45f, .075f), city: true);
            var street = new GameObject("Бордюры и пешеходный переход").transform;
            street.SetParent(junction, false);

            for (int side = -1; side <= 1; side += 2)
            {
                Part(street, "Продолжение тротуара переулка", PrimitiveType.Cube,
                    new Vector3(side * 2.54f, .032f, -31.14f),
                    new Vector3(.82f, .21f, 1.24f), paving);
                Part(street, "Угловая площадка тротуара", PrimitiveType.Cube,
                    new Vector3(side * 4.18f, .02f, -30.46f),
                    new Vector3(3.55f, .16f, .53f), paving);
                Part(street, "Пониженный бордюр у перехода", PrimitiveType.Cube,
                    new Vector3(side * 2.28f, .025f, -29.98f),
                    new Vector3(.42f, .08f, .47f), paving);
                Part(street, "Тактильная плитка", PrimitiveType.Cube,
                    new Vector3(side * 2.35f, .070f, -29.98f),
                    new Vector3(.23f, .015f, .39f), tactile);
                Part(street, "Бордюр вдоль переулка", PrimitiveType.Cube,
                    new Vector3(side * 2.16f, .062f, -31.06f),
                    new Vector3(.12f, .172f, 1.08f), curb);
                var turn = Part(street, "Скошенный угол бордюра", PrimitiveType.Cube,
                    new Vector3(side * 2.39f, .049f, -30.39f),
                    new Vector3(.12f, .124f, .54f), curb);
                turn.transform.localRotation = Quaternion.Euler(0f, side * 64f, 0f);
                Part(street, "Бордюр вдоль площади", PrimitiveType.Cube,
                    new Vector3(side * 4.26f, .044f, -30.16f),
                    new Vector3(3.25f, .125f, .12f), curb);
            }

            for (int stripe = -3; stripe <= 3; stripe++)
                Part(street, "Полоса зебры у выезда", PrimitiveType.Cube,
                    new Vector3(stripe * .56f, .027f, -29.82f),
                    new Vector3(.32f, .010f, .88f), paint);
            Part(street, "Стоп-линия переулка", PrimitiveType.Cube,
                new Vector3(0f, .025f, -30.92f), new Vector3(3.40f, .009f, .095f), paint);
            CombineCityParts(street, false);

            var shop = new GameObject("Угловая чайная «Кохаку»").transform;
            shop.SetParent(junction, false);
            BuildCornerTeaFront(shop, new Vector3(-3.89f, 2.48f, -30.65f), Vector3.forward, 1.92f);
            BuildCornerTeaFront(shop, new Vector3(-2.47f, 2.48f, -31.38f), Vector3.right, 1.02f);
            AddTeaBladeSign(shop);
        }

        private void AddTeaBladeSign(Transform shop)
        {
            var trim = Material("Крепление выносной вывески чайной", new Color(.075f, .046f, .056f), city: true);
            var position = new Vector3(-2.42f, 4.60f, -31.41f);
            Part(shop, "Корпус двусторонней вывески", PrimitiveType.Cube, position,
                new Vector3(.94f, .38f, .13f), trim);
            Part(shop, "Кронштейн двусторонней вывески", PrimitiveType.Cube,
                new Vector3(-2.95f, 4.73f, -31.41f), new Vector3(.45f, .075f, .095f), trim);
            for (int face = -1; face <= 1; face += 2)
            {
                Vector3 outward = Vector3.forward * face;
                AddAlleyPrint(shop, "Выносная вывеска «Кохаку»", "KohakuTea",
                    position + outward * .068f, outward, new Vector2(.88f, .33f),
                    new Color(.79f, .53f, .29f));
            }
        }

        private void BuildCornerTeaFront(Transform shop, Vector3 windowCenter, Vector3 outward, float width)
        {
            var face = new GameObject("Витрина чайной").transform;
            face.SetParent(shop, false);
            face.SetLocalPositionAndRotation(windowCenter, Quaternion.LookRotation(outward));
            var timber = Material("Тёмное дерево чайной", new Color(.18f, .085f, .064f), city: true);
            var cloth = Material("Бордовый навес чайной", new Color(.49f, .072f, .065f), city: true, roofSnow: .73f);
            var amber = Material("Янтарное окно чайной", new Color(.69f, .40f, .17f), true, city: true);

            Part(face, "Деревянная рама", PrimitiveType.Cube, new Vector3(0f, 0f, -.06f),
                new Vector3(width + .13f, 1.13f, .26f), timber);
            Part(face, "Тёплое витринное стекло", PrimitiveType.Cube, new Vector3(0f, -.06f, .079f),
                new Vector3(width - .16f, .80f, .022f), amber);
            for (int pane = -1; pane <= 1; pane++)
                Part(face, "Переплёт витрины", PrimitiveType.Cube, new Vector3(pane * width * .25f, -.06f, .102f),
                    new Vector3(.048f, .83f, .047f), timber);
            Part(face, "Полка витрины", PrimitiveType.Cube, new Vector3(0f, -.33f, .111f),
                new Vector3(width - .12f, .055f, .055f), timber);
            var canopy = Part(face, "Наклонный навес чайной", PrimitiveType.Cube, new Vector3(0f, .47f, .37f),
                new Vector3(width + .19f, .078f, .58f), cloth);
            canopy.transform.localRotation = Quaternion.Euler(13f, 0f, 0f);
            CapWithSnow(canopy, .067f);
            Part(face, "Край тканевого навеса", PrimitiveType.Cube, new Vector3(0f, .395f, .65f),
                new Vector3(width + .19f, .125f, .041f), cloth);
            Part(face, "Корпус вывески чайной", PrimitiveType.Cube, new Vector3(0f, .739f, .037f),
                new Vector3(width * .86f, .36f, .17f), timber);
            Vector3 signPosition = face.TransformPoint(new Vector3(0f, .739f, .128f));
            AddAlleyPrint(shop, "こはく茶舗", "KohakuTea", signPosition, outward,
                new Vector2(width * .80f, .315f), new Color(.57f, .41f, .25f));
            CombineCityParts(face, false);
        }
    }
}
