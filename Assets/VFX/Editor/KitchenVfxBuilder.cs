using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KitchenRumble.Vfx.Editor
{
    /// <summary>
    /// Generates the VFX textures' materials, particle prefabs and Resources catalog.
    /// Run from Meat Your Maker/Rebuild VFX or batch with:
    /// -executeMethod KitchenRumble.Vfx.Editor.KitchenVfxBuilder.BuildFromCommandLine
    /// </summary>
    public static class KitchenVfxBuilder
    {
        const string Root = "Assets/VFX";
        const string TextureDir = Root + "/Textures";
        const string MaterialDir = Root + "/Materials";
        const string PrefabsDir = Root + "/Prefabs";
        const string IngredientDir = Root + "/Prefabs/Ingredients";
        const string EventDir = Root + "/Prefabs/Events";
        const string CookingDir = Root + "/Prefabs/Cooking";
        const string ResourceDir = Root + "/Resources";
        const string CatalogPath = ResourceDir + "/PvpVfxCatalog.asset";

        sealed class Spec
        {
            public string name;
            public Material material;
            public Color a = Color.white, b = Color.white;
            public int count;
            public float lifeMin = .4f, lifeMax = .7f;
            public float speedMin = 1f, speedMax = 2f;
            public float sizeMin = .05f, sizeMax = .1f;
            public float gravity;
            public float angle = 50f;
            public float radius = .06f;
            public bool loop, stretched, spin, noise;
            public float alpha = 1f;
            public float driftY;
            public float rate;
            public Vector3 box = Vector3.one;
            public ParticleSystemShapeType shape = ParticleSystemShapeType.Cone;
            public bool billow;
            public float burstTime;
            public Vector3 offset = Vector3.zero, euler = Vector3.zero;
        }

        struct Entry { public string key; public GameObject prefab; public Entry(string k, GameObject p) { key = k; prefab = p; } }

        [MenuItem("Meat Your Maker/Rebuild VFX")]
        public static void BuildFromMenu() { Build(); }

        public static void BuildFromCommandLine() { Build(); }

        public static void Build()
        {
            try
            {
                EnsureFolders();
                AssetDatabase.Refresh();
                var mats = BuildMaterials();
                var catalogEntries = new List<Entry>();
                GameObject panSmoke = BuildPanSmoke(mats);
                GameObject ovenHeat = BuildOvenHeat(mats);

                BuildIngredientHits(mats, catalogEntries);
                BuildIngredientLands(mats, catalogEntries);
                BuildEvents(mats, catalogEntries);

                var catalog = AssetDatabase.LoadAssetAtPath<PvpVfxCatalog>(CatalogPath);
                if (catalog == null)
                {
                    catalog = ScriptableObject.CreateInstance<PvpVfxCatalog>();
                    AssetDatabase.CreateAsset(catalog, CatalogPath);
                }
                var keys = new List<string>();
                var prefabs = new List<GameObject>();
                foreach (var e in catalogEntries)
                {
                    if (e.prefab == null) continue;
                    keys.Add(e.key);
                    prefabs.Add(e.prefab);
                }
                catalog.keys = keys.ToArray();
                catalog.prefabs = prefabs.ToArray();
                catalog.panSmoke = panSmoke;
                catalog.ovenHeat = ovenHeat;
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                int matCount = 0;
                foreach (var m in mats.Values) if (m != null) matCount++;
                Debug.Log("[VFXBUILD] complete catalog=" + keys.Count + " materials=" + matCount
                    + " panSmoke=" + (panSmoke != null) + " ovenHeat=" + (ovenHeat != null));
            }
            catch (Exception ex)
            {
                Debug.LogError("[VFXBUILD] FAILED " + ex);
                throw;
            }
        }

        static void EnsureFolders()
        {
            foreach (var p in new[] { Root, TextureDir, MaterialDir, PrefabsDir, IngredientDir, EventDir, CookingDir, ResourceDir })
            {
                if (!AssetDatabase.IsValidFolder(p))
                {
                    var parent = Path.GetDirectoryName(p).Replace('\\', '/');
                    var leaf = Path.GetFileName(p);
                    AssetDatabase.CreateFolder(parent, leaf);
                }
            }
        }

        static Dictionary<string, Material> BuildMaterials()
        {
            var mats = new Dictionary<string, Material>();
            // Material name -> texture. Ingredient-specific materials keep the
            // red juice, yellow seeds, coloured cheese strips and oil visually
            // independent instead of sharing one generic particle colour.
            var defs = new (string mat, string tex)[]
            {
                ("crumb", "crumb"), ("droplet", "droplet"), ("seed", "seed"),
                ("smoke_puff", "smoke_puff"), ("heat_wave", "heat_wave"),
                ("star", "star"), ("bubble", "bubble"), ("ring", "ring"),
                ("dust", "dust"), ("soft_dot", "soft_dot"),
                ("tomato_juice", "droplet"), ("tomato_seed", "seed"),
                ("meat_juice", "droplet"), ("cheese_strip", "cheese_strip"),
                ("bun_crumb", "crumb"), ("oil", "oil_droplet")
            };
            foreach (var def in defs)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureDir + "/" + def.tex + ".png");
                if (tex == null)
                {
                    Debug.LogError("[VFXBUILD] texture missing " + def.tex + ".png");
                    continue;
                }
                var path = MaterialDir + "/M_" + def.mat + ".mat";
                AssetDatabase.DeleteAsset(path);
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                var mat = new Material(shader) { name = "M_" + def.mat };
                mat.mainTexture = tex;
                mat.SetTexture("_MainTex", tex);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = 3000;
                AssetDatabase.CreateAsset(mat, path);
                mats[def.mat] = mat;
                Debug.Log("[VFXBUILD] material " + def.mat + " texture=" + def.tex + " shader=" + shader.name);
            }
            AssetDatabase.SaveAssets();
            return mats;
        }

        static GameObject Prefab(string folder, string name, Action<Transform> build)
        {
            var path = folder + "/" + name + ".prefab";
            AssetDatabase.DeleteAsset(path);
            var root = new GameObject(name);
            build(root.transform);
            root.AddComponent<VfxBurst>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static ParticleSystem Add(Transform parent, Spec spec)
        {
            var go = new GameObject(spec.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = spec.offset;
            go.transform.localRotation = Quaternion.Euler(spec.euler);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = spec.loop ? 2f : .1f;
            main.loop = spec.loop;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(spec.lifeMin, spec.lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(spec.speedMin, spec.speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(spec.sizeMin, spec.sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(spec.a, spec.b);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = spec.gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = spec.loop
                ? Mathf.Max(12, Mathf.CeilToInt(spec.rate * spec.lifeMax * 1.8f))
                : Mathf.Max(8, spec.count * 3);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = spec.loop ? spec.rate : 0f;
            if (!spec.loop)
                emission.SetBursts(new[] { new ParticleSystem.Burst(spec.burstTime, (short)Mathf.Max(1, spec.count)) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = spec.shape;
            shape.angle = spec.angle;
            shape.radius = spec.radius;
            shape.radiusThickness = 1f;
            if (spec.shape == ParticleSystemShapeType.Box) shape.scale = spec.box;

            if (Mathf.Abs(spec.driftY) > .0001f)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(0f);
                vel.y = new ParticleSystem.MinMaxCurve(spec.driftY);
                vel.z = new ParticleSystem.MinMaxCurve(0f);
            }

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(Mathf.Clamp01(spec.alpha), .12f),
                    new GradientAlphaKey(Mathf.Clamp01(spec.alpha), .68f),
                    new GradientAlphaKey(0f, 1f)
                });
            color.color = new ParticleSystem.MinMaxGradient(grad);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            AnimationCurve sizeCurve = spec.billow
                ? new AnimationCurve(new Keyframe(0f, .65f), new Keyframe(.35f, 1.2f), new Keyframe(1f, .12f))
                : new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, .08f));
            size.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            if (spec.spin)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-Mathf.PI * 2f, Mathf.PI * 2f);
            }

            if (spec.noise)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = new ParticleSystem.MinMaxCurve(.03f, .12f);
                noise.frequency = .45f;
                noise.scrollSpeed = new ParticleSystem.MinMaxCurve(.15f);
                noise.damping = true;
                noise.octaveCount = 1;
                noise.quality = ParticleSystemNoiseQuality.Low;
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = spec.material;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.renderMode = spec.stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (spec.stretched)
            {
                renderer.velocityScale = .055f;
                renderer.lengthScale = 1.35f;
            }
            renderer.maxParticleSize = .6f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        static Spec S(string name, Material m, Color a, Color b, int count, float lifeMin, float lifeMax,
            float speedMin, float speedMax, float sizeMin, float sizeMax, float gravity, ParticleSystemShapeType shape = ParticleSystemShapeType.Cone,
            float angle = 50f, float radius = .06f, bool spin = false, bool stretched = false, bool billow = false, bool noise = false,
            float alpha = 1f, float driftY = 0f, bool loop = false, float rate = 0f, Vector3 box = default,
            float burstTime = 0f, Vector3 offset = default, Vector3 euler = default)
        {
            return new Spec
            {
                name = name, material = m, a = a, b = b, count = count, lifeMin = lifeMin, lifeMax = lifeMax,
                speedMin = speedMin, speedMax = speedMax, sizeMin = sizeMin, sizeMax = sizeMax, gravity = gravity,
                shape = shape, angle = angle, radius = radius, spin = spin, stretched = stretched, billow = billow,
                noise = noise, alpha = alpha, driftY = driftY, loop = loop, rate = rate,
                box = box == default ? Vector3.one : box,
                burstTime = burstTime, offset = offset, euler = euler
            };
        }

        static void BuildIngredientHits(Dictionary<string, Material> m, List<Entry> list)
        {
            // Sampled from the KayKit restaurant atlas: warm crust brown, tan
            // exterior, cream/pale interior. Two emitters keep the dry crumb
            // colours and sizes independent.
            var crust = new Color(.70f, .44f, .24f);
            var tan = new Color(.86f, .66f, .42f);
            var cream = new Color(.97f, .90f, .76f);
            var pale = new Color(1f, .95f, .85f);
            var bun = Prefab(IngredientDir, "hit_bun", root =>
            {
                Add(root, S("Interior", m["bun_crumb"], cream, pale, 11, .42f, .8f, 1.4f, 2.8f, .06f, .13f, .85f, spin: true));
                Add(root, S("Crust", m["bun_crumb"], crust, tan, 4, .35f, .6f, 1.1f, 2.1f, .05f, .09f, .9f,
                    angle: 65f, spin: true, burstTime: .025f, offset: new Vector3(0f, .04f, 0f), euler: new Vector3(0f, 18f, -8f)));
            });
            list.Add(new Entry("hit_bun", bun));

            var juiceDeep = new Color(.62f, .06f, .05f);
            var juiceDark = new Color(.48f, .035f, .03f);
            var seedYellow = new Color(1f, .84f, .22f);
            var seedPale = new Color(1f, .92f, .47f);
            var tomato = Prefab(IngredientDir, "hit_tomato", root =>
            {
                Add(root, S("Juice", m["tomato_juice"], juiceDeep, juiceDark, 3, .3f, .5f, 1.5f, 2.4f, .025f, .04f, 1.1f,
                    angle: 45f, radius: .04f));
                Add(root, S("Seeds", m["tomato_seed"], seedYellow, seedPale, 2, .28f, .45f, .9f, 1.6f, .02f, .032f, .9f,
                    angle: 65f, radius: .05f, spin: true, burstTime: .035f,
                    offset: new Vector3(0f, .025f, 0f), euler: new Vector3(0f, 15f, 8f)));
            });
            list.Add(new Entry("hit_tomato", tomato));

            var meatLight = new Color(1f, .52f, .43f);
            var meatPale = new Color(1f, .64f, .54f);
            var patty = Prefab(IngredientDir, "hit_patty", root =>
            {
                Add(root, S("Juice", m["meat_juice"], meatLight, meatPale, 3, .28f, .45f, 1.2f, 2f, .022f, .035f, 1.15f,
                    angle: 50f, radius: .04f));
            });
            list.Add(new Entry("hit_patty", patty));

            var cheeseHit = Prefab(IngredientDir, "hit_cheese", root =>
            {
                Add(root, S("Strips", m["cheese_strip"], Color.white, Color.white, 9, .5f, .85f, 1.4f, 2.8f, .09f, .16f, .7f,
                    angle: 55f, radius: .06f, spin: true));
                Add(root, S("Bits", m["cheese_strip"], Color.white, Color.white, 4, .35f, .6f, 1f, 2f, .05f, .09f, .8f,
                    angle: 65f, radius: .05f, spin: true, burstTime: .03f,
                    offset: new Vector3(0f, .02f, 0f), euler: new Vector3(0f, -12f, -8f)));
            });
            list.Add(new Entry("hit_cheese", cheeseHit));
        }

        static void BuildIngredientLands(Dictionary<string, Material> m, List<Entry> list)
        {
            var crust = new Color(.70f, .44f, .24f);
            var tan = new Color(.86f, .66f, .42f);
            var cream = new Color(.97f, .90f, .76f);
            var bun = Prefab(IngredientDir, "land_bun", root =>
            {
                Add(root, S("Crumbs", m["bun_crumb"], cream, tan, 6, .3f, .6f, .8f, 1.8f, .05f, .1f, .9f,
                    ParticleSystemShapeType.Sphere, radius: .12f, spin: true));
            });
            list.Add(new Entry("land_bun", bun));

            var tomato = Prefab(IngredientDir, "land_tomato", root =>
            {
                Add(root, S("Juice", m["tomato_juice"], new Color(.62f, .06f, .05f), new Color(.48f, .035f, .03f), 2, .22f, .35f, .4f, 1f, .02f, .032f, 1f,
                    ParticleSystemShapeType.Sphere, radius: .08f));
                Add(root, S("Seeds", m["tomato_seed"], new Color(1f, .84f, .22f), new Color(1f, .92f, .47f), 1, .22f, .35f, .4f, .8f, .018f, .028f, .9f,
                    ParticleSystemShapeType.Sphere, radius: .06f, spin: true, burstTime: .02f,
                    offset: new Vector3(0f, .02f, 0f), euler: new Vector3(0f, 12f, 0f)));
            });
            list.Add(new Entry("land_tomato", tomato));

            var patty = Prefab(IngredientDir, "land_patty", root =>
            {
                Add(root, S("Juice", m["meat_juice"], new Color(1f, .52f, .43f), new Color(1f, .64f, .54f), 2, .22f, .35f, .4f, 1f, .018f, .03f, 1f,
                    ParticleSystemShapeType.Sphere, radius: .08f));
            });
            list.Add(new Entry("land_patty", patty));

            var cheeseLand = Prefab(IngredientDir, "land_cheese", root =>
            {
                Add(root, S("Strips", m["cheese_strip"], Color.white, Color.white, 5, .3f, .6f, .8f, 1.8f, .06f, .12f, .8f,
                    ParticleSystemShapeType.Sphere, radius: .1f, spin: true));
                Add(root, S("Bits", m["cheese_strip"], Color.white, Color.white, 2, .25f, .45f, .6f, 1.2f, .04f, .07f, .8f,
                    ParticleSystemShapeType.Sphere, radius: .08f, spin: true, burstTime: .02f));
            });
            list.Add(new Entry("land_cheese", cheeseLand));
        }

        static void BuildEvents(Dictionary<string, Material> m, List<Entry> list)
        {
            var cream = new Color(1f, .95f, .78f);
            var gold = new Color(1f, .82f, .35f);
            var warmGray = new Color(.68f, .64f, .58f);
            var warmWhite = new Color(1f, .9f, .72f);

            var pickup = Prefab(EventDir, "pickup", root =>
            {
                Add(root, S("Sparkle", m["star"], cream, gold, 6, .35f, .6f, .5f, 1.3f, .03f, .07f, -.08f, ParticleSystemShapeType.Sphere, radius: .05f, spin: true, alpha: .9f));
            });
            list.Add(new Entry("pickup", pickup));

            var throwPrefab = Prefab(EventDir, "throw", root =>
            {
                Add(root, S("Air", m["soft_dot"], cream, warmWhite, 4, .2f, .35f, 2f, 3f, .02f, .05f, 0f, ParticleSystemShapeType.Cone, angle: 24f, radius: .02f, alpha: .7f));
            });
            list.Add(new Entry("throw", throwPrefab));

            var panPlace = Prefab(EventDir, "pan_place", root =>
            {
                Add(root, S("Oil", m["oil"], Color.white, Color.white, 6, .3f, .5f, .2f, .6f, .03f, .06f, .9f,
                    ParticleSystemShapeType.Sphere, radius: .12f, alpha: .9f, driftY: .5f));
                Add(root, S("Steam", m["smoke_puff"], Color.white, new Color(1f, .92f, .8f), 3, .55f, .9f, .08f, .25f, .12f, .2f, -.02f,
                    ParticleSystemShapeType.Sphere, radius: .1f, billow: true, noise: true, alpha: .28f, driftY: .06f));
            });
            list.Add(new Entry("pan_place", panPlace));

            var panDone = Prefab(EventDir, "pan_done", root =>
            {
                Add(root, S("Steam", m["smoke_puff"], Color.white, new Color(1f, .93f, .82f), 7, .7f, 1.1f, .08f, .3f, .15f, .28f, -.02f,
                    ParticleSystemShapeType.Sphere, radius: .14f, billow: true, noise: true, alpha: .3f, driftY: .08f));
                Add(root, S("Oil", m["oil"], Color.white, Color.white, 5, .35f, .6f, .2f, .7f, .04f, .08f, .8f,
                    ParticleSystemShapeType.Sphere, radius: .12f, alpha: .9f, driftY: .8f, burstTime: .02f));
            });
            list.Add(new Entry("pan_done", panDone));

            var bunPop = Prefab(EventDir, "bun_pop", root =>
            {
                Add(root, S("Steam", m["smoke_puff"], Color.white, new Color(1f, .92f, .78f), 7, .7f, 1.2f, .08f, .3f, .16f, .3f, -.02f,
                    ParticleSystemShapeType.Sphere, radius: .12f, billow: true, noise: true, alpha: .3f, driftY: .1f));
                Add(root, S("Crumbs", m["bun_crumb"], new Color(.97f, .90f, .76f), new Color(.70f, .44f, .24f), 5, .35f, .65f, .8f, 1.8f, .05f, .1f, .8f,
                    ParticleSystemShapeType.Sphere, radius: .1f, spin: true));
            });
            list.Add(new Entry("bun_pop", bunPop));

            var ovenDoor = Prefab(EventDir, "oven_door", root =>
            {
                Add(root, S("Heat", m["heat_wave"], new Color(1f, .82f, .55f), new Color(1f, .92f, .72f), 5, .7f, 1.1f, .08f, .25f, .2f, .35f, -.02f, ParticleSystemShapeType.Sphere, radius: .12f, billow: true, noise: true, alpha: .2f, driftY: .1f));
                Add(root, S("Steam", m["smoke_puff"], warmWhite, warmGray, 3, .6f, 1f, .06f, .2f, .14f, .24f, -.02f, ParticleSystemShapeType.Sphere, radius: .1f, billow: true, noise: true, alpha: .22f, driftY: .08f));
            });
            list.Add(new Entry("oven_door", ovenDoor));

            var plate = Prefab(EventDir, "plate", root =>
            {
                Add(root, S("Sparkle", m["star"], cream, gold, 7, .35f, .6f, .5f, 1.4f, .03f, .08f, -.06f, ParticleSystemShapeType.Sphere, radius: .08f, spin: true, alpha: .95f));
                Add(root, S("Crumbs", m["crumb"], cream, gold, 3, .25f, .45f, .5f, 1.2f, .025f, .05f, .2f, ParticleSystemShapeType.Sphere, radius: .08f, spin: true));
            });
            list.Add(new Entry("plate", plate));

            var dash = Prefab(EventDir, "dash", root =>
            {
                Add(root, S("Dust", m["dust"], cream, new Color(1f, .98f, .88f), 8, .3f, .5f, 1.5f, 3f, .06f, .13f, .05f, ParticleSystemShapeType.Cone, angle: 55f, radius: .1f, billow: true, alpha: .55f));
            });
            list.Add(new Entry("dash", dash));

            var knock = Prefab(EventDir, "dash_knock", root =>
            {
                Add(root, S("Impact", m["ring"], warmWhite, new Color(1f, .78f, .5f), 1, .22f, .28f, 0f, .05f, .25f, .35f, 0f, ParticleSystemShapeType.Sphere, radius: .02f, alpha: .8f));
                Add(root, S("Puff", m["dust"], cream, warmWhite, 4, .25f, .45f, .6f, 1.4f, .08f, .16f, -.02f, ParticleSystemShapeType.Sphere, radius: .08f, billow: true, alpha: .45f));
            });
            list.Add(new Entry("dash_knock", knock));

            var settle = Prefab(EventDir, "settle", root =>
            {
                Add(root, S("Sparkle", m["star"], Color.white, Color.white, 8, .35f, .6f, .4f, 1.2f, .04f, .09f, -.05f, ParticleSystemShapeType.Sphere, radius: .08f, spin: true, alpha: .95f));
                Add(root, S("Bits", m["soft_dot"], Color.white, Color.white, 3, .25f, .45f, .4f, .9f, .03f, .06f, -.02f, ParticleSystemShapeType.Sphere, radius: .07f, alpha: .7f));
            });
            list.Add(new Entry("settle_bun", settle));
            list.Add(new Entry("settle_patty", settle));
            list.Add(new Entry("settle_cheese", settle));
            list.Add(new Entry("settle_tomato", settle));
        }

        static GameObject BuildPanSmoke(Dictionary<string, Material> m)
        {
            var white = new Color(1f, .98f, .93f);
            var pale = new Color(1f, .93f, .82f);
            return Prefab(CookingDir, "pan_smoke", root =>
            {
                Add(root, S("Smoke", m["smoke_puff"], white, pale, 0, 1.3f, 1.9f, .02f, .08f, .18f, .32f, -.02f,
                    ParticleSystemShapeType.Sphere, radius: .12f, billow: true, noise: true, alpha: .26f, driftY: .07f, loop: true, rate: 8f));
                Add(root, S("Oil", m["oil"], Color.white, Color.white, 0, .45f, .75f, .1f, .3f, .04f, .08f, .8f,
                    ParticleSystemShapeType.Sphere, radius: .12f, alpha: .9f, driftY: .95f, loop: true, rate: 2.2f));
            });
        }

        static GameObject BuildOvenHeat(Dictionary<string, Material> m)
        {
            return Prefab(CookingDir, "oven_heat", root =>
            {
                Add(root, S("Heat", m["heat_wave"], new Color(1f, .82f, .56f), new Color(1f, .93f, .74f), 0, 1.2f, 1.8f, .02f, .08f, .2f, .35f, -.01f,
                    ParticleSystemShapeType.Box, box: new Vector3(.36f, .16f, .3f), billow: true, noise: true, alpha: .17f, driftY: .1f, loop: true, rate: 7f));
            });
        }
    }
}
