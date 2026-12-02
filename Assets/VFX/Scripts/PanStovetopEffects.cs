using UnityEngine;
using UnityEngine.Rendering;

namespace KitchenRumble.Vfx
{
    [DisallowMultipleComponent]
    public sealed class PanStovetopEffects : MonoBehaviour
    {
        [SerializeField] Shader oilShader;
        [SerializeField] Material smokeMaterial;

        // The flat interior of the original pan_B mesh is at y=.05 and ends at radius .357.
        const float OilLevel = .053f;
        const float HalfWidth = .35f;
        public Vector3 SurfacePosition => transform.TransformPoint(Vector3.up * OilLevel);

        Material oilMaterial;
        Mesh oilMesh;

        void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (oilShader != null) MakeOilSurface();
            if (smokeMaterial != null) MakeWisps();
        }

        void MakeOilSurface()
        {
            var oil = new GameObject("Pan oil");
            oil.transform.SetParent(transform, false);
            oil.transform.localPosition = Vector3.up * OilLevel;
            oilMaterial = new Material(oilShader) { name = "Hot pan oil" };
            oilMesh = new Mesh
            {
                name = "Oil film",
                vertices = new[]
                {
                    new Vector3(-HalfWidth, 0, -HalfWidth), new Vector3(-HalfWidth, 0, HalfWidth),
                    new Vector3(HalfWidth, 0, HalfWidth), new Vector3(HalfWidth, 0, -HalfWidth)
                },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            oil.AddComponent<MeshFilter>().sharedMesh = oilMesh;
            var renderer = oil.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = oilMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void MakeWisps()
        {
            var emitter = new GameObject("White wisps");
            emitter.SetActive(false);
            emitter.transform.SetParent(transform, false);
            emitter.transform.localPosition = Vector3.up * (OilLevel + .02f);
            var smoke = emitter.AddComponent<ParticleSystem>();
            var main = smoke.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.45f, 2.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(.20f, .34f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startSpeed = 0;
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var emission = smoke.emission;
            emission.rateOverTime = 6f;
            var shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(90, 0, 0);
            shape.radius = .19f;

            var drift = smoke.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(-.09f, .12f);
            drift.y = new ParticleSystem.MinMaxCurve(.60f, .87f);
            drift.z = new ParticleSystem.MinMaxCurve(-.09f, .09f);
            var noise = smoke.noise;
            noise.enabled = true;
            noise.strength = .13f;
            noise.frequency = .6f;
            noise.scrollSpeed = .24f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var size = smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, .70f, 1, 2.15f));
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(new Color(1f, .99f, .96f), 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.62f, .18f), new GradientAlphaKey(.35f, .63f), new GradientAlphaKey(0, 1) });
            var color = smoke.colorOverLifetime;
            color.enabled = true;
            color.color = fade;
            var renderer = smoke.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smokeMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            emitter.SetActive(true);
        }

        void OnDestroy()
        {
            if (oilMesh != null) Destroy(oilMesh);
            if (oilMaterial != null) Destroy(oilMaterial);
        }
    }
}
