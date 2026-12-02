using UnityEngine;
using UnityEngine.Rendering;

namespace KitchenRumble.Pvp
{
    // Scene object "sink". Water comes out of the child named 水龙头, and only while a tomato is washing.
    public sealed partial class KitchenSink : MonoBehaviour
    {
        Transform faucet;
        Transform basin;
        float hoverHeight;
        ParticleSystem water;
        MeshRenderer surface;
        MaterialPropertyBlock surfaceProperties;
        bool running;

        public Bounds Box { get; private set; }

        public Vector3 BowlPoint => (basin != null ? basin : transform).position;

        public Vector3 BasinPoint
        {
            get
            {
                float t = Time.time;
                float bob = Mathf.Sin(t * 1.55f) * 0.055f + Mathf.Sin(t * 0.7f) * 0.028f;
                if (surface != null) return surface.bounds.center + Vector3.up * (.018f + (Frozen ? 0 : bob * .45f));
                return BowlPoint + Vector3.up * (hoverHeight + bob);
            }
        }

        public Quaternion TomatoSpin => Quaternion.Euler(0f, Frozen ? 0f : Time.time * 110f, 0f);

        public Vector3 Front
        {
            get
            {
                Vector3 forward = transform.forward;
                forward.y = 0f;
                return forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
            }
        }

        public void Bind()
        {
            Bounds box = MeshBox();
            Box = box;
            FindBasin();
            faucet = FindFaucet(box);
            var waterPlane = transform.Find("Basin water");
            if (waterPlane != null) surface = waterPlane.GetComponent<MeshRenderer>();
            if (water == null) water = BuildWater();
            SetRunning(false);
        }

        public void SetRunning(bool on)
        {
            on &= !Frozen;
            if (water == null || running == on) return;
            running = on;
            if (surface != null)
            {
                // Project the spout onto the actual water plane. Its local XY axes span the bowl.
                var plane = new Plane(surface.transform.forward, surface.transform.position);
                var stream = new Ray(faucet.position, faucet.forward);
                var impact = plane.Raycast(stream, out float distance) ? stream.GetPoint(distance) : plane.ClosestPointOnPlane(stream.origin);
                Vector3 local = surface.transform.InverseTransformPoint(impact);
                if (surfaceProperties == null) surfaceProperties = new MaterialPropertyBlock();
                surfaceProperties.SetVector("_Tap", new Vector4(local.x, local.y, 0, 0));
                surfaceProperties.SetFloat("_Washing", on ? 1f : 0f);
                surface.SetPropertyBlock(surfaceProperties);
            }
            var emission = water.emission;
            emission.enabled = on;
            if (on)
            {
                if (!water.isPlaying) water.Play();
            }
            else water.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void FindBasin()
        {
            basin = null;
            foreach (var child in GetComponentsInChildren<Transform>(true))
            {
                if (child != transform && child.name == "盆") { basin = child; break; }
            }
            if (basin == null)
            {
                hoverHeight = 0.35f;
                Debug.LogError("[PVP] sink 上没有叫盆的子物体");
                return;
            }
            float top = 0f;
            bool any = false;
            foreach (var renderer in basin.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || renderer is ParticleSystemRenderer) continue;
                top = Mathf.Max(top, renderer.bounds.max.y - basin.position.y);
                any = true;
            }
            hoverHeight = (any ? top : 0.12f) + 0.18f;
        }

        Transform FindFaucet(Bounds box)
        {
            foreach (var child in GetComponentsInChildren<Transform>(true))
            {
                if (child == transform) continue;
                if (child.name == "水龙头" || child.name == "faucet" || child.name == "tap" || child.name == "spout") return child;
            }
            var made = new GameObject("水龙头");
            made.transform.SetParent(transform, false);
            made.transform.position = new Vector3(box.center.x, box.max.y, box.center.z);
            made.transform.rotation = Quaternion.LookRotation(Vector3.down, transform.forward);
            Debug.Log("[PVP] sink 上没有水龙头，水先从槽顶往下喷。把子物体「水龙头」的正前方对准盆里即可。");
            return made.transform;
        }

        Bounds MeshBox()
        {
            // The authored sink also parents the adjacent counters, fridge and wall cabinets.
            if (TryGetComponent<MeshRenderer>(out var housing)) return housing.bounds;
            Bounds box = default;
            bool any = false;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || renderer is ParticleSystemRenderer) continue;
                if (!any) { box = renderer.bounds; any = true; }
                else box.Encapsulate(renderer.bounds);
            }
            if (!any) box = new Bounds(transform.position + Vector3.up * 0.4f, Vector3.one);
            return box;
        }

        ParticleSystem BuildWater()
        {
            var obj = new GameObject("Sink water");
            obj.transform.SetParent(faucet, false);
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            var system = obj.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.45f;
            main.startSpeed = 1.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = Color.white;
            main.maxParticles = 80;
            main.gravityModifier = 1.1f;
            var emission = system.emission;
            emission.enabled = false;
            emission.rateOverTime = 46f;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7f;
            shape.radius = 0.01f;
            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.82f, 0.94f, 1f), 0f),
                    new GradientColorKey(new Color(0.35f, 0.72f, 0.95f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.08f),
                    new GradientAlphaKey(0f, 1f)
                });
            color.color = gradient;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var material = DropMaterial();
            if (material != null) renderer.material = material;
            return system;
        }

        static Material DropMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogWarning("[PVP] 水槽粒子着色器缺失");
                return null;
            }
            var material = new Material(shader);
            var texture = DropTexture();
            material.mainTexture = texture;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = 3000;
            return material;
        }

        static Texture2D DropTexture()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float radius = size * 0.42f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, distance <= radius ? 1f : 0f);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
