using UnityEngine;

namespace KitchenRumble.Pvp
{
    static class KitchenUi
    {
        internal readonly struct PlateLayer
        {
            public readonly Ingredient ingredient;
            public readonly string name;
            public readonly string icon;

            public PlateLayer(Ingredient ingredient, string name, string icon)
            {
                this.ingredient = ingredient;
                this.name = name;
                this.icon = icon;
            }

            public Texture2D Texture(bool lit)
            {
                var tex = Resources.Load<Texture2D>("PlateIcons/" + icon + (lit ? "_color" : "_gray"));
                if (tex == null) Debug.LogError("[PVP] 缺少汉堡图标 " + icon);
                return tex;
            }
        }

        public static readonly PlateLayer[] PlateLayers =
        {
            new PlateLayer(Ingredient.Bun, "Bun crown", "bun_top"),
            new PlateLayer(Ingredient.Tomato, "Tomato slice", "tomato"),
            new PlateLayer(Ingredient.Cheese, "Folded cheese", "cheese"),
            new PlateLayer(Ingredient.Patty, "Grilled patty", "patty"),
            new PlateLayer(Ingredient.Bun, "Bun heel", "bun")
        };
    }
}
