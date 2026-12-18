using EvaVr.Player;
using UnityEngine;

namespace EvaVr.Combat
{
    public partial class ArenaPresentation
    {
        private void BuildArenaPerimeter()
        {
            var perimeter = new GameObject("Разметка границы движения").transform;
            perimeter.SetParent(_city, false);
            var curb = Material("Бетон внешней кромки", new Color(.37f, .40f, .45f), city: true);
            var amber = Material("Янтарная кромка арены", new Color(.78f, .43f, .11f), city: true);
            var plate = Material("Графитовые технические плиты", new Color(.16f, .18f, .23f), city: true);
            var plateFrame = Material("Окантовка технических плит", new Color(.40f, .42f, .46f), city: true);
            const float edge = ArenaMovementBounds.PlazaLimit;

            for (int side = 0; side < 4; side++)
            {
                var row = new GameObject("Сторона периметра " + (side + 1)).transform;
                row.SetParent(perimeter, false);
                row.localRotation = Quaternion.Euler(0f, side * 90f, 0f);

                for (int i = -10; i <= 10; i++)
                {
                    float x = i * 2.8f;
                    if (side == 2 && i == 0) continue; // Leave the access road and zebra clear.
                    Part(row, "Штрих у границы движения", PrimitiveType.Cube,
                        new Vector3(x, .054f, edge - .10f), new Vector3(1.40f, .016f, .20f), amber);
                    if (side != 2)
                        Part(row, "Сегмент внешнего бордюра", PrimitiveType.Cube,
                            new Vector3(x, .042f, edge + .21f), new Vector3(2.68f, .16f, .19f), curb);
                }

                // Recessed-looking covers live beyond the move limit, on the three sides without entrances.
                if (side != 2)
                    for (int i = -2; i <= 2; i++)
                    {
                        float x = i * 11f + 2.8f;
                        Part(row, "Рама технической плиты", PrimitiveType.Cube,
                            new Vector3(x, .059f, edge + .56f), new Vector3(1.16f, .10f, .54f), plateFrame);
                        Part(row, "Крышка технической плиты", PrimitiveType.Cube,
                            new Vector3(x, .113f, edge + .56f), new Vector3(1.04f, .014f, .42f), plate);
                        for (int slot = -1; slot <= 1; slot++)
                            Part(row, "Метка на крышке", PrimitiveType.Cube,
                                new Vector3(x + slot * .24f, .123f, edge + .56f),
                                new Vector3(.10f, .008f, .15f), plateFrame);
                    }
                CombineCityParts(row, false);
            }

            var access = new GameObject("Направляющие въезда").transform;
            access.SetParent(perimeter, false);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 3; i++)
                    Part(access, "Край доступной полосы переулка", PrimitiveType.Cube,
                        new Vector3(side * ArenaMovementBounds.RoadHalfWidth, .029f, -31.50f - .71f * i),
                        new Vector3(.065f, .012f, .36f), amber);
            CombineCityParts(access, false);
        }
    }
}
