using UnityEngine;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        [SerializeField] Vector2 burgerPosition = new Vector2(16, 16);
        [SerializeField] float burgerWidth = 100f;
        [SerializeField] float hitBarClearance = .25f;
        RectTransform hudRoot;
        RawImage[] burgerLayers;
        bool[] burgerLit;
        Transform[] hitFills;
        GameObject[] hitBars;
        int[] shownHits;
        RectTransform dashRoot;
        RawImage dashFill;
        Text hudMessage;
        string shownMessage = "";
        static Texture2D whitePixel;

        void UpdateHud()
        {
            bool show = bound && world != null && local >= 0 && session.State.running;
            if (!show)
            {
                if (hudRoot != null) hudRoot.gameObject.SetActive(false);
                return;
            }
            if (hudRoot == null) BuildHud();
            hudRoot.gameObject.SetActive(true);
            for (int layer = 0; layer < 4; layer++)
            {
                bool lit = world.players[local].plate[layer];
                if (burgerLit[layer] == lit) continue;
                burgerLit[layer] = lit;
                int height = layer == 0 ? 25 : 18;
                burgerLayers[layer].texture = KitchenUi.Icon(layer, lit, Mathf.RoundToInt(burgerWidth), height);
            }
            for (int slot = 0; slot < motors.Length; slot++)
            {
                if (hitFills[slot] == null) continue;
                int hits = world.players[slot].hits;
                if (shownHits[slot] == hits) continue;
                shownHits[slot] = hits;
                float amount = hits / (float)Mathf.Max(1, session.settings.hitsToDrop);
                hitFills[slot].localScale = new Vector3(Mathf.Max(0.001f, amount), 0.7f, 1.4f);
                hitFills[slot].localPosition = new Vector3((amount - 1f) * 0.5f, 0f, -0.2f);
            }
            string message = world.winner >= 0
                ? "PLAYER " + (world.winner + 1) + " WINS!\nComplete burger served.\nRestart to play another round."
                : world.feedback != null ? world.feedback[local] : "";
            if (message == null) message = "";
            if (shownMessage != message)
            {
                shownMessage = message;
                hudMessage.text = message;
            }
            var motor = motors[local];
            bool charging = world.winner < 0 && world.players[local].held < 0 && motor != null && motor.IsCharging;
            if (dashRoot.gameObject.activeSelf != charging) dashRoot.gameObject.SetActive(charging);
            if (charging)
            {
                float width = 256f * motor.DashChargeProgress;
                if (Mathf.Abs(dashFill.rectTransform.sizeDelta.x - width) > .5f)
                    dashFill.rectTransform.sizeDelta = new Vector2(width, 14f);
            }
        }

        void BuildHud()
        {
            if (whitePixel == null)
            {
                whitePixel = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                whitePixel.SetPixel(0, 0, Color.white);
                whitePixel.Apply(false, true);
            }
            var rootObject = new GameObject("Match HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = rootObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = rootObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            hudRoot = rootObject.GetComponent<RectTransform>();
            burgerLayers = new RawImage[4];
            burgerLit = new bool[4];
            for (int layer = 0; layer < 4; layer++) burgerLit[layer] = !world.players[local].plate[layer];
            for (int layer = 3; layer >= 0; layer--)
            {
                int height = layer == 0 ? 25 : 18;
                var image = Image(hudRoot, "Burger " + layer, burgerWidth, height, Color.white);
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0f, 1f);
                image.rectTransform.pivot = new Vector2(0f, 1f);
                image.rectTransform.anchoredPosition = new Vector2(burgerPosition.x, -burgerPosition.y - (3 - layer) * 20f);
                burgerLayers[layer] = image;
            }
            hitFills = new Transform[4];
            hitBars = new GameObject[4];
            shownHits = new int[4];
            for (int slot = 0; slot < 4; slot++)
            {
                shownHits[slot] = -1;
                if (motors[slot] == null) continue;
                var body = motors[slot].GetComponent<BoxCollider>();
                float top = body != null ? body.center.y + body.size.y * .5f + hitBarClearance : 1.1f;
                var holder = GameObject.CreatePrimitive(PrimitiveType.Cube);
                holder.name = "Hit " + slot;
                Destroy(holder.GetComponent<Collider>());
                holder.transform.SetParent(motors[slot].transform, false);
                holder.transform.localPosition = new Vector3(0f, top, 0f);
                holder.transform.localRotation = Quaternion.identity;
                holder.transform.localScale = new Vector3(0.5f, 0.05f, 0.02f);
                holder.GetComponent<Renderer>().sharedMaterial = BarMaterial(new Color(.07f, .08f, .09f, 1f));
                var fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fill.name = "Fill";
                Destroy(fill.GetComponent<Collider>());
                fill.transform.SetParent(holder.transform, false);
                fill.transform.localRotation = Quaternion.identity;
                fill.transform.localScale = new Vector3(0f, 0.035f, 0.03f);
                fill.GetComponent<Renderer>().sharedMaterial = BarMaterial(Colors[slot]);
                hitBars[slot] = holder;
                hitFills[slot] = fill.transform;
            }
            var dash = Image(hudRoot, "Dash", 260f, 18f, new Color(.07f, .08f, .09f, .95f));
            dash.rectTransform.anchorMin = dash.rectTransform.anchorMax = new Vector2(.5f, 0f);
            dash.rectTransform.pivot = new Vector2(.5f, 0f);
            dash.rectTransform.anchoredPosition = new Vector2(0f, 58f);
            dashRoot = dash.rectTransform;
            dashFill = Image(dash.rectTransform, "Fill", 0f, 14f, new Color(1f, .75f, .2f));
            dashFill.rectTransform.anchorMin = dashFill.rectTransform.anchorMax = new Vector2(0f, .5f);
            dashFill.rectTransform.pivot = new Vector2(0f, .5f);
            dashFill.rectTransform.anchoredPosition = new Vector2(2f, 0f);
            dashRoot.gameObject.SetActive(false);
            var messageObject = new GameObject("Message", typeof(RectTransform), typeof(Text));
            messageObject.transform.SetParent(hudRoot, false);
            var messageRect = messageObject.GetComponent<RectTransform>();
            messageRect.anchorMin = new Vector2(.5f, 0f);
            messageRect.anchorMax = new Vector2(.5f, .5f);
            messageRect.pivot = new Vector2(.5f, 0f);
            messageRect.sizeDelta = new Vector2(640f, 90f);
            messageRect.anchoredPosition = new Vector2(0f, 24f);
            hudMessage = messageObject.GetComponent<Text>();
            hudMessage.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hudMessage.fontSize = 18;
            hudMessage.alignment = TextAnchor.LowerCenter;
            hudMessage.color = Color.white;
            hudMessage.raycastTarget = false;
            hudMessage.horizontalOverflow = HorizontalWrapMode.Overflow;
            hudMessage.verticalOverflow = VerticalWrapMode.Overflow;
            var creditObject = new GameObject("Music credit", typeof(RectTransform), typeof(Text));
            creditObject.transform.SetParent(hudRoot, false);
            var creditRect = creditObject.GetComponent<RectTransform>();
            creditRect.anchorMin = creditRect.anchorMax = new Vector2(1f, 0f);
            creditRect.pivot = new Vector2(1f, 0f);
            creditRect.sizeDelta = new Vector2(760f, 20f);
            creditRect.anchoredPosition = new Vector2(-12f, 8f);
            var credit = creditObject.GetComponent<Text>();
            credit.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            credit.fontSize = 11;
            credit.alignment = TextAnchor.LowerRight;
            credit.color = new Color(1f, 1f, 1f, .5f);
            credit.raycastTarget = false;
            credit.horizontalOverflow = HorizontalWrapMode.Overflow;
            credit.text = PvpCredits.ShortLine;
        }

        static Material BarMaterial(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = color;
            return material;
        }

        static RawImage Image(Transform parent, string name, float width, float height, Color color)
        {
            var imageObject = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            imageObject.transform.SetParent(parent, false);
            var image = imageObject.GetComponent<RawImage>();
            image.texture = whitePixel;
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(width, height);
            return image;
        }

        void ReleaseHud()
        {
            if (hudRoot != null) Destroy(hudRoot.gameObject);
            if (hitBars == null) return;
            for (int slot = 0; slot < hitBars.Length; slot++)
                if (hitBars[slot] != null) Destroy(hitBars[slot]);
        }
    }
}
