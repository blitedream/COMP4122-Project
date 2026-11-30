using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    // Shared kitchen palette and outlined, soft food silhouettes for the HUD and menu.
    static class KitchenUi
    {
        public static readonly Color Ink = new Color(.12f, .20f, .17f);
        public static readonly Color Cream = new Color(1f, .94f, .80f);
        static readonly Color[] FoodColors = { new Color(.88f,.57f,.23f), new Color(.39f,.19f,.10f), new Color(1f,.78f,.16f), new Color(.92f,.22f,.16f) };
        static readonly Dictionary<IconKey, Texture2D> icons = new Dictionary<IconKey, Texture2D>();

        public static Texture2D Icon(int ingredient, bool complete, int width, int height)
        {
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            var key = new IconKey { ingredient = ingredient, complete = complete, width = width, height = height };
            if (!icons.TryGetValue(key, out var icon))
            {
                icon = Bake(ingredient, complete, width, height);
                icons.Add(key, icon);
            }
            return icon;
        }

        static Texture2D Bake(int ingredient, bool complete, int width, int height)
        {
            var pixels = new Color32[width * height];
            var rect = new Rect(0, 0, width, height);
            var color = complete ? FoodColors[ingredient] : new Color(.24f, .26f, .25f, .8f);
            for (int row = 0; row < 24; row++)
            {
                float y = (row + .5f) / 24f;
                float inset;
                switch (ingredient)
                {
                    case 0:
                        inset = (1 - Mathf.Sqrt(1 - y * y)) * .5f;
                        break;
                    case 1:
                        inset = .035f + (1 - Mathf.Sqrt(1 - Mathf.Pow(y * 2 - 1, 2))) * .15f + Mathf.Sin(y * 32) * .015f;
                        break;
                    case 2:
                        inset = .04f + Mathf.Abs(y - .35f) * .17f;
                        break;
                    default:
                        inset = (1 - Mathf.Sqrt(1 - Mathf.Pow(y * 2 - 1, 2))) * .5f;
                        break;
                }
                var strip = new Rect(rect.x + rect.width * inset, rect.y + row * rect.height / 24, rect.width * (1 - inset * 2), rect.height / 24 + .5f);
                if (ingredient == 2) { strip.x += Mathf.Sin(y * 8) * rect.width * .07f; strip.width -= Mathf.Max(0, y - .6f) * rect.width * .25f; }
                Fill(pixels, width, height, strip, Ink);
                if (row > 2 && row < 21)
                    Fill(pixels, width, height, new Rect(strip.x + 3, strip.y, strip.width - 6, strip.height), color);
            }
            if (complete && ingredient == 0)
                for (int seed = 0; seed < 7; seed++)
                    Fill(pixels, width, height, new Rect(rect.x + 20 + seed * (rect.width - 40) / 7, rect.y + 8 + seed % 2 * 6, 5, 2), Cream);
            if (complete && ingredient == 1)
                for (int mark = 0; mark < 4; mark++)
                    Fill(pixels, width, height, new Rect(rect.x + rect.width * (.2f + mark * .18f), rect.y + 7, 4, rect.height - 14), new Color(.23f, .12f, .08f));
            if (complete && ingredient == 3)
                Fill(pixels, width, height, new Rect(rect.x + rect.width * .25f, rect.y + 6, rect.width * .4f, 3), new Color(1, .55f, .38f));
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static void Fill(Color32[] pixels, int width, int height, Rect rect, Color color)
        {
            if (rect.width <= 0 || rect.height <= 0) return;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(rect.x), 0, width);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(rect.xMax), 0, width);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(rect.y), 0, height);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(rect.yMax), 0, height);
            var pixel = (Color32)color;
            for (int y = y0; y < y1; y++)
            {
                int row = (height - 1 - y) * width;
                for (int x = x0; x < x1; x++) pixels[row + x] = pixel;
            }
        }

        struct IconKey
        {
            public int ingredient, width, height;
            public bool complete;
            public override int GetHashCode() => (((ingredient * 397) ^ width) * 397 ^ height) * 397 ^ (complete ? 1 : 0);
            public override bool Equals(object obj) => obj is IconKey other && ingredient == other.ingredient && width == other.width && height == other.height && complete == other.complete;
        }
    }
}


