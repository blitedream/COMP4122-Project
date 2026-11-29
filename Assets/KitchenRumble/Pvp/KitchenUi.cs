using UnityEngine;

namespace KitchenRumble.Pvp
{
    // Shared kitchen palette and outlined, soft food silhouettes for the HUD and menu.
    static class KitchenUi
    {
        public static readonly Color Ink = new Color(.12f, .20f, .17f);
        public static readonly Color Cream = new Color(1f, .94f, .80f);
        static readonly Color[] FoodColors = { new Color(.88f,.57f,.23f), new Color(.39f,.19f,.10f), new Color(1f,.78f,.16f), new Color(.92f,.22f,.16f) };

        public static void Block(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void Food(Rect rect, int ingredient, bool complete)
        {
            var color = complete ? FoodColors[ingredient] : new Color(.24f,.26f,.25f,.8f);
            // Scan-line silhouettes keep the artwork crisp at every screen size.
            for (int row = 0; row < 24; row++)
            {
                float y = (row + .5f) / 24f;
                float inset;
                switch (ingredient)
                {
                    case 0: // Bottom bun with a straight top and curved underside.
                        inset = (1 - Mathf.Sqrt(1 - y * y)) * .5f;
                        break;
                    case 1: // Irregular grilled patty edge.
                        inset = .035f + (1 - Mathf.Sqrt(1 - Mathf.Pow(y * 2 - 1, 2))) * .15f + Mathf.Sin(y * 32) * .015f;
                        break;
                    case 2: // Folded cheese slice with an asymmetric pointed edge.
                        inset = .04f + Mathf.Abs(y - .35f) * .17f;
                        break;
                    default: // Flat oval tomato slice.
                        inset = (1 - Mathf.Sqrt(1 - Mathf.Pow(y * 2 - 1, 2))) * .5f;
                        break;
                }
                var strip = new Rect(rect.x + rect.width * inset, rect.y + row * rect.height / 24, rect.width * (1 - inset * 2), rect.height / 24 + .5f);
                if (ingredient == 2) { strip.x += Mathf.Sin(y * 8) * rect.width * .07f; strip.width -= Mathf.Max(0, y - .6f) * rect.width * .25f; }
                Block(strip, Ink);
                if (row > 2 && row < 21)
                    Block(new Rect(strip.x + 3, strip.y, strip.width - 6, strip.height), color);
            }
            if (!complete) return;
            if (ingredient == 0)
                for (int seed = 0; seed < 7; seed++)
                    Block(new Rect(rect.x + 20 + seed * (rect.width - 40) / 7, rect.y + 8 + seed % 2 * 6, 5, 2), Cream);
            if (ingredient == 1)
                for (int mark = 0; mark < 4; mark++)
                    Block(new Rect(rect.x + rect.width * (.2f + mark * .18f), rect.y + 7, 4, rect.height - 14), new Color(.23f,.12f,.08f));
            if (ingredient == 3)
                Block(new Rect(rect.x + rect.width * .25f, rect.y + 6, rect.width * .4f, 3), new Color(1,.55f,.38f));
        }
    }
}


