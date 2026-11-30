using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using KitchenRumble.Pvp;

namespace KitchenRumble.Editor
{
    /// <summary>
    /// Runs the audio checks inside the open Editor or a batch Editor, without a player build.
    /// Trigger: write "lobby", "solo" or "match" to Temp/kitchen_audio_playtest_request.
    /// </summary>
    [InitializeOnLoad]
    public static class KitchenAudioPlayTest
    {
        const string ActiveKey = "KR_AUDIO_PLAYTEST_ACTIVE";
        const string StartKey = "KR_AUDIO_PLAYTEST_START";
        const string ScenePath = "Assets/KitchenRumble/1.unity";

        static KitchenAudioPlayTest()
        {
            EditorApplication.update += Tick;
            EditorApplication.delayCall += StartIfRequested;
        }

        static bool Ready()
        {
            if (AssetDatabase.LoadAssetAtPath<PvpAudioCatalog>("Assets/KitchenRumble/Pvp/Resources/PvpAudioCatalog.asset") == null) return false;
            return AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/knife_hit_1.wav") != null;
        }

        static void StartIfRequested()
        {
            string request = PvpGame.PlayTestRequest;
            if (!File.Exists(request)) return;
            if (SessionState.GetBool(ActiveKey, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!Ready()) return;
            if (Application.isBatchMode && SceneManager.GetActiveScene().name != "1")
                EditorSceneManager.OpenScene(ScenePath);
            string result = PvpGame.PlayTestResult;
            if (File.Exists(result)) File.Delete(result);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetFloat(StartKey, (float)EditorApplication.timeSinceStartup);
            Debug.Log("[AUDIO] PLAYTEST entering play mode for " + File.ReadAllText(request).Trim());
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !File.Exists(PvpGame.PlayTestRequest))
                SessionState.SetBool(ActiveKey, false);
            if (!SessionState.GetBool(ActiveKey, false))
            {
                if (File.Exists(PvpGame.PlayTestRequest) && !EditorApplication.isPlayingOrWillChangePlaymode) StartIfRequested();
                return;
            }
            if (!EditorApplication.isPlaying) return;
            float started = SessionState.GetFloat(StartKey, 0f);
            if (EditorApplication.timeSinceStartup - started > 240f)
            {
                Debug.LogError("[AUDIO] PLAYTEST TIMEOUT");
                SessionState.SetBool(ActiveKey, false);
                if (Application.isBatchMode) EditorApplication.Exit(2);
                else EditorApplication.isPlaying = false;
                return;
            }
            string result = PvpGame.PlayTestResult;
            if (!File.Exists(result)) return;
            string text = File.ReadAllText(result);
            Debug.Log("[AUDIO] PLAYTEST RESULT\n" + text);
            SessionState.SetBool(ActiveKey, false);
            if (File.Exists(PvpGame.PlayTestRequest)) File.Delete(PvpGame.PlayTestRequest);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(text.Contains("PASS") ? 0 : 1);
                return;
            }
            EditorApplication.isPlaying = false;
        }
    }
}
