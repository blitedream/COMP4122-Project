using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        [SerializeField] Vector2 burgerPosition = new Vector2(16, 16);
        [SerializeField] float burgerWidth = 100f;
        [SerializeField] float hitBarClearance = .25f;
        GUIStyle hudText;
        Font hudFont;

        void DrawHud()
        {
            if (!bound || world == null || local < 0 || !session.State.running) return;
            if (hudText == null)
            {
                hudFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Arial" }, 20);
                hudText = new GUIStyle(GUI.skin.label) { font = hudFont, fontSize = 18, alignment = TextAnchor.MiddleCenter };
            }
            var previousMatrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            for (int layer = 3; layer >= 0; layer--)
            {
                var rect = new Rect(burgerPosition.x, burgerPosition.y + (3 - layer) * 20, burgerWidth, layer == 0 ? 25 : 18);
                KitchenUi.Food(rect, layer, world.players[local].plate[layer]);
            }
            hudText.normal.textColor = Color.white;
            var camera = Camera.main;
            if (camera != null)
            {
                for (int slot = 0; slot < motors.Length; slot++)
                {
                    if (motors[slot] == null) continue;
                    var body = motors[slot].GetComponent<BoxCollider>();
                    Vector3 anchor = body != null ? new Vector3(body.bounds.center.x, body.bounds.max.y, body.bounds.center.z) : motors[slot].transform.position + Vector3.up * .65f;
                    Vector3 point = camera.WorldToScreenPoint(anchor + Vector3.up * hitBarClearance);
                    if (point.z <= 0) continue;
                    var rect = new Rect(point.x / scale - 55, (Screen.height - point.y) / scale, 110, 12);
                    float progress = world.players[slot].hits / (float)Mathf.Max(1, session.settings.hitsToDrop);
                    DrawBar(rect, progress, Colors[slot]);

                }
            }
            if (world.feedback != null && !string.IsNullOrEmpty(world.feedback[local]))
                GUI.Label(new Rect(width / 2 - 320, height - 40, 640, 30), world.feedback[local], hudText);
            var motor = motors[local];
            if (world.winner < 0 && world.players[local].held < 0 && motor != null && motor.IsCharging)
            {
                GUI.Label(new Rect(width / 2 - 130, height - 112, 260, 30), "DASH CHARGE", hudText);
                DrawBar(new Rect(width / 2 - 130, height - 76, 260, 18), motor.DashChargeProgress, new Color(1, .75f, .2f));
            }
            if (world.winner >= 0)
                GUI.Box(new Rect(width / 2 - 220, height / 2 - 70, 440, 140), "PLAYER " + (world.winner + 1) + " WINS!\nComplete burger served.\nRestart to play another round.");
            GUI.matrix = previousMatrix;
        }

        static void DrawBar(Rect rect, float progress, Color color)
        {
            Fill(rect, new Color(.07f, .08f, .09f, .95f));
            Fill(new Rect(rect.x + 2, rect.y + 2, (rect.width - 4) * Mathf.Clamp01(progress), rect.height - 4), color);
        }

        static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void ReleaseHudFont()
        {
            if (hudFont != null) Destroy(hudFont);
        }
    }
}


