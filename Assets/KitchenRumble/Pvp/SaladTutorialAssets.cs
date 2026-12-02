using UnityEngine;

namespace KitchenRumble.Pvp
{
    // Shared references keep the original KayKit cel materials and palette in the Windows player.
    public sealed class SaladTutorialAssets : ScriptableObject
    {
        public GameObject lettuce, tomato, choppedLettuce, slicedTomato, tomatoSlice;
        public GameObject cuttingBoard, saladBowl, knife, crate;
        public GameObject fridge, stove, hood, sink, shelf, jar, plates;
        public Material trim;
    }
}
