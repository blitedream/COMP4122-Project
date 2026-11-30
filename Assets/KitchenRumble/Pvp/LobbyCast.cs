using KitchenRumble;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KitchenRumble.Pvp
{
    public static class LobbyCast
    {
        static Camera lobbyCamera;
        static Camera gameCamera;
        static bool gameListener;
        static GameObject group;
        static LobbyDrift drift;
        static Volume blurVolume;
        static bool lobbyPostProcess;

        public static void Show()
        {
            lobbyCamera = GameObject.Find("大厅相机")?.GetComponent<Camera>();
            gameCamera = Camera.main;
            if (lobbyCamera != null)
            {
                if (gameCamera != null && gameCamera != lobbyCamera)
                {
                    if (KitchenAudio.Instance == null)
                    {
                        var listener = gameCamera.GetComponent<AudioListener>();
                        gameListener = listener != null && listener.enabled;
                        if (listener != null) listener.enabled = false;
                    }
                    gameCamera.enabled = false;
                }
                lobbyCamera.gameObject.SetActive(true);
                lobbyCamera.enabled = true;
                lobbyCamera.depth = 10;
            }
            group = GameObject.Find("大厅人物");
            if (group == null)
            {
                Debug.LogWarning("[PVP] 大厅人物 was not found.");
                return;
            }
            group.SetActive(true);
            for (int i = 0; i < group.transform.childCount; i++)
            {
                var body = group.transform.GetChild(i);
                var board = FindBoard(body);
                if (board == null) continue;
                var shown = board.GetComponent<Renderer>();
                if (shown != null) shown.enabled = false;
                var solid = board.GetComponent<Collider>();
                if (solid != null) solid.enabled = false;
                var face = body.GetComponent<FoodFace>();
                if (face == null) face = body.gameObject.AddComponent<FoodFace>();
                face.enabled = true;
                BoardAxes(body, board, out var normal, out var width, out var height);
                bool bun = body.name.IndexOf("bun", System.StringComparison.OrdinalIgnoreCase) >= 0;
                face.UseBoard(board, normal, width, height, bun);
                face.CycleExpressions(i);
            }
            var host = lobbyCamera != null ? lobbyCamera.gameObject : group;
            drift = host.GetComponent<LobbyDrift>();
            if (drift == null) drift = host.AddComponent<LobbyDrift>();
            drift.Begin(group.transform, lobbyCamera != null ? lobbyCamera.transform : null);
            BlurBackground();
        }

        static void BlurBackground()
        {
            if (lobbyCamera == null || group == null) return;
            var extra = lobbyCamera.GetComponent<UniversalAdditionalCameraData>();
            if (extra == null) extra = lobbyCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            lobbyPostProcess = extra.renderPostProcessing;
            extra.renderPostProcessing = true;
            float distance = 0f;
            int count = 0;
            for (int i = 0; i < group.transform.childCount; i++)
            {
                distance += Vector3.Distance(lobbyCamera.transform.position, group.transform.GetChild(i).position);
                count++;
            }
            if (count > 0) distance /= count;
            var holder = new GameObject("Lobby Blur");
            blurVolume = holder.AddComponent<Volume>();
            blurVolume.isGlobal = true;
            blurVolume.priority = 20;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            blurVolume.profile = profile;
            var depth = profile.Add<DepthOfField>(true);
            depth.mode.Override(DepthOfFieldMode.Gaussian);
            depth.gaussianStart.Override(distance + 0.45f);
            depth.gaussianEnd.Override(distance + 7f);
            depth.gaussianMaxRadius.Override(0.55f);
            depth.highQualitySampling.Override(true);
        }

        static Transform FindBoard(Transform body)
        {
            Transform cube = null;
            foreach (var child in body.GetComponentsInChildren<Transform>(true))
            {
                if (child == body) continue;
                if (child.name == "定位板") return child;
                if (cube == null && child.name == "Cube") cube = child;
            }
            return cube;
        }

        static void BoardAxes(Transform body, Transform board, out Vector3 normal, out Vector3 width, out Vector3 height)
        {
            bool steak = body.name.IndexOf("steak", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (steak)
            {
                normal = Vector3.up;
                width = Vector3.right;
                height = Vector3.forward;
                return;
            }
            Vector3 scale = board.localScale;
            float ax = Mathf.Abs(scale.x), ay = Mathf.Abs(scale.y), az = Mathf.Abs(scale.z);
            if (ay <= ax && ay <= az) { normal = Vector3.up; width = Vector3.right; height = Vector3.forward; }
            else if (ax <= ay && ax <= az) { normal = Vector3.right; width = Vector3.forward; height = Vector3.up; }
            else { normal = Vector3.forward; width = Vector3.right; height = Vector3.up; }
        }

        public static void Hide()
        {
            if (drift != null)
            {
                drift.Restore();
                Object.Destroy(drift);
                drift = null;
            }
            if (group != null) group.SetActive(false);
            if (gameCamera != null)
            {
                gameCamera.enabled = true;
                if (KitchenAudio.Instance == null)
                {
                    var listener = gameCamera.GetComponent<AudioListener>();
                    if (listener != null) listener.enabled = gameListener;
                }
            }
            if (lobbyCamera != null && lobbyCamera != gameCamera)
            {
                var extra = lobbyCamera.GetComponent<UniversalAdditionalCameraData>();
                if (extra != null) extra.renderPostProcessing = lobbyPostProcess;
                lobbyCamera.enabled = false;
            }
            if (blurVolume != null)
            {
                Object.Destroy(blurVolume.profile);
                Object.Destroy(blurVolume.gameObject);
                blurVolume = null;
            }
        }
    }

    sealed class LobbyDrift : MonoBehaviour
    {
        Transform[] bodies;
        Vector3[] restPosition;
        Quaternion[] restRotation;
        float[] phase;
        Transform cameraTransform;
        Vector3 cameraPosition;
        Quaternion cameraRotation;

        public void Begin(Transform group, Transform camera)
        {
            int count = group.childCount;
            bodies = new Transform[count];
            restPosition = new Vector3[count];
            restRotation = new Quaternion[count];
            phase = new float[count];
            for (int i = 0; i < count; i++)
            {
                bodies[i] = group.GetChild(i);
                restPosition[i] = bodies[i].position;
                restRotation[i] = bodies[i].rotation;
                phase[i] = i * 1.7f;
            }
            cameraTransform = camera;
            if (cameraTransform == null) return;
            cameraPosition = cameraTransform.position;
            cameraRotation = cameraTransform.rotation;
        }

        void LateUpdate()
        {
            float time = Time.time;
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] == null) continue;
                float wave = time * (0.48f + i * 0.06f) + phase[i];
                var position = restPosition[i];
                position.y += Mathf.Sin(wave) * 0.14f;
                position.x += Mathf.Sin(wave * 0.61f) * 0.045f;
                position.z += Mathf.Cos(wave * 0.53f) * 0.04f;
                bodies[i].SetPositionAndRotation(position, restRotation[i] * Quaternion.Euler(
                    Mathf.Sin(wave * 0.74f) * 1.8f,
                    Mathf.Sin(wave * 0.46f) * 2.4f,
                    Mathf.Cos(wave * 0.68f) * 1.5f));
            }
            if (cameraTransform == null) return;
            float sway = time * 0.22f;
            cameraTransform.SetPositionAndRotation(
                cameraPosition + cameraRotation * new Vector3(Mathf.Sin(sway) * 0.045f, Mathf.Sin(sway * 0.73f) * 0.028f, 0f),
                cameraRotation * Quaternion.Euler(Mathf.Sin(sway * 0.81f) * 0.35f, Mathf.Sin(sway * 0.57f) * 0.5f, Mathf.Sin(sway * 0.43f) * 0.18f));
        }

        public void Restore()
        {
            enabled = false;
            if (bodies != null)
                for (int i = 0; i < bodies.Length; i++)
                    if (bodies[i] != null) bodies[i].SetPositionAndRotation(restPosition[i], restRotation[i]);
            if (cameraTransform != null) cameraTransform.SetPositionAndRotation(cameraPosition, cameraRotation);
        }
    }
}
