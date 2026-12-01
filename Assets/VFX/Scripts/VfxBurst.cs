using UnityEngine;

namespace KitchenRumble.Vfx
{
    /// <summary>
    /// Shared playback/tuning for a particle prefab. The ParticleSystem modules hold
    /// the art parameters; this component caches their base values and applies a
    /// per-play intensity and optional tint without permanently editing the prefab.
    /// </summary>
    public sealed class VfxBurst : MonoBehaviour
    {
        ParticleSystem[] systems;
        ParticleSystem.Burst[][] baseBursts;
        ParticleSystem.MinMaxGradient[] baseColors;
        bool cached;

        public float Life { get; private set; }
        public int SystemCount { get { Cache(); return systems != null ? systems.Length : 0; } }

        void Awake() { Cache(); }

        public void Cache()
        {
            if (cached) return;
            cached = true;
            systems = GetComponentsInChildren<ParticleSystem>(true);
            baseBursts = new ParticleSystem.Burst[systems.Length][];
            baseColors = new ParticleSystem.MinMaxGradient[systems.Length];
            Life = 0f;
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null) continue;
                var main = ps.main;
                if (!main.loop)
                    Life = Mathf.Max(Life, main.duration + main.startLifetime.constantMax);
                var emission = ps.emission;
                int count = emission.burstCount;
                var bursts = new ParticleSystem.Burst[count];
                if (count > 0) emission.GetBursts(bursts);
                baseBursts[i] = bursts;
                baseColors[i] = main.startColor;
            }
        }

        /// <summary>intensity 0.6-1.6; a finisher uses about 1.35. Tint is optional.</summary>
        public void Play(float intensity = 1f, Color? tint = null, float speedScale = 1f, float gravityScale = 1f)
        {
            Cache();
            float scale = Mathf.Clamp(intensity, .6f, 1.6f);
            const float sizeScale = .5f;
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null) continue;
                var main = ps.main;
                main.startSizeMultiplier = scale * sizeScale;
                main.startSpeedMultiplier = scale * speedScale;
                main.gravityModifierMultiplier = gravityScale;
                if (tint.HasValue) main.startColor = new ParticleSystem.MinMaxGradient(tint.Value);
                else main.startColor = baseColors[i];

                var baseSet = baseBursts[i];
                if (baseSet != null && baseSet.Length > 0)
                {
                    var bursts = new ParticleSystem.Burst[baseSet.Length];
                    for (int j = 0; j < baseSet.Length; j++)
                    {
                        var b = baseSet[j];
                        int amount = Mathf.Clamp(Mathf.RoundToInt(b.count.constantMax * scale), 1, 180);
                        bursts[j] = new ParticleSystem.Burst(b.time, (short)amount);
                    }
                    ps.emission.SetBursts(bursts);
                }
                ps.Clear(true);
                ps.Play(true);
            }
        }

        public void StopEmitting()
        {
            Cache();
            for (int i = 0; i < systems.Length; i++)
                if (systems[i] != null) systems[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        public bool AllDead()
        {
            Cache();
            for (int i = 0; i < systems.Length; i++)
                if (systems[i] != null && systems[i].IsAlive(true)) return false;
            return true;
        }
    }
}
