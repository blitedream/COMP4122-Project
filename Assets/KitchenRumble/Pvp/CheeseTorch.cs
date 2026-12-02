using UnityEngine;
using UnityEngine.Rendering;

namespace KitchenRumble.Pvp
{
    // Scene object "fire". It keeps bobbing. Fire only comes out of the child named 口 while cheese is cooking.
    public sealed class CheeseTorch : MonoBehaviour
    {
        Transform mouth;
        Vector3 origin;
        Quaternion originRotation;
        ParticleSystem flame;
        bool spraying;
        bool posed;
        const float NozzleReach = 0.62f;
        public Vector3 WorkPoint { get; private set; }

        public Vector3 CheesePoint
        {
            get
            {
                Transform nozzle = mouth != null ? mouth : transform;
                float t = Time.time;
                float bob = Mathf.Sin(t * 1.65f) * 0.07f + Mathf.Sin(t * 0.73f) * 0.035f;
                float sway = Mathf.Sin(t * 0.95f) * 0.04f;
                return nozzle.position + nozzle.forward * NozzleReach + Vector3.up * bob + nozzle.right * sway;
            }
        }

        public Vector3 FlameDirection
        {
            get
            {
                Vector3 direction = (mouth != null ? mouth : transform).forward;
                direction.y = 0f;
                return direction.sqrMagnitude < 0.0001f ? Vector3.forward : direction.normalized;
            }
        }

        public void Bind()
        {
            if (!posed)
            {
                origin = transform.localPosition;
                originRotation = transform.localRotation;
                posed = true;
            }
            foreach (var animator in GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            mouth = FindMouth();
            WorkPoint = mouth.position + mouth.forward * NozzleReach;
            if (flame == null) flame = BuildFlame();
            SetSpraying(false);
        }

        public void SetSpraying(bool on)
        {
            if (flame == null || spraying == on) return;
            spraying = on;
            var emission = flame.emission;
            emission.enabled = on;
            if (on)
            {
                if (!flame.isPlaying) flame.Play();
            }
            else flame.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void LateUpdate()
        {
            if (!posed) return;
            float t = Time.time;
            float y = Mathf.Sin(t * 1.15f) * 0.08f + Mathf.Sin(t * 0.62f) * 0.04f;
            transform.localPosition = origin + Vector3.up * y;
            float tilt = Mathf.Sin(t * 0.7f) * 3.5f;
            float roll = Mathf.Sin(t * 0.47f) * 2.5f;
            transform.localRotation = originRotation * Quaternion.Euler(tilt, 0f, roll);
        }

        Transform FindMouth()
        {
            foreach (var child in GetComponentsInChildren<Transform>(true))
                if (child != transform && child.name == "口") return child;
            Debug.LogWarning("[PVP] fire 下面没有叫「口」的子物体");
            return transform;
        }

        ParticleSystem BuildFlame()
        {
            var obj = new GameObject("Torch flame");
            obj.transform.SetParent(mouth, false);
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            var system = obj.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.55f;
            main.startSpeed = 1.7f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.15f);
            main.startColor = Color.white;
            main.maxParticles = 72;
            main.gravityModifier = -0.04f;
            var emission = system.emission;
            emission.enabled = false;
            emission.rateOverTime = 40f;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.012f;
            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.55f), 0f),
                    new GradientColorKey(new Color(1f, 0.42f, 0.08f), 0.45f),
                    new GradientColorKey(new Color(0.75f, 0.12f, 0.05f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.08f),
                    new GradientAlphaKey(0f, 1f)
                });
            color.color = gradient;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.35f));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var material = FlameMaterial();
            if (material != null) renderer.material = material;
            return system;
        }

        static Material FlameMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogWarning("[PVP] 喷灯粒子着色器缺失");
                return null;
            }
            var material = new Material(shader);
            var texture = FlameTexture();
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

        static Texture2D FlameTexture()
        {
            const int size = 24;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.42f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center.x) / (size * 0.34f);
                    float dy = (y - center.y) / (size * 0.46f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = distance <= 1f ? 1f : 0f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
