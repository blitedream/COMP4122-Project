using UnityEngine;
using KitchenRumble.Vfx;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        // The audio result sequence is the shared clock for the four settlement layers.
        void VfxBind()
        {
            KitchenAudio.ResultLayerPlayed += VfxResultLayer;
        }

        void VfxUnbind()
        {
            KitchenAudio.ResultLayerPlayed -= VfxResultLayer;
        }

        void VfxResultLayer(int layer)
        {
            if (layer < 0 || layer > 3) return;
            int winner = audioWinner;
            if (winner < 0 && world != null) winner = world.winner;
            if (winner < 0 || winner >= 4) return;
            Vector3 pos = plates[winner] + Vector3.up * (.16f + layer * .12f);
            if (platedModels[winner, layer] != null)
                pos = platedModels[winner, layer].transform.position + Vector3.up * .04f;
            KitchenVfx.SettlementLayer(IngredientKey((Ingredient)layer), pos);
        }
    }
}
