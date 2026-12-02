using UnityEngine;

namespace KitchenRumble.Pvp
{
    static class KitchenUi
    {
        // Each atlas row contains the unplated and colored versions of one drawing.
        internal readonly struct PlateLayer
        {
            public readonly Ingredient ingredient;
            public readonly string name;
            public readonly int height;

            public PlateLayer(Ingredient ingredient, string name, int height)
            {
                this.ingredient = ingredient;
                this.name = name;
                this.height = height;
            }

            public Rect AtlasRect(int row, bool lit)
            {
                const float atlasHeight = 170f;
                return new Rect(lit ? .5f : 0f, 1f - (34 * row + height) / atlasHeight, .5f, height / atlasHeight);
            }
        }

        public const float LayerWidth = 112f;
        public static readonly PlateLayer[] PlateLayers =
        {
            new PlateLayer(Ingredient.Bun, "Bun crown", 34),
            new PlateLayer(Ingredient.Tomato, "Tomato slice", 21),
            new PlateLayer(Ingredient.Cheese, "Folded cheese", 22),
            new PlateLayer(Ingredient.Patty, "Grilled patty", 23),
            new PlateLayer(Ingredient.Bun, "Bun heel", 20)
        };
    }
}
