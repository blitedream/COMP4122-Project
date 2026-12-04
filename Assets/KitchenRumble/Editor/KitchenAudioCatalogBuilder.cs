using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using KitchenRumble.Pvp;

namespace KitchenRumble.Editor
{
    /// <summary>Builds Resources/PvpAudioCatalog.asset from Assets/Audio/SFX.</summary>
    public static class KitchenAudioCatalogBuilder
    {
        const string CatalogPath = "Assets/KitchenRumble/Pvp/Resources/PvpAudioCatalog.asset";
        const string MusicPath = "Assets/Audio/Music/lobby_bumbly_march.wav";

        [MenuItem("Meat Your Maker/Rebuild Audio Catalog")]
        public static void Build()
        {
            var keys = new List<string>();
            var clips = new List<AudioClip>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/SFX" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                keys.Add(clip.name);
                clips.Add(clip);
            }
            var order = new int[keys.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => string.CompareOrdinal(keys[a], keys[b]));

            var catalog = AssetDatabase.LoadAssetAtPath<PvpAudioCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<PvpAudioCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.clips = new AudioClip[clips.Count];
            catalog.keys = new string[keys.Count];
            for (int i = 0; i < order.Length; i++)
            {
                catalog.clips[i] = clips[order[i]];
                catalog.keys[i] = keys[order[i]];
            }
            catalog.lobbyMusic = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AUDIO] catalog " + CatalogPath + " clips=" + catalog.clips.Length + " music=" + (catalog.lobbyMusic != null ? catalog.lobbyMusic.name : "MISSING"));
            foreach (var key in catalog.keys) Debug.Log("[AUDIO] clip " + key);
        }

        public static void BuildFromCommandLine()
        {
            Build();
        }

        [MenuItem("Meat Your Maker/Reprocess Audio Folder")]
        public static void Reprocess()
        {
            AssetDatabase.ImportAsset("Assets/Audio", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            Build();
        }
    }

    /// <summary>One-time setup so a freshly pulled project has its catalog without a manual menu click.</summary>
    [InitializeOnLoad]
    public static class KitchenAudioAutoSetup
    {
        const string Marker = "Temp/kitchen_audio_setup_foley_v4";

        static KitchenAudioAutoSetup()
        {
            EditorApplication.update += Run;
        }

        static void Run()
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                if (System.IO.File.Exists(Marker)) { EditorApplication.update -= Run; return; }
                if (!System.IO.File.Exists("Assets/Audio/SFX/knife_hit_1.wav")) return;
                EditorApplication.update -= Run;
                KitchenAudioCatalogBuilder.Reprocess();
                System.IO.Directory.CreateDirectory("Temp");
                System.IO.File.WriteAllText(Marker, System.DateTime.Now.ToString("o"));
                Debug.Log("[AUDIO] automatic audio setup complete");
            }
            catch (System.Exception error)
            {
                Debug.LogError("[AUDIO] automatic audio setup failed: " + error);
            }
        }
    }

    /// <summary>Import rules: mono PCM one-shots, 48 kHz, streaming PCM lobby loop.</summary>
    public sealed class KitchenAudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            string path = assetPath.Replace('\\', '/');
            bool sfx = path.StartsWith("Assets/Audio/SFX/", StringComparison.OrdinalIgnoreCase);
            bool music = path.StartsWith("Assets/Audio/Music/", StringComparison.OrdinalIgnoreCase);
            if (!sfx && !music) return;
            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            settings.sampleRateOverride = 48000;
            if (music)
            {
                importer.forceToMono = false;
                importer.loadInBackground = true;
                settings.preloadAudioData = false;
                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                settings.quality = 1f;
            }
            else
            {
                importer.forceToMono = true;
                importer.loadInBackground = false;
                settings.preloadAudioData = true;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                settings.quality = 1f;
            }
            importer.defaultSampleSettings = settings;
            importer.ambisonic = false;
        }
    }
}