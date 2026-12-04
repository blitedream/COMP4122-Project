using System;
using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Vfx
{
    /// <summary>All particle prefabs, generated and indexed by Meat Your Maker/Rebuild VFX.</summary>
    [CreateAssetMenu(menuName = "Meat Your Maker/VFX Catalog", fileName = "PvpVfxCatalog")]
    public sealed class PvpVfxCatalog : ScriptableObject
    {
        public string[] keys = new string[0];
        public GameObject[] prefabs = new GameObject[0];
        public GameObject panSmoke;
        public GameObject ovenHeat;

        [NonSerialized] Dictionary<string, GameObject> byKey;

        public int Count => keys != null ? keys.Length : 0;

        void EnsureIndex()
        {
            if (byKey != null) return;
            byKey = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < keys.Length && i < prefabs.Length; i++)
                if (!string.IsNullOrEmpty(keys[i]) && prefabs[i] != null) byKey[keys[i]] = prefabs[i];
        }

        public GameObject Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            EnsureIndex();
            return byKey.TryGetValue(key, out var prefab) ? prefab : null;
        }
    }
}
