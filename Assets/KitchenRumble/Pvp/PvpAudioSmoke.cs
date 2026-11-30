using System;
using System.Collections.Generic;
using UnityEngine;

namespace KitchenRumble.Pvp
{
    /// <summary>Audio checks for batch builds and for the in-editor playtest marker.</summary>
    public sealed partial class PvpGame
    {
        static string ProjectRoot => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
        public static string PlayTestRequest => System.IO.Path.Combine(ProjectRoot, "Temp", "kitchen_audio_playtest_request");
        public static string PlayTestResult => System.IO.Path.Combine(ProjectRoot, "Temp", "kitchen_audio_playtest_result.txt");

        public static bool EditorPlaytest => Application.isEditor && System.IO.File.Exists(PlayTestRequest);
        public static string EditorPlaytestMode => EditorPlaytest ? System.IO.File.ReadAllText(PlayTestRequest).Trim() : "";
        public static bool EditorMatchRequested => EditorPlaytestMode == "match";
        public static bool EditorSoloRequested => EditorPlaytestMode == "solo";

        static readonly string[] AudioEventKeys =
        {
            "knife_hit_bun", "knife_hit_patty", "knife_hit_cheese", "knife_hit_tomato",
            "pickup", "pan_place", "oven_done", "oven_close", "oven_open",
            "bun_pop", "plate_place", "layer_lit", "dash_launch", "result_1_bun", "result_2_patty",
            "result_3_cheese", "result_4_tomato", "win", "ui_start"
        };

        readonly bool audioSmoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-pvpAudioSmoke") >= 0 || EditorPlaytest;
        readonly bool audioMatchSmoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-pvpMatchSmoke") >= 0 || EditorMatchRequested;
        readonly bool audioSolo = Array.IndexOf(Environment.GetCommandLineArgs(), "-pvpSolo") >= 0 || EditorSoloRequested;
        readonly Dictionary<string, int> audioEventCounts = new Dictionary<string, int>();
        readonly HashSet<string> audioSelfPlayed = new HashSet<string>();
        readonly List<string> audioTimeline = new List<string>();
        bool audioSmokeHooked, audioSmokeLobbyDone, audioSmokeLobbyFade, audioSmokeMatchLogged, audioSmokeMusicChecked, audioSmokeDone;
        bool audioInitialOk, audioInitialChecked, audioMusicStopped;
        bool audioSawPanCook, audioSawOvenCook, audioFixtureHitsDone;
        bool audioRevisionOk;
        int audioListeners;
        float audioSmokeStart, audioSmokeSelfNext, audioSmokeFadeAt, audioSmokeMatchAt, audioWinAt;
        int audioSmokeSelfIndex;
        int audioFixtureStage;
        float audioFixtureAt;
        int audioFixtureFood;
        readonly long[] audioFixtureTurns = new long[4];
        long audioFixtureJumpStart;
        int audioFixtureJumpCount0, audioFixtureLandCount0;
        string audioFixtureLandGroup;
        bool audioFixtureJumpSeen, audioFixtureDropped;
        float audioFixtureJumpSeenAt;
        string audioFixtureLog = "not run";

        void AudioSmokeInit()
        {
            if (!audioSmoke) return;
            KitchenAudio.Verbose = true;
            KitchenAudio.Played += AudioSmokeOnPlayed;
            audioSmokeStart = Time.unscaledTime;
            audioSmokeSelfNext = audioSmokeStart + 1.6f;
            Debug.Log("[AUDIO] SMOKE start mode=" + (audioMatchSmoke ? "match" : audioSolo ? "solo" : "lobby") + " args=" + string.Join(" ", Environment.GetCommandLineArgs()));
        }

        void AudioSmokeOnPlayed(string key)
        {
            if (string.IsNullOrEmpty(key) || audioSmokeDone) return;
            if (audioSmokeLobbyDone) return;
            audioSelfPlayed.Add(key);
            if (key.StartsWith("result_", StringComparison.Ordinal) || key == "win" || key == "ui_start")
                audioTimeline.Add(Time.unscaledTime.ToString("F2") + ":" + key);
            string group = PvpAudioCatalog.BaseKey(key);
            if (audioEventCounts.TryGetValue(group, out int count)) audioEventCounts[group] = count + 1;
            else audioEventCounts[group] = 1;
        }

        void AudioSmokeTick()
        {
            if (!audioSmoke || audioSmokeDone) return;
            if (KitchenAudio.Instance == null) return;
            float now = Time.unscaledTime;

            if (!audioSmokeHooked)
            {
                audioSmokeHooked = true;
                audioSmokeStart = now;
                Debug.Log("[AUDIO] SMOKE catalog=" + KitchenAudio.Instance.CatalogCount
                    + " music=" + KitchenAudio.Instance.MusicClipName
                    + " musicLen=" + KitchenAudio.Instance.MusicClipLength.ToString("F2")
                    + " chargeClip=" + KitchenAudio.Instance.ChargeClipName);
            }

            // Give the audio system a frame or two before judging the music fade-in.
            if (!audioInitialChecked && now > audioSmokeStart + 1.0f)
            {
                audioInitialChecked = true;
                audioListeners = 0;
                foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (listener != null && listener.enabled) audioListeners++;
                bool musicOk = KitchenAudio.Instance.MusicPlaying && KitchenAudio.Instance.MusicLevel > .02f;
                audioInitialOk = KitchenAudio.Instance.CatalogCount >= 30 && musicOk && audioListeners == 1;
                Debug.Log("[AUDIO] SMOKE check playing=" + musicOk + " level=" + KitchenAudio.Instance.MusicLevel.ToString("F3")
                    + " listeners=" + audioListeners + " initialOk=" + audioInitialOk);
                if (KitchenAudio.Instance.CatalogCount < 30) Debug.LogError("[AUDIO] SMOKE FAIL catalog too small");
                if (!musicOk && !audioMatchSmoke && !audioSolo) Debug.LogError("[AUDIO] SMOKE FAIL lobby music not playing");
                if (audioListeners != 1) Debug.LogError("[AUDIO] SMOKE FAIL listener count " + audioListeners);
            }

            if (!audioMatchSmoke && !audioSolo && !audioSmokeLobbyDone && !PvpSession.Instance.Manager.IsListening)
            {
                // Play every clip once from the lobby and confirm the engine starts voices.
                if (now >= audioSmokeSelfNext && audioSmokeSelfIndex < KitchenAudio.Instance.AllKeys.Length)
                {
                    string key = KitchenAudio.Instance.AllKeys[audioSmokeSelfIndex];
                    KitchenAudio.Play(key, null, .5f);
                    audioSmokeSelfIndex++;
                    audioSmokeSelfNext = now + .12f;
                }
                if (audioSmokeSelfIndex >= KitchenAudio.Instance.AllKeys.Length && !audioSmokeLobbyFade && now > audioSmokeSelfNext + .5f)
                {
                    audioSmokeLobbyFade = true;
                    audioSmokeFadeAt = now;
                    bool all = audioSelfPlayed.Count >= KitchenAudio.Instance.AllKeys.Length;
                    Debug.Log("[AUDIO] SMOKE self-play " + audioSelfPlayed.Count + "/" + KitchenAudio.Instance.AllKeys.Length
                        + " all=" + all + " activeVoices=" + KitchenAudio.Instance.ActiveVoices);
                    if (!all) Debug.LogError("[AUDIO] SMOKE FAIL not every clip started");
                    KitchenAudio.Instance.FadeMusicOut();
                }
                if (audioSmokeLobbyFade && now > audioSmokeFadeAt + 1.8f)
                {
                    bool faded = !KitchenAudio.Instance.MusicPlaying && KitchenAudio.Instance.MusicLevel < .01f;
                    Debug.Log("[AUDIO] SMOKE music fade stopped=" + faded + " level=" + KitchenAudio.Instance.MusicLevel.ToString("F4"));
                    if (!faded) Debug.LogError("[AUDIO] SMOKE FAIL lobby music did not fade out");
                    bool ok = audioSelfPlayed.Count >= KitchenAudio.Instance.AllKeys.Length && faded && KitchenAudio.Instance.Ready && audioInitialOk;
                    AudioSmokeFinish(ok, "LOBBY", faded);
                }
            }

            if (audioMatchSmoke || audioSolo)
            {
                if (!session.State.running) return;
                if (!audioSmokeMatchLogged)
                {
                    audioSmokeMatchLogged = true;
                    audioSmokeMatchAt = now;
                    Debug.Log("[AUDIO] SMOKE match running local=" + local + " server=" + net.IsServer);
                }
                if (KitchenAudio.Instance.PanCooking || KitchenAudio.Instance.PanCookingAudible) audioSawPanCook = true;
                if (KitchenAudio.Instance.OvenCooking || KitchenAudio.Instance.OvenCookingAudible) audioSawOvenCook = true;
                if (!audioSmokeMusicChecked && now > audioSmokeMatchAt + 1.7f && !session.State.aborted)
                {
                    audioSmokeMusicChecked = true;
                    bool stopped = !KitchenAudio.Instance.MusicPlaying && KitchenAudio.Instance.MusicLevel < .01f;
                    audioMusicStopped = stopped;
                    Debug.Log("[AUDIO] SMOKE match music stopped=" + stopped + " level=" + KitchenAudio.Instance.MusicLevel.ToString("F4") + " startCue=" + AudioCount("ui_start"));
                    if (!stopped) Debug.LogError("[AUDIO] SMOKE FAIL lobby music still playing in match");
                }

                if (audioMatchSmoke && world != null && world.winner >= 0)
                {
                    if (audioWinAt <= 0f) audioWinAt = now;
                    if (now - audioWinAt > 3.0f)
                    {
                        var missing = MissingEvents();
                        bool loopsClean = !KitchenAudio.Instance.PanCooking && !KitchenAudio.Instance.PanCookingAudible
                            && !KitchenAudio.Instance.OvenCooking && !KitchenAudio.Instance.OvenCookingAudible;
                        bool ok = missing.Count == 0 && audioMusicStopped && audioSawPanCook && audioSawOvenCook && loopsClean;
                        AudioSmokeFinish(ok, "MATCH", audioMusicStopped);
                    }
                }

                if (audioSolo && net.IsServer && bound)
                {
                    AudioFixtureTick(now);
                }
            }
        }

        // Exercises ingredient hits, throw/land, dash-knock and a real jump/landing.
        void AudioFixtureTick(float now)
        {
            if (!audioFixtureHitsDone && now > audioSmokeMatchAt + 1.0f)
            {
                audioFixtureHitsDone = true;
                for (int target = 0; target < 4; target++)
                {
                    int attacker = -1;
                    for (int a = 0; a < 4; a++)
                    {
                        if (a == target) continue;
                        if (session.Rules.CanAttack(a)) { attacker = a; break; }
                    }
                    if (attacker < 0) continue;
                    audioFixtureTurns[attacker] += 100000;
                    session.Rules.CompleteKnifeTurn(attacker, audioFixtureTurns[attacker], new[] { target });
                }
                Debug.Log("[AUDIO] SMOKE fixture ingredient hits queued");
            }

            if (audioFixtureStage == 0 && now > audioSmokeMatchAt + 1.45f)
            {
                for (int i = 1; i < 4; i++)
                {
                    session.Rules.Players[i].stunUntil = Time.timeAsDouble + 15.0;
                    if (motors[i] != null) motors[i].Locked = true;
                }
                session.Rules.Players[0].plate[0] = true;
                audioFixtureStage = 1;
                audioFixtureFood = 9000;
                var food = new FoodState { id = audioFixtureFood, source = 0, holder = 0, ingredient = Ingredient.Cheese, location = Location.Hand };
                session.Rules.Foods[food.id] = food;
                session.Rules.Players[0].held = food.id;
                foodPositions[food.id] = motors[0].transform.position + Vector3.up * .6f;
                audioFixtureAt = now + .35f;
                audioFixtureLog = "ingredient hits queued; hand food added";
                Debug.Log("[AUDIO] SMOKE fixture hand food id=" + food.id);
            }
            else if (audioFixtureStage == 1 && now > audioFixtureAt)
            {
                audioFixtureStage = 2;
                bool thrown = TossHeld(0);
                Debug.Log("[AUDIO] SMOKE fixture throw=" + thrown);
                audioFixtureAt = now + 1.2f;
                audioFixtureLog = "throw=" + thrown;
            }
            else if (audioFixtureStage == 2 && now > audioFixtureAt)
            {
                audioFixtureStage = 3;
                int id = 9001;
                var food = new FoodState { id = id, source = 2, holder = 2, ingredient = Ingredient.Tomato, location = Location.Hand };
                session.Rules.Foods[id] = food;
                session.Rules.Players[2].held = id;
                foodPositions[id] = motors[2].transform.position + Vector3.up * .6f;
                audioFixtureAt = now + .35f;
                Debug.Log("[AUDIO] SMOKE fixture second hand food id=" + id);
            }
            else if (audioFixtureStage == 3 && now > audioFixtureAt)
            {
                audioFixtureStage = 4;
                session.Rules.Players[2].stunUntil = Time.timeAsDouble + 5.0;
                session.Rules.DropHeld(2);
                audioFixtureAt = now + 2.0f;
                audioFixtureLog = "dash knock stun+drop";
                Debug.Log("[AUDIO] SMOKE fixture dash knock stun+drop");
            }
            else if (audioFixtureStage == 4 && now > audioFixtureAt)
            {
                AudioRevisionFixture();
                audioFixtureStage = 5;
                audioFixtureJumpStart = motors[0].JumpSerial;
                audioFixtureJumpCount0 = AudioCount("jump");
                audioFixtureLandGroup = PlayerLandGroup(session.Rules.Players[0].ingredient);
                audioFixtureLandCount0 = AudioCount(audioFixtureLandGroup);
                audioFixtureJumpSeen = false;
                audioFixtureDropped = false;
                audioFixtureAt = now + 2.0f;
                audioFixtureLog = "jumping";
                Debug.Log("[AUDIO] SMOKE fixture jump requested serial=" + audioFixtureJumpStart + " air=" + motors[0].IsAirborne);
            }
            else if (audioFixtureStage == 5)
            {
                if (!audioFixtureJumpSeen && now < audioFixtureAt)
                {
                    if (motors[0].JumpSerial == audioFixtureJumpStart) motors[0].NetworkJump = true;
                    else
                    {
                        audioFixtureJumpSeen = true;
                        audioFixtureJumpSeenAt = now;
                        audioFixtureAt = now + 3.0f;
                        Debug.Log("[AUDIO] SMOKE fixture jump seen serial=" + motors[0].JumpSerial);
                    }
                    return;
                }
                if (!audioFixtureJumpSeen && now >= audioFixtureAt)
                {
                    audioFixtureLog = "jump request timed out";
                    Debug.LogError("[AUDIO] SMOKE fixture jump did not start");
                    AudioSmokeFinish(false, "SOLO FIXTURE", audioMusicStopped);
                    return;
                }
                if (!audioFixtureDropped && now > audioFixtureJumpSeenAt + 1.0f && AudioCount(audioFixtureLandGroup) <= audioFixtureLandCount0)
                {
                    audioFixtureDropped = true;
                    session.Rules.Players[0].stunUntil = 0;
                    if (motors[0] != null) motors[0].Locked = false;
                    motors[0].Respawn(motors[0].transform.position + Vector3.up * 2.2f);
                    audioFixtureAt = now + 5.0f;
                    Debug.Log("[AUDIO] SMOKE fixture landing fallback drop");
                    return;
                }
                if (now < audioFixtureAt) return;
                bool jumped = AudioCount("jump") > audioFixtureJumpCount0;
                bool landed = AudioCount(audioFixtureLandGroup) > audioFixtureLandCount0;
                bool ok = audioRevisionOk && AudioCount("throw") == 0 && AudioCount("food_land_cheese") > 0 && AudioCount("dash_knock") > 0
                    && jumped && landed
                    && AudioCount("knife_hit_bun") > 0 && AudioCount("knife_hit_patty") > 0
                    && AudioCount("knife_hit_cheese") > 0 && AudioCount("knife_hit_tomato") > 0;
                Debug.Log("[AUDIO] SMOKE fixture counts hit(bun/patty/cheese/tomato)="
                    + AudioCount("knife_hit_bun") + "/" + AudioCount("knife_hit_patty") + "/" + AudioCount("knife_hit_cheese") + "/" + AudioCount("knife_hit_tomato")
                    + " throw=" + AudioCount("throw") + " food_land_cheese=" + AudioCount("food_land_cheese") + " dash_knock=" + AudioCount("dash_knock")
                    + " jump=" + AudioCount("jump") + " (new=" + jumped + ") " + audioFixtureLandGroup + "=" + AudioCount(audioFixtureLandGroup) + " (new=" + landed + ")"
                    + " serials jump=" + motors[0].JumpSerial + "/" + audioFixtureJumpStart + " land=" + motors[0].LandSerial
                    + " air=" + motors[0].IsAirborne + " impact=" + motors[0].LastLandImpact.ToString("F1") + " airTime=" + motors[0].LastAirTime.ToString("F2")
                    + " -> " + (ok ? "FIXTURE PASS" : "FIXTURE FAIL"));
                if (!ok) Debug.LogError("[AUDIO] SMOKE FAIL fixture sounds missing");
                audioFixtureLog = "counts recorded";
                AudioSmokeFinish(ok, "SOLO FIXTURE", audioMusicStopped);
            }
        }

        void AudioRevisionFixture()
        {
            double now = AudioNow;
            int beforeDing = AudioCount("oven_done");
            var bun = new FoodState { id = 990001, ingredient = Ingredient.Bun, holder = -1,
                station = 0, location = Location.Oven, readyAt = now + 1 };
            AudioRememberFood(bun, stations[0], now);
            AudioConsumeFood(bun, stations[0], now + 1.1);
            AudioConsumeFood(bun, stations[0], now + 1.2);
            int beforeLand = AudioCount("food_land_patty");
            int beforePan = AudioCount("pan_done");
            Vector3 pan = fryingPan != null ? fryingPan.position : stationSpots[1];
            var patty = new FoodState { id = 990002, ingredient = Ingredient.Patty, holder = -1,
                station = -1, location = Location.Ground, cooked = true };
            AudioRememberFood(patty, pan + Vector3.up * .1f, now);
            var previous = audioFoodLog[patty.id];
            previous.falling = true; previous.vy = -2;
            audioFoodLog[patty.id] = previous;
            AudioConsumeFood(patty, pan + Vector3.up * .1f, now + .05);
            audioRevisionOk = AudioCount("oven_done") == beforeDing + 1
                && AudioCount("food_land_patty") == beforeLand && AudioCount("pan_done") == beforePan;
            Debug.Log("[AUDIO] REVISION oven bell once + cooked pan silent=" + audioRevisionOk);
        }

        List<string> MissingEvents()
        {
            var missing = new List<string>();
            for (int i = 0; i < AudioEventKeys.Length; i++)
                if (!audioEventCounts.ContainsKey(AudioEventKeys[i])) missing.Add(AudioEventKeys[i]);
            return missing;
        }

        int AudioCount(string key) => audioEventCounts.TryGetValue(key, out int value) ? value : 0;

        string AudioSmokeReport(bool ok, string label)
        {
            var missing = MissingEvents();
            var text = new System.Text.StringBuilder();
            text.AppendLine("AUDIO PLAYTEST " + (ok ? "PASS" : "FAIL") + " " + label);
            text.AppendLine("catalog=" + (KitchenAudio.Instance != null ? KitchenAudio.Instance.CatalogCount : 0)
                + " listeners=" + audioListeners
                + " music=" + (KitchenAudio.Instance != null ? KitchenAudio.Instance.MusicClipName : "")
                + " musicStopped=" + audioMusicStopped
                + " initialOk=" + audioInitialOk
                + " selfPlayed=" + audioSelfPlayed.Count);
            text.AppendLine("missing=" + string.Join(",", missing));
            text.AppendLine("fixture=" + audioFixtureLog);
            text.AppendLine("cookPan=" + audioSawPanCook + " cookOven=" + audioSawOvenCook
                + " cookClean=" + (KitchenAudio.Instance == null || (!KitchenAudio.Instance.PanCooking && !KitchenAudio.Instance.PanCookingAudible && !KitchenAudio.Instance.OvenCooking && !KitchenAudio.Instance.OvenCookingAudible)));
            text.AppendLine("timeline=" + string.Join(",", audioTimeline));
            foreach (var pair in audioEventCounts) text.AppendLine("count " + pair.Key + "=" + pair.Value);
            return text.ToString();
        }

        void AudioSmokeFinish(bool ok, string label, bool musicStopped)
        {
            if (audioSmokeDone) return;
            audioSmokeDone = true;
            audioSmokeLobbyDone = true;
            audioMusicStopped = musicStopped;
            bool cookingClean = KitchenAudio.Instance == null || (!KitchenAudio.Instance.PanCooking && !KitchenAudio.Instance.PanCookingAudible
                && !KitchenAudio.Instance.OvenCooking && !KitchenAudio.Instance.OvenCookingAudible);
            ok &= cookingClean;
            string report = AudioSmokeReport(ok, label);
            Debug.Log(report);
            Debug.Log("[AUDIO] SMOKE " + (ok ? "PASS " : "FAIL ") + label);
            if (Application.isEditor)
            {
                try { System.IO.File.WriteAllText(PlayTestResult, report); }
                catch (Exception error) { Debug.LogError("[AUDIO] PLAYTEST could not write result: " + error); }
            }
            else
            {
                Application.Quit(ok ? 0 : 12);
            }
        }

        void AudioSmokeSummary()
        {
            if (!audioSmoke || audioSmokeDone) return;
            var missing = MissingEvents();
            Debug.Log("[AUDIO] SMOKE summary mode=" + (audioMatchSmoke ? "match" : audioSolo ? "solo" : "lobby")
                + " played=" + audioEventCounts.Count + " missing=" + string.Join(",", missing)
                + " fixture=" + audioFixtureLog);
            if (audioMatchSmoke && missing.Count > 0) Debug.LogError("[AUDIO] SMOKE FAIL missing match sounds: " + string.Join(",", missing));
        }

        void OnApplicationQuit()
        {
            AudioSmokeSummary();
        }
    }
}