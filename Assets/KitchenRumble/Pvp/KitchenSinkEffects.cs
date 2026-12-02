using UnityEngine;
using UnityEngine.Rendering;

namespace KitchenRumble.Pvp
{
    public sealed partial class KitchenSink
    {
        public bool Frozen { get; private set; }
        GameObject frost;
        Material openWater, basinIce, rimIce, splashMaterial;
        ParticleSystem entryDrops;
        AudioSource entrySound;

        public void SetFrozen(bool on)
        {
            if (on == Frozen) return;
            Frozen = on;
            if (surface == null) return;
            if (on)
            {
                SetRunning(false);
                if (basinIce == null) BuildSinkIce();
            }
            surface.sharedMaterial = on ? basinIce : openWater;
            if (frost != null) frost.SetActive(on);
        }

        void BuildSinkIce()
        {
            openWater = surface.sharedMaterial;
            var shader = Resources.Load<Shader>("KitchenEventSurface");
            basinIce = new Material(shader);
            basinIce.SetFloat("_Basin", 1f);
            rimIce = new Material(shader);
            rimIce.SetFloat("_MinY", surface.bounds.center.y - .04f);
            var parts = transform.GetComponentsInChildren<MeshFilter>();
            frost = new GameObject("Frosted basin and tap");
            frost.transform.SetParent(transform, false);
            foreach (var part in parts)
            {
                if (part.sharedMesh == null || part.transform == surface.transform ||
                    !part.TryGetComponent<MeshRenderer>(out var source) || !source.enabled ||
                    source.bounds.max.y < surface.bounds.center.y) continue;
                var shell = new GameObject("Frost on " + part.name, typeof(MeshFilter), typeof(MeshRenderer));
                shell.transform.SetParent(part.transform, false);
                shell.transform.SetParent(frost.transform, true);
                shell.GetComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                var renderer = shell.GetComponent<MeshRenderer>();
                var materials = new Material[part.sharedMesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++) materials[i] = rimIce;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // Samples the bottom of the object against the rounded footprint, not the counter's bounds.
        public bool InWater(Vector3 bottom, bool wasWet, out Vector3 impact)
        {
            impact = bottom;
            if (!AboveWater(bottom, out float waterY)) return false;
            float height = bottom.y - waterY;
            if (height > (wasWet ? .12f : .035f) || height < -transform.TransformVector(Vector3.up * .21f).magnitude) return false;
            impact.y = waterY;
            return true;
        }

        public bool AboveWater(Vector3 point, out float waterY)
        {
            waterY = surface != null ? surface.bounds.center.y : 0f;
            if (surface == null) return false;
            point.y = waterY;
            var p = surface.transform.InverseTransformPoint(point);
            var q = new Vector2(Mathf.Abs(p.x * 1.42f) - .52f, Mathf.Abs(p.y * .82f) - .22f);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) < .19f;
        }

        public void Splash(Vector3 impact, bool player)
        {
            if (surface == null || Frozen) return;
            if (entryDrops == null) BuildSplash();
            var local = surface.transform.InverseTransformPoint(impact);
            if (surfaceProperties == null) surfaceProperties = new MaterialPropertyBlock();
            surfaceProperties.SetVector("_Splash",new Vector4(local.x,local.y,Time.timeSinceLevelLoad,player ? .9f : .6f));
            surface.SetPropertyBlock(surfaceProperties);
            var burst = new ParticleSystem.EmitParams();
            int count = player ? 22 : 12;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Random.value) * 2 * Mathf.PI / count;
                var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                burst.position = impact + radial*Random.Range(.04f, player ? .19f : .10f) + Vector3.up*.035f;
                burst.velocity = radial * Random.Range(.65f, player ? 2.15f : 1.40f)
                    + Vector3.up * Random.Range(1.05f, player ? 2.6f : 1.85f);
                burst.startSize = Random.Range(.028f, player ? .085f : .058f);
                burst.startLifetime = Random.Range(.17f, .37f);
                burst.startColor = Color.Lerp(new Color(.27f,.77f,.97f), new Color(.90f,.99f,1), Random.value);
                entryDrops.Emit(burst, 1);
            }
            if (entrySound.clip != null)
            {
                entrySound.pitch = player ? .89f : 1.13f;
                entrySound.PlayOneShot(entrySound.clip, player ? .82f : .53f);
            }
        }

        void BuildSplash()
        {
            var emitter = new GameObject("Sink entry splash");
            emitter.transform.SetParent(transform, false);
            emitter.transform.position = surface.bounds.center;
            entryDrops = emitter.AddComponent<ParticleSystem>();
            entryDrops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = entryDrops.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.gravityModifier = 1f;
            main.maxParticles = 110;
            var emission = entryDrops.emission; emission.enabled = false;
            var shape = entryDrops.shape; shape.enabled = false;
            var renderer = entryDrops.GetComponent<ParticleSystemRenderer>();
            splashMaterial = new Material(Resources.Load<Shader>("KitchenEventParticle"));
            splashMaterial.SetFloat("_Shape", 4);
            renderer.sharedMaterial = splashMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1f;
            renderer.velocityScale = .035f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            entrySound = emitter.AddComponent<AudioSource>();
            entrySound.playOnAwake = false;
            entrySound.spatialBlend = .82f; entrySound.minDistance = 2f; entrySound.maxDistance = 16f;
            entrySound.rolloffMode = AudioRolloffMode.Linear; entrySound.dopplerLevel = 0;
            entrySound.clip = Resources.Load<AudioClip>("SinkSplash");
        }

        void OnDestroy()
        {
            if (splashMaterial != null) Destroy(splashMaterial);
            if (basinIce != null) Destroy(basinIce);
            if (rimIce != null) Destroy(rimIce);
            if (water != null)
            {
                var mat = water.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                if (mat != null) { if (mat.mainTexture != null) Destroy(mat.mainTexture); Destroy(mat); }
            }
        }
    }
}
