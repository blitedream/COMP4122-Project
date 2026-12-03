using UnityEngine;
namespace KitchenRumble.Pvp {
public sealed class PvpAssets : ScriptableObject {
 public GameObject[] food, characters;
 public Texture2D[] portraits;
 public GameObject cookedPatty, oven, pan, bunBottom, bunTop, knife;

 // Food uses the pickup's sphere for physics. Strip imported mesh colliders before
 // the artwork is parented to that moving rigidbody (Destroy is end-of-frame).
 public static GameObject InstantiateVisual(GameObject prefab, Transform parent)
 {
  var visual = Instantiate(prefab);
  foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
  {
   collider.enabled = false;
   Destroy(collider);
  }
  visual.transform.SetParent(parent, false);
  return visual;
 }
} }
