using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    /// <summary>
    /// Sound playback for the kitchen. One listener follows the active camera;
    /// short one-shots share a capped voice pool, the lobby music fades out when
    /// a match begins, and the dash charge plus pan/oven cooking beds are
    /// state-driven loops.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class KitchenAudio : MonoBehaviour
    {
        public const string CatalogPath = "PvpAudioCatalog";
        const int Voices = 18;
        const int MaxActive = 16;

        public static KitchenAudio Instance { get; private set; }
        public static bool Verbose;

        public float MusicVolume = .2f;
        public float musicFadeIn = 1.6f;
        public float musicFadeOut = 1.1f;
        public float PanCookingVolume = .52f;
        public float OvenCookingVolume = .4f;

        PvpAudioCatalog catalog;
        AudioSource[] voices;
        float[] voiceStarted;
        string[] voiceKeys;
        int nextVoice;
        readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, int> lastVariant = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, int> activeByGroup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        AudioListener listener;
        AudioSource music;
        float musicTarget;
        bool musicStopWhenQuiet;

        AudioSource charge;
        float chargeFade = 1f;
        bool chargeWanted;

        AudioSource panCook, ovenCook;
        bool panCookOn, ovenCookOn;

        struct PendingSound
        {
            public string key;
            public Vector3? at;
            public float volume, jitter, due;
            public bool group;
        }
        readonly List<PendingSound> pendingSounds = new List<PendingSound>();

        Coroutine resultRoutine;
        bool sawMatch;

        public bool Ready => catalog != null && catalog.Count > 0;
        public int CatalogCount => catalog != null ? catalog.Count : 0;
        public string[] AllKeys => catalog != null ? catalog.keys : new string[0];
        public bool HasKey(string key) => catalog != null && catalog.Find(key) != null;
        public string MusicClipName => music != null && music.clip != null ? music.clip.name : "";
        public float MusicClipLength => music != null && music.clip != null ? music.clip.length : 0f;
        public string ChargeClipName => charge != null && charge.clip != null ? charge.clip.name : "";
        public bool MusicPlaying => music != null && music.isPlaying;
        public float MusicLevel => music != null ? music.volume : 0f;
        public int ActiveVoices { get { int n = 0; if (voices != null) for (int i = 0; i < voices.Length; i++) if (voices[i] != null && voices[i].isPlaying) n++; return n; } }
        public bool ChargeActive => charge != null && charge.isPlaying;
        public bool PanCooking => panCookOn;
        public bool OvenCooking => ovenCookOn;
        public bool PanCookingAudible => panCook != null && panCook.isPlaying;
        public bool OvenCookingAudible => ovenCook != null && ovenCook.isPlaying;
        public static event Action<string> Played;
        /// <summary>Fired after each of the four settlement tones, for synchronized VFX.</summary>
        public static event Action<int> ResultLayerPlayed;

        public static KitchenAudio Boot(GameObject host)
        {
            if (Instance != null) return Instance;
            var component = host.GetComponent<KitchenAudio>();
            if (component == null) component = host.AddComponent<KitchenAudio>();
            return component;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            catalog = Resources.Load<PvpAudioCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError("[AUDIO] Missing Resources/" + CatalogPath + ".asset - run Kitchen Rumble/Rebuild Audio Catalog. No sound will play.");
                return;
            }
            BuildVoices();
            BuildMusic();
            BuildCharge();
            BuildCooking();
            ClaimListener();
            if (Verbose) Debug.Log("[AUDIO] catalog loaded clips=" + catalog.Count + " music=" + (catalog.lobbyMusic != null ? catalog.lobbyMusic.name : "MISSING"));
        }

        void BuildVoices()
        {
            var root = new GameObject("SFX Voices");
            root.transform.SetParent(transform, false);
            voices = new AudioSource[Voices];
            voiceStarted = new float[Voices];
            voiceKeys = new string[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Voice " + i);
                go.transform.SetParent(root.transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 1.6f;
                source.maxDistance = 26f;
                source.dopplerLevel = 0f;
                source.volume = 0f;
                voices[i] = source;
            }
        }

        void BuildMusic()
        {
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0f;
            music.volume = 0f;
            music.clip = catalog.lobbyMusic;
            musicTarget = catalog.lobbyMusic != null ? MusicVolume : 0f;
            if (catalog.lobbyMusic == null)
            {
                Debug.LogError("[AUDIO] Lobby music is missing from the catalog.");
                return;
            }
            music.Play();
        }

        void BuildCharge()
        {
            charge = gameObject.AddComponent<AudioSource>();
            charge.playOnAwake = false;
            charge.loop = true;
            charge.spatialBlend = 0f;
            charge.volume = 0f;
            charge.clip = catalog.Find("dash_charge");
            if (charge.clip == null) Debug.LogWarning("[AUDIO] dash_charge clip missing.");
        }

        AudioSource BuildCookingSource(string name, AudioClip clip)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = .85f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 1.4f;
            source.maxDistance = 20f;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            source.clip = clip;
            if (clip == null) Debug.LogWarning("[AUDIO] Missing cooking loop " + name);
            return source;
        }

        void BuildCooking()
        {
            panCook = BuildCookingSource("Pan cooking loop", catalog.Find("pan_cook_loop"));
            ovenCook = BuildCookingSource("Oven cooking loop", catalog.Find("oven_cook_loop"));
        }

        void ClaimListener()
        {
            listener = GetComponent<AudioListener>();
            if (listener == null) listener = gameObject.AddComponent<AudioListener>();
            listener.enabled = true;
            foreach (var other in FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (other != listener) other.enabled = false;
        }

        void LateUpdate()
        {
            FollowCamera();
            TickPending();
            TickMusic(Time.unscaledDeltaTime);
            if (PvpSession.Instance == null || !PvpSession.Instance.State.running) { ChargeStop(); StopCooking(); }
            TickCharge(Time.unscaledDeltaTime);
            TickCooking(Time.unscaledDeltaTime);
            if (sawMatch || PvpSession.Instance == null) return;
            if (PvpSession.Instance.State.running)
            {
                sawMatch = true;
                Play("ui_start", null, .8f);
                FadeMusicOut();
                if (Verbose) Debug.Log("[AUDIO] MATCH START fade music and ui_start");
            }
        }

        void FollowCamera()
        {
            Camera best = null;
            var main = Camera.main;
            if (main != null && main.enabled) best = main;
            if (best == null)
            {
                var cameras = Camera.allCameras;
                for (int i = 0; i < cameras.Length; i++)
                {
                    var cam = cameras[i];
                    if (cam == null || !cam.enabled) continue;
                    if (best == null || cam.depth > best.depth) best = cam;
                }
            }
            if (best == null) return;
            listener.transform.SetPositionAndRotation(best.transform.position, best.transform.rotation);
        }

        public void FadeMusicOut()
        {
            musicTarget = 0f;
            musicStopWhenQuiet = true;
        }

        public void FadeMusicIn()
        {
            if (music == null || catalog == null || catalog.lobbyMusic == null) return;
            if (!music.isPlaying) music.Play();
            musicTarget = MusicVolume;
            musicStopWhenQuiet = false;
        }

        void TickMusic(float dt)
        {
            if (music == null) return;
            float speed = 1f / Mathf.Max(.05f, musicTarget > music.volume ? musicFadeIn : musicFadeOut);
            music.volume = Mathf.MoveTowards(music.volume, musicTarget, speed * dt);
            if (musicStopWhenQuiet && music.volume <= .0005f)
            {
                music.volume = 0f;
                music.Stop();
                musicStopWhenQuiet = false;
            }
        }

        public void UpdateCooking(bool panActive, bool ovenActive, Vector3 panPosition, Vector3 ovenPosition)
        {
            if (panCook != null)
            {
                if (panActive)
                {
                    panCook.transform.position = panPosition;
                    if (!panCookOn)
                    {
                        panCookOn = true;
                        if (panCook.clip != null)
                        {
                            panCook.volume = 0f;
                            if (!panCook.isPlaying) panCook.Play();
                        }
                        if (Verbose) Debug.Log("[AUDIO] cook pan start");
                    }
                }
                else if (panCookOn)
                {
                    panCookOn = false;
                    if (Verbose) Debug.Log("[AUDIO] cook pan stop");
                }
            }
            if (ovenCook != null)
            {
                if (ovenActive)
                {
                    ovenCook.transform.position = ovenPosition;
                    if (!ovenCookOn)
                    {
                        ovenCookOn = true;
                        if (ovenCook.clip != null)
                        {
                            ovenCook.volume = 0f;
                            if (!ovenCook.isPlaying) ovenCook.Play();
                        }
                        if (Verbose) Debug.Log("[AUDIO] cook oven start");
                    }
                }
                else if (ovenCookOn)
                {
                    ovenCookOn = false;
                    if (Verbose) Debug.Log("[AUDIO] cook oven stop");
                }
            }
        }

        public void StopCooking()
        {
            panCookOn = false;
            ovenCookOn = false;
        }

        void TickCooking(float dt)
        {
            TickCookingSource(panCook, panCookOn, PanCookingVolume, dt);
            TickCookingSource(ovenCook, ovenCookOn, OvenCookingVolume, dt);
        }

        static void TickCookingSource(AudioSource source, bool active, float target, float dt)
        {
            if (source == null) return;
            if (active && !source.isPlaying && source.clip != null)
            {
                source.volume = 0f;
                source.Play();
            }
            float speed = dt / (active ? .18f : .22f);
            source.volume = Mathf.MoveTowards(source.volume, active ? target : 0f, speed);
            if (!active && source.isPlaying && source.volume <= .002f)
            {
                source.Stop();
                source.volume = 0f;
            }
        }

        public void ChargeUpdate(float progress)
        {
            if (charge == null || charge.clip == null) return;
            chargeWanted = true;
            if (!charge.isPlaying)
            {
                charge.volume = 0f;
                charge.pitch = .82f;
                charge.Play();
            }
            progress = Mathf.Clamp01(progress);
            charge.pitch = Mathf.Lerp(.82f, 1.38f, progress);
            chargeFade = Mathf.MoveTowards(chargeFade, 1f, Time.unscaledDeltaTime * 12f);
            charge.volume = Mathf.Lerp(.28f, .62f, progress) * chargeFade;
        }

        public void ChargeStop()
        {
            chargeWanted = false;
        }

        void TickCharge(float dt)
        {
            if (charge == null) return;
            if (chargeWanted) return;
            if (!charge.isPlaying) return;
            chargeFade = Mathf.MoveTowards(chargeFade, 0f, dt * 16f);
            charge.volume = charge.volume * chargeFade;
            if (chargeFade <= .01f || charge.volume <= .002f)
            {
                charge.Stop();
                charge.volume = 0f;
                chargeFade = 1f;
            }
        }

        public void PlayResultSequence()
        {
            if (resultRoutine != null) return;
            ChargeStop();
            resultRoutine = StartCoroutine(ResultRoutine());
        }

        IEnumerator ResultRoutine()
        {
            yield return new WaitForSecondsRealtime(.14f);
            string[] layers = { "result_1_bun", "result_2_patty", "result_3_cheese", "result_4_tomato" };
            for (int i = 0; i < layers.Length; i++)
            {
                Play(layers[i], null, .84f + i * .025f);
                ResultLayerPlayed?.Invoke(i);
                yield return new WaitForSecondsRealtime(.17f);
            }
            yield return new WaitForSecondsRealtime(.24f);
            Play("win", null, .95f);
            yield return new WaitForSecondsRealtime(1.7f);
            resultRoutine = null;
        }

        public static void PlayUiClick() { if (Instance != null) Instance.PlayGroupInternal("ui_click", null, .9f, 0f, true); }
        public static void PlayUiReady() { if (Instance != null) Instance.PlayGroupInternal("ui_ready", null, .78f, 0f, true); }
        public static void PlayUiStart() { if (Instance != null) Instance.PlayGroupInternal("ui_start", null, .8f, 0f, true); }

        public static void PlayGroup(string baseKey, Vector3? at = null, float volume = 1f, float pitchJitter = .025f)
        {
            if (Instance == null) return;
            Instance.PlayGroupInternal(baseKey, at, volume, pitchJitter, true);
        }

        public static void Play(string key, Vector3? at = null, float volume = 1f, float pitch = 1f)
        {
            if (Instance == null) return;
            Instance.PlayInternal(key, Instance.catalog != null ? Instance.catalog.Find(key) : null, at, volume, pitch, 0f);
        }

        public static void PlayAfterGroup(string baseKey, Vector3? at, float volume, float pitchJitter, float delay)
        {
            if (Instance == null) return;
            Instance.pendingSounds.Add(new PendingSound
            {
                key = baseKey,
                at = at,
                volume = volume,
                jitter = pitchJitter,
                due = Time.unscaledTime + Mathf.Max(0f, delay),
                group = true
            });
        }

        void TickPending()
        {
            if (pendingSounds.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = pendingSounds.Count - 1; i >= 0; i--)
            {
                var pending = pendingSounds[i];
                if (now < pending.due) continue;
                pendingSounds.RemoveAt(i);
                if (pending.group) PlayGroupInternal(pending.key, pending.at, pending.volume, pending.jitter, true);
                else PlayInternal(pending.key, catalog.Find(pending.key), pending.at, pending.volume, 1f, 0f);
            }
        }

        void PlayGroupInternal(string baseKey, Vector3? at, float volume, float pitchJitter, bool pickVariant)
        {
            if (!Ready) return;
            var clips = catalog.Group(baseKey);
            if (clips == null || clips.Count == 0)
            {
                Debug.LogWarning("[AUDIO] Unknown sound group " + baseKey);
                return;
            }
            int index = 0;
            if (pickVariant && clips.Count > 1)
            {
                lastVariant.TryGetValue(baseKey, out int previous);
                index = UnityEngine.Random.Range(0, clips.Count - 1);
                if (index >= previous) index++;
                lastVariant[baseKey] = index;
            }
            float pitch = pitchJitter > 0f ? 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter) : 1f;
            PlayInternal(baseKey, clips[index], at, volume, pitch, 0f);
        }

        void PlayInternal(string key, AudioClip clip, Vector3? at, float volume, float pitch, float delay)
        {
            if (clip == null || !Ready) return;
            string group = PvpAudioCatalog.BaseKey(key);
            float now = Time.unscaledTime;
            float gap = MinGap(group);
            if (lastPlayed.TryGetValue(group, out float last) && now - last < gap) return;
            if (ActiveVoices >= MaxActive && !Important(group)) return;
            if (ActiveByGroup(group) >= MaxSame(group)) return;
            lastPlayed[group] = now;

            var source = NextVoice();
            source.transform.position = at ?? transform.position;
            source.spatialBlend = at.HasValue ? .82f : 0f;
            source.pitch = Mathf.Clamp(pitch, .7f, 1.5f);
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume) * (ActiveVoices > 11 ? .8f : 1f);
            source.Play();
            int slot = Array.IndexOf(voices, source);
            voiceStarted[slot] = now;
            voiceKeys[slot] = group;
            if (Verbose) Debug.Log("[AUDIO] play " + key + " vol=" + source.volume.ToString("F2") + " pitch=" + source.pitch.ToString("F2") + " at=" + (at.HasValue ? "3d" : "2d"));
            Played?.Invoke(key);
        }

        AudioSource NextVoice()
        {
            for (int i = 0; i < voices.Length; i++)
            {
                int slot = (nextVoice + i) % voices.Length;
                if (!voices[slot].isPlaying)
                {
                    nextVoice = (slot + 1) % voices.Length;
                    return voices[slot];
                }
            }
            int oldest = 0;
            for (int i = 1; i < voices.Length; i++) if (voiceStarted[i] < voiceStarted[oldest]) oldest = i;
            voices[oldest].Stop();
            nextVoice = (oldest + 1) % voices.Length;
            return voices[oldest];
        }

        int ActiveByGroup(string group)
        {
            int n = 0;
            for (int i = 0; i < voices.Length; i++) if (voices[i] != null && voices[i].isPlaying && voiceKeys[i] == group) n++;
            return n;
        }

        static float MinGap(string group)
        {
            if (group.StartsWith("knife_hit", StringComparison.Ordinal)) return .035f;
            if (group.StartsWith("player_land", StringComparison.Ordinal)) return .06f;
            if (group.StartsWith("food_land", StringComparison.Ordinal)) return .07f;
            if (group == "jump") return .05f;
            switch (group)
            {
                case "knife_hit": return .035f;
                case "food_drop": return .07f;
                case "pickup": return .06f;
                case "land": return .07f;
                case "throw": return .08f;
                case "ui_click": return .045f;
                case "layer_lit": return .08f;
                default: return .03f;
            }
        }

        static int MaxSame(string group)
        {
            if (group.StartsWith("knife_hit", StringComparison.Ordinal)) return 4;
            if (group.StartsWith("player_land", StringComparison.Ordinal)) return 3;
            if (group.StartsWith("food_land", StringComparison.Ordinal)) return 3;
            if (group == "jump") return 2;
            switch (group)
            {
                case "knife_hit": return 4;
                case "land": return 3;
                case "pickup": return 3;
                case "food_drop": return 3;
                default: return 2;
            }
        }

        static bool Important(string group)
        {
            return group == "win" || group == "ui_start" || group == "ui_ready" || group == "plate_place"
                || group.StartsWith("result_", StringComparison.Ordinal) || group == "bun_pop" || group == "pan_done"
                || group.StartsWith("player_land", StringComparison.Ordinal) || group == "jump";
        }

        public static void SetVerbose(bool value) { Verbose = value; }

        void OnDestroy()
        {
            pendingSounds.Clear();
            if (panCook != null) panCook.Stop();
            if (ovenCook != null) ovenCook.Stop();
            if (Instance == this) Instance = null;
        }
    }
}
