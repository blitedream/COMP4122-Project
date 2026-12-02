using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        GameObject inspectStage;
        Transform inspectTurntable;
        RectTransform inspectCard;
        RenderTexture inspectTexture;
        Camera inspectCamera;
        int inspectingWeapon;
        float inspectStart;

        void UpdateWeaponInspection(Keyboard keys, Mouse mouse)
        {
            var player = net.IsServer ? session.Rules.Players[local] : world?.players[local];
            bool available = hudRoot != null && keys != null && player != null && player.respawnAt == 0 &&
                player.held < 0 && player.carry < 0 && player.carriedBy < 0 && player.stunUntil <= (net.IsServer ? Time.timeAsDouble : world.time) &&
                !session.MatchMenuOpen && Cursor.lockState == CursorLockMode.Locked;
            if (!available || (mouse != null && mouse.leftButton.isPressed) || keys.eKey.wasPressedThisFrame)
            {
                CloseWeaponInspection();
                return;
            }
            if (inspectStage != null && (keys.fKey.wasPressedThisFrame || inspectingWeapon != selectedWeapon))
            {
                CloseWeaponInspection();
                return;
            }
            if (inspectStage == null && keys.fKey.wasPressedThisFrame) OpenWeaponInspection(selectedWeapon);
            if (inspectStage == null) return;
            float elapsed = Time.unscaledTime - inspectStart;
            if (elapsed >= 3f) { CloseWeaponInspection(); return; }
            PvpWeaponMotion.Sample(inspectingWeapon, (elapsed - .22f) / 2.45f, true, out var offset, out var motion);
            inspectTurntable.localPosition = offset * .50f;
            inspectTurntable.localRotation = Quaternion.Euler(0, -8f, 14f) * motion;
        }

        void OpenWeaponInspection(int weapon)
        {
            inspectingWeapon = weapon;
            inspectStart = Time.unscaledTime;
            inspectStage = new GameObject("Weapon inspection");
            inspectStage.transform.position = new Vector3(180f, 60f, 170f);
            inspectTurntable = new GameObject("Weapon turntable").transform;
            inspectTurntable.SetParent(inspectStage.transform, false);
            var model = PvpWeaponCatalog.CreateModel(weapon, inspectTurntable);
            if (model == null) { CloseWeaponInspection(); return; }
            foreach (var part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = PortraitLayer;
            if (!PortraitBounds(model, out var bounds)) { CloseWeaponInspection(); return; }
            model.transform.position += inspectTurntable.position - bounds.center;

            inspectTexture = new RenderTexture(640, 300, 24, RenderTextureFormat.ARGB32) { name = "Weapon inspection" };
            inspectTexture.Create();
            inspectCamera = new GameObject("Inspection camera").AddComponent<Camera>();
            inspectCamera.transform.SetParent(inspectStage.transform, false);
            inspectCamera.transform.localPosition = Vector3.back * 3f;
            inspectCamera.orthographic = true;
            inspectCamera.aspect = (float)inspectTexture.width / inspectTexture.height;
            inspectCamera.orthographicSize = Mathf.Max(.38f, bounds.extents.x * (weapon == 3 ? 1.33f : 1.05f), bounds.extents.y * 1.4f);
            inspectCamera.nearClipPlane = .05f;
            inspectCamera.farClipPlane = 6f;
            inspectCamera.cullingMask = 1 << PortraitLayer;
            inspectCamera.clearFlags = CameraClearFlags.SolidColor;
            inspectCamera.backgroundColor = new Color32(241, 224, 187, 255);
            inspectCamera.allowHDR = false;
            inspectCamera.targetTexture = inspectTexture;

            inspectCard = Image(hudRoot, "Inspect weapon", 310, 181, new Color32(37, 57, 49, 255)).rectTransform;
            inspectCard.pivot = inspectCard.anchorMin = inspectCard.anchorMax = new Vector2(1, 0);
            inspectCard.anchoredPosition = new Vector2(-16, 84);
            var picture = Image(inspectCard, "Weapon", 304, 142, Color.white);
            picture.texture = inspectTexture;
            picture.rectTransform.anchoredPosition = Vector2.up * 16f;
            var name = ScoreText(inspectCard, "Weapon name", PvpWeaponCatalog.Name(weapon), Resources.Load<Font>("LilitaOne-Regular"), 21);
            name.alignment = TextAnchor.MiddleCenter;
            name.rectTransform.sizeDelta = new Vector2(300, 34);
            name.rectTransform.anchoredPosition = Vector2.down * 72f;
        }

        void CloseWeaponInspection()
        {
            if (inspectStage == null) return;
            if (inspectCamera != null) inspectCamera.targetTexture = null;
            inspectStage.SetActive(false);
            Destroy(inspectStage);
            if (inspectCard != null) Destroy(inspectCard.gameObject);
            if (inspectTexture != null) { inspectTexture.Release(); Destroy(inspectTexture); }
            inspectStage = null;
        }
    }
}
