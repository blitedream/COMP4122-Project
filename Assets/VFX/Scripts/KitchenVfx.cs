using System;
using System.Collections.Generic;
using UnityEngine;
using KitchenRumble.Pvp;

namespace KitchenRumble.Vfx
{
    /// <summary>
    /// Runtime owner for all Kitchen Rumble particles. Bursts are pooled and capped;
    /// the pan smoke and oven heat are one persistent emitter each, driven only by
    /// real cooking state. Events are called from the same replicated detectors as
    /// the audio, so one valid event produces one effect per peer.
    /// </summary>
    [DefaultExecutionOrder(850)]
    public sealed class KitchenVfx : MonoBehaviour
    {
        public const int MaxActiveBursts = 24;
        public static KitchenVfx Instance { get; private set; }
        public static bool Verbose;
        public static event Action<string, float> Played;

        PvpVfxCatalog catalog;
        readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        readonly Dictionary<string, Queue<GameObject>> pools = new Dictionary<string, Queue<GameObject>>();
        readonly Dictionary<string, int> created = new Dictionary<string, int>();
        readonly List<ActiveBurst> active = new List<ActiveBurst>();

        struct ActiveBurst
        {
            public GameObject obj;
            public VfxBurst burst;
            public string key;
            public float releaseAt;
        }

        VfxBurst panSmoke, ovenHeat;
        GameObject panSmokeObj, ovenHeatObj;
        bool panOn, ovenOn;

        public bool MaterialsOk { get; private set; }
        public int CatalogCount => catalog != null ? catalog.Count : 0;
        public int ActiveBursts => active.Count;
        public bool PanSmokeActive => panOn;
        public bool OvenHeatActive => ovenOn;
        public bool PanSmokeAudible => panOn || (panSmokeObj != null && panSmokeObj.activeInHierarchy && panSmoke != null && !panSmoke.AllDead());
        public bool OvenHeatAudible => ovenOn || (ovenHeatObj != null && ovenHeatObj.activeInHierarchy && ovenHeat != null && !ovenHeat.AllDead());
        public bool CookingClean => !panOn && !ovenOn && !PanSmokeAudible && !OvenHeatAudible;

        public static KitchenVfx Boot(GameObject host)
        {
            if (host == null) return null;
            var existing = host.GetComponent<KitchenVfx>();
            if (existing != null) { Instance = existing; return existing; }
            return host.AddComponent<KitchenVfx>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            catalog = Resources.Load<PvpVfxCatalog>("PvpVfxCatalog");
            if (catalog == null)
            {
                Debug.LogError("[VFX] PvpVfxCatalog missing from Resources; no particles will play.");
                MaterialsOk = false;
                return;
            }

            for (int i = 0; i < catalog.Count; i++)
            {
                var prefab = catalog.prefabs != null && i < catalog.prefabs.Length ? catalog.prefabs[i] : null;
                var key = catalog.keys != null && i < catalog.keys.Length ? catalog.keys[i] : null;
                if (prefab == null || string.IsNullOrEmpty(key) || prefabs.ContainsKey(key)) continue;
                prefabs[key] = prefab;
                pools[key] = new Queue<GameObject>();
                created[key] = 0;
                int warm = Warmup(key);
                for (int w = 0; w < warm; w++) pools[key].Enqueue(InstantiateInstance(key));
            }
            BuildContinuous();
            CheckMaterials();
            if (Verbose)
                Debug.Log("[VFX] boot catalog=" + CatalogCount + " materials=" + (MaterialsOk ? "ok" : "FAIL")
                    + " bursts=" + prefabs.Count + " panSmoke=" + (panSmoke != null) + " ovenHeat=" + (ovenHeat != null));
        }

        void BuildContinuous()
        {
            if (catalog.panSmoke != null)
            {
                panSmokeObj = Instantiate(catalog.panSmoke, transform);
                panSmokeObj.name = catalog.panSmoke.name + " (cooking)";
                panSmoke = panSmokeObj.GetComponent<VfxBurst>();
                panSmokeObj.SetActive(false);
            }
            if (catalog.ovenHeat != null)
            {
                ovenHeatObj = Instantiate(catalog.ovenHeat, transform);
                ovenHeatObj.name = catalog.ovenHeat.name + " (cooking)";
                ovenHeat = ovenHeatObj.GetComponent<VfxBurst>();
                ovenHeatObj.SetActive(false);
            }
        }

        int Warmup(string key)
        {
            if (key.StartsWith("hit_", StringComparison.Ordinal)) return 3;
            if (key.StartsWith("land_", StringComparison.Ordinal)) return 2;
            return 2;
        }

        int PerKeyCap(string key)
        {
            if (key.StartsWith("hit_", StringComparison.Ordinal)) return 4;
            if (key.StartsWith("land_", StringComparison.Ordinal)) return 3;
            if (key.StartsWith("settle_", StringComparison.Ordinal)) return 2;
            return 3;
        }

        GameObject InstantiateInstance(string key)
        {
            created.TryGetValue(key, out int n);
            created[key] = n + 1;
            var obj = Instantiate(prefabs[key], transform);
            obj.name = prefabs[key].name + " (pool)";
            obj.SetActive(false);
            return obj;
        }

        GameObject Take(string key)
        {
            var queue = pools[key];
            if (queue.Count > 0) return queue.Dequeue();
            if (created[key] < PerKeyCap(key)) return InstantiateInstance(key);
            return null;
        }

        void Release(int index)
        {
            if (index < 0 || index >= active.Count) return;
            var a = active[index];
            active.RemoveAt(index);
            if (a.obj != null)
            {
                a.obj.SetActive(false);
                if (pools.TryGetValue(a.key, out var queue)) queue.Enqueue(a.obj);
            }
        }

        void RecycleOldest(string key)
        {
            for (int i = 0; i < active.Count; i++)
            {
                if (key == null || active[i].key == key) { Release(i); return; }
            }
        }

        int ActiveForKey(string key)
        {
            int n = 0;
            for (int i = 0; i < active.Count; i++) if (active[i].key == key) n++;
            return n;
        }

        /// <summary>Play one pooled burst. intensity &gt; 1.15 is a finisher/priority effect.</summary>
        public bool Play(string key, Vector3 position, Quaternion rotation, float intensity = 1f, Color? tint = null)
        {
            if (catalog == null || string.IsNullOrEmpty(key) || !prefabs.ContainsKey(key)) return false;
            bool important = intensity > 1.15f;
            if (ActiveForKey(key) >= PerKeyCap(key))
            {
                if (!important) { if (Verbose) Debug.Log("[VFX] capped key=" + key); return false; }
                RecycleOldest(key);
            }
            if (active.Count >= MaxActiveBursts)
            {
                if (!important) { if (Verbose) Debug.Log("[VFX] capped global active=" + active.Count); return false; }
                RecycleOldest(null);
            }

            var obj = Take(key);
            if (obj == null) { if (Verbose) Debug.Log("[VFX] pool full key=" + key); return false; }
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.SetActive(true);
            var burst = obj.GetComponent<VfxBurst>();
            if (burst == null) { obj.SetActive(false); return false; }
            burst.Play(intensity, tint);
            float life = Mathf.Max(.45f, burst.Life);
            active.Add(new ActiveBurst { obj = obj, burst = burst, key = key, releaseAt = Time.unscaledTime + life + .35f });
            Played?.Invoke(key, intensity);
            if (Verbose)
                Debug.Log("[VFX] play " + key + " intensity=" + intensity.ToString("F2") + " active=" + active.Count
                    + " pos=" + position.ToString("F1"));
            return true;
        }

        /// <summary>One persistent source per device, driven by the real cooking state.</summary>
        public void SetCooking(bool pan, bool oven, Vector3 panPosition, Vector3 ovenPosition)
        {
            if (panSmoke != null && panSmokeObj != null)
            {
                if (pan)
                {
                    panSmokeObj.transform.position = panPosition;
                    if (!panOn)
                    {
                        panOn = true;
                        panSmokeObj.SetActive(true);
                        panSmoke.Play(1f);
                        if (Verbose) Debug.Log("[VFX] cook pan start");
                    }
                }
                else if (panOn)
                {
                    panOn = false;
                    panSmoke.StopEmitting();
                    if (Verbose) Debug.Log("[VFX] cook pan stop");
                }
            }

            if (ovenHeat != null && ovenHeatObj != null)
            {
                if (oven)
                {
                    ovenHeatObj.transform.position = ovenPosition;
                    if (!ovenOn)
                    {
                        ovenOn = true;
                        ovenHeatObj.SetActive(true);
                        ovenHeat.Play(1f);
                        if (Verbose) Debug.Log("[VFX] cook oven start");
                    }
                }
                else if (ovenOn)
                {
                    ovenOn = false;
                    ovenHeat.StopEmitting();
                    if (Verbose) Debug.Log("[VFX] cook oven stop");
                }
            }
        }

        void UpdateContinuous()
        {
            if (!panOn && panSmokeObj != null && panSmokeObj.activeSelf && panSmoke != null && panSmoke.AllDead())
                panSmokeObj.SetActive(false);
            if (!ovenOn && ovenHeatObj != null && ovenHeatObj.activeSelf && ovenHeat != null && ovenHeat.AllDead())
                ovenHeatObj.SetActive(false);
        }

        void Update()
        {
            float now = Time.unscaledTime;
            for (int i = active.Count - 1; i >= 0; i--)
                if (now >= active[i].releaseAt) Release(i);

            var session = PvpSession.Instance;
            if (session == null || session.State == null || !session.State.running)
                SetCooking(false, false, Vector3.zero, Vector3.zero);
            UpdateContinuous();
        }

        void CheckMaterials()
        {
            MaterialsOk = true;
            var mats = new HashSet<Material>();
            var all = new List<GameObject>();
            if (catalog.prefabs != null) all.AddRange(catalog.prefabs);
            if (catalog.panSmoke != null) all.Add(catalog.panSmoke);
            if (catalog.ovenHeat != null) all.Add(catalog.ovenHeat);
            int rendererCount = 0;
            foreach (var prefab in all)
            {
                if (prefab == null) continue;
                foreach (var renderer in prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
                {
                    rendererCount++;
                    var mat = renderer.sharedMaterial;
                    if (mat == null || mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
                    {
                        MaterialsOk = false;
                        Debug.LogError("[VFX] pink/missing material on " + prefab.name + " renderer=" + renderer.name);
                        continue;
                    }
                    mats.Add(mat);
                    if (mat.renderQueue != 3000) Debug.LogWarning("[VFX] material " + mat.name + " renderQueue=" + mat.renderQueue + " (expected 3000 transparent)");
                    if (renderer.sortMode != ParticleSystemSortMode.Distance) Debug.LogWarning("[VFX] renderer " + renderer.name + " sortMode=" + renderer.sortMode);
                }
            }
            Debug.Log("[VFX] materials=" + (MaterialsOk ? "ok" : "FAIL") + " prefabs=" + all.Count
                + " renderers=" + rendererCount + " materials=" + mats.Count);
        }

        public string Summary => "catalog=" + CatalogCount + " materials=" + (MaterialsOk ? "ok" : "FAIL")
            + " active=" + active.Count + " pan=" + PanSmokeAudible + " oven=" + OvenHeatAudible + " clean=" + CookingClean;

        public static string DebugSummary() => Instance != null ? Instance.Summary : "vfx=none";

        public static void Hit(string ingredient, Vector3 position, Vector3 direction, bool finisher)
        {
            if (Instance == null) return;
            var dir = direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.up;
            dir.y = Mathf.Max(.18f, dir.y);
            dir.Normalize();
            // Start just outside the body so droplets/crumbs are not buried in the character.
            var origin = position + dir * .16f;
            // Tomato/meat drops stay read as single droplets even on the finisher.
            float intensity = finisher ? (ingredient == "tomato" || ingredient == "patty" ? 1.15f : 1.35f) : 1f;
            Instance.Play("hit_" + ingredient, origin, Quaternion.LookRotation(dir, Vector3.up), intensity);
        }

        public static void Pickup(string ingredient, Vector3 position)
        {
            if (Instance == null) return;
            Instance.Play("pickup", position, Quaternion.identity, .85f, ColorFor(ingredient));
        }

        public static void Throw(string ingredient, Vector3 position, Vector3 direction)
        {
            if (Instance == null) return;
            var dir = direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
            Instance.Play("throw", position, Quaternion.LookRotation(dir, Vector3.up), .8f, ColorFor(ingredient));
        }

        public static void Land(string ingredient, Vector3 position)
        {
            if (Instance == null) return;
            Instance.Play("land_" + ingredient, position, Quaternion.identity, .9f);
        }

        public static void PanPlace(Vector3 position)
        {
            if (Instance != null) Instance.Play("pan_place", position, Quaternion.identity, .9f);
        }

        public static void PanDone(Vector3 position)
        {
            if (Instance != null) Instance.Play("pan_done", position, Quaternion.identity, .95f);
        }

        public static void BunPop(Vector3 position)
        {
            if (Instance != null) Instance.Play("bun_pop", position, Quaternion.identity, 1f);
        }

        public static void OvenDoor(Vector3 position)
        {
            if (Instance != null) Instance.Play("oven_door", position, Quaternion.identity, .9f);
        }

        public static void Plate(string ingredient, Vector3 position)
        {
            if (Instance != null) Instance.Play("plate", position, Quaternion.identity, 1f, ColorFor(ingredient));
        }

        public static void Dash(Vector3 position, Vector3 direction)
        {
            if (Instance == null) return;
            var dir = direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
            Instance.Play("dash", position, Quaternion.LookRotation(dir, Vector3.up), 1f);
        }

        public static void DashKnock(string ingredient, Vector3 position)
        {
            if (Instance == null) return;
            Instance.Play("dash_knock", position, Quaternion.identity, 1f);
            Instance.Play("land_" + ingredient, position, Quaternion.identity, .8f);
        }

        public static void SettlementLayer(string ingredient, Vector3 position)
        {
            if (Instance == null) return;
            Instance.Play("settle_" + ingredient, position, Quaternion.identity, 1f, ColorFor(ingredient));
        }

        public static void Cooking(bool pan, bool oven, Vector3 panPosition, Vector3 ovenPosition)
        {
            if (Instance != null) Instance.SetCooking(pan, oven, panPosition, ovenPosition);
        }

        public static Color ColorFor(string ingredient)
        {
            switch (ingredient)
            {
                case "bun": return new Color(1f, .88f, .55f);
                case "patty": return new Color(.86f, .42f, .25f);
                case "cheese": return new Color(1f, .82f, .28f);
                case "tomato": return new Color(1f, .36f, .24f);
                default: return new Color(1f, .9f, .7f);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
