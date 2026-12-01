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
        RectTransform[] hitFills;
        BoxCollider[] hitBodies;
        Camera hitCamera;
        GameObject[] hitBars;
        int[] shownHits;
        RectTransform dashRoot;
        RawImage dashFill;
        Text hudMessage;
        string shownMessage = "";
        Text[] scoreCounts;
        Text scoreClock;
        GameObject countRoot;
        Text countText;
        static Texture2D whitePixel;

        int displayedCredits;
        float creditFlashUntil;
        Text plateProgress, actionHint;

        readonly float[] plateSurface = new float[4];
        static readonly Color[] ServingColors = {
            new Color(.89f,.49f,.18f), new Color(.40f,.19f,.10f),
            new Color(1f,.82f,.05f), new Color(.88f,.10f,.11f)
        };

        void BuildServingPlates(Transform template)
        {
            var ceramic = Resources.Load<Material>("ServingPlate");
            var tint = new MaterialPropertyBlock();
            for (int owner = 0; owner < plates.Length; owner++)
            {
                bool mine = owner == local;
                float width = mine ? 1.04f : .95f;
                Vector3 seat = plates[owner] + Vector3.up * .028f;
                var plate = template != null ? Instantiate(template.gameObject) : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                plate.name = "P" + (owner + 1) + " plate";
                plate.SetActive(true);
                foreach (var collider in plate.GetComponentsInChildren<Collider>()) collider.enabled=false;
                if(template==null)plate.transform.localScale=new Vector3(1,.04f,1);
                MeshBounds(plate,out Bounds bounds);
                plate.transform.localScale *= width / Mathf.Max(.01f, Mathf.Max(bounds.size.x,bounds.size.z));
                MeshBounds(plate,out bounds);
                plate.transform.position += seat - new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                MeshBounds(plate,out bounds);
                plateSurface[owner] = bounds.max.y;

                tint.SetColor("_BaseColor",ServingColors[owner]);
                foreach(var renderer in plate.GetComponentsInChildren<MeshRenderer>())
                {
                    var materials=renderer.sharedMaterials;
                    for(int i=0;i<materials.Length;i++)materials[i]=ceramic;
                    renderer.sharedMaterials=materials;
                    renderer.SetPropertyBlock(tint);
                }
                if (!mine) continue;
                // Keep the ownership mark visible even when the burger covers the centre.
                var border=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                border.name="Your plate rim";
                border.GetComponent<Collider>().enabled=false;
                border.transform.position=seat;
                border.transform.localScale=new Vector3(width+.10f,.012f,width+.10f);
                border.GetComponent<MeshRenderer>().sharedMaterial=ceramic;
                border.transform.SetParent(plate.transform,true);
                Vector3 inward=(tableCenter-plates[owner]).normalized;
                var anchor=new GameObject("My plate marker").transform;
                anchor.position=seat+inward*.62f+Vector3.up*.20f;
                anchor.SetParent(plate.transform,true);
                Label(anchor,"YOUR PLATE",Vector3.zero,.12f,Color.white);
            }
        }

        void SyncServingPlates()
        {
            for (int owner = 0; owner < plates.Length; owner++)
            {
                bool changed = false;
                bool[] layers = world.players[owner].plate;
                for (int layer = 0; layer < layers.Length; layer++)
                {
                    var obj = platedModels[owner, layer];
                    if (layers[layer] == (obj != null)) continue;
                    changed = true;
                    if (layers[layer]) platedModels[owner, layer] = PlateModel(owner, layer);
                    else
                    {
                        Destroy(obj);
                        platedModels[owner, layer] = null;
                        if (layer == 0 && bunTops[owner] != null)
                        {
                            Destroy(bunTops[owner]);
                            bunTops[owner] = null;
                        }
                    }
                }
                if (changed) StackPlate(owner);
            }
        }

        void UpdateHud()
        {
            bool show = bound && world != null && local >= 0 && session.State.running && !session.MatchMenuOpen;
            if (!show)
            {
                if (hudRoot != null) hudRoot.gameObject.SetActive(false);
                return;
            }
            if (hudRoot == null) BuildHud();
            hudRoot.gameObject.SetActive(true);
            UpdateScores();
            var player = world.players[local];
            actionHint.text = world.over || intro || player.respawnAt>0 ? ""
                : player.carry>=0 ? "Q   Throw rival     /     E   Use bin"
                : player.held>=0 ? "E   Use station or plate     /     Q   Throw"
                : (equippedWeapons[local]==1 ? "Spatula" : "Knife")+"     /     1 · 2   Switch     /     E   Pick up";
            if (player.burgers > displayedCredits) creditFlashUntil = Time.unscaledTime + 2.5f;
            displayedCredits = player.burgers;
            int filled = 0;
            for (int layer = 0; layer < 4; layer++)
            {
                if (player.plate[layer]) filled++;
                bool lit = world.players[local].plate[layer];
                if (burgerLit[layer] == lit) continue;
                burgerLit[layer] = lit;
                int height = layer == 0 ? 25 : 18;
                burgerLayers[layer].texture = KitchenUi.Icon(layer, lit, Mathf.RoundToInt(burgerWidth), height);
            }
            plateProgress.text = Time.unscaledTime < creditFlashUntil
                ? "SERVED   +1 CREDIT"
                : "YOUR PLATE   " + filled + "/4";
            for (int slot = 0; slot < motors.Length; slot++)
            {
                if (hitFills[slot] == null) continue;
                int hits = world.players[slot].hits;
                if (shownHits[slot] == hits) continue;
                shownHits[slot] = hits;
                float amount = hits / (float)Mathf.Max(1, session.settings.hitsToDrop);
                hitFills[slot].anchorMax = new Vector2(Mathf.Clamp01(amount),1f);
            }
            string message = world.over
                ? world.winner >= 0
                    ? "PLAYER " + (world.winner + 1) + " WINS!\nMost burgers in 5:00.\nRestart to play another round."
                    : "DRAW!\nSame number of burgers.\nRestart to play another round."
                : world.feedback != null ? world.feedback[local] : "";
            if (message == null) message = "";
            if (shownMessage != message)
            {
                shownMessage = message;
                hudMessage.text = message;
            }
            var motor = motors[local];
            bool charging = !world.over && world.winner < 0 && world.players[local].held < 0 && motor != null && motor.IsCharging;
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
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0f, 0f);
                image.rectTransform.pivot = new Vector2(0f, 0f);
                image.rectTransform.anchoredPosition = new Vector2(burgerPosition.x, burgerPosition.y + layer * 20f);
                burgerLayers[layer] = image;
            }
            plateProgress = ScoreText(hudRoot, "Plate progress", "", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), 18);
            plateProgress.alignment = TextAnchor.MiddleLeft;
            var progressRect = plateProgress.rectTransform;
            progressRect.anchorMin = progressRect.anchorMax = progressRect.pivot = Vector2.zero;
            progressRect.anchoredPosition = burgerPosition + Vector2.up * 84f;
            progressRect.sizeDelta = new Vector2(240f, 28f);
            actionHint = ScoreText(hudRoot, "Actions", "", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), 16);
            actionHint.alignment = TextAnchor.MiddleRight;
            var hintRect = actionHint.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(1f,0f);
            hintRect.anchoredPosition = new Vector2(-14f,34f);
            hintRect.sizeDelta = new Vector2(410f,28f);
            BuildHitBars();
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
            BuildScores();
        }

        void BuildScores()
        {
            var font = Resources.Load<Font>("LilitaOne-Regular");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root = new GameObject("Scores", typeof(RectTransform));
            root.transform.SetParent(hudRoot, false);
            var panel = root.GetComponent<RectTransform>();
            float iconH = 86f;
            float iconW = iconH * Mathf.Max(.85f, scoreCellAspect);
            float gap = 16f;
            float row = iconW * 4f + gap * 3f;
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, 1f);
            panel.pivot = new Vector2(.5f, 1f);
            panel.anchoredPosition = new Vector2(0f, -8f);
            panel.sizeDelta = new Vector2(row, 40f + iconH + 40f);
            scoreClock = ScoreText(panel, "Clock", "5:00", font, 32);
            var clockRect = scoreClock.rectTransform;
            clockRect.anchorMin = clockRect.anchorMax = new Vector2(.5f, 1f);
            clockRect.pivot = new Vector2(.5f, 1f);
            clockRect.sizeDelta = new Vector2(160f, 32f);
            clockRect.anchoredPosition = Vector2.zero;
            scoreClock.alignment = TextAnchor.MiddleCenter;
            scoreCounts = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                float x = -row * .5f + iconW * .5f + i * (iconW + gap);
                float fit = i >= 2 ? .9f : 1f;
                float w = iconW * fit;
                float h = iconH * fit;
                var card = Image(panel, "Portrait " + i, w, h, Color.white);
                card.rectTransform.anchorMin = card.rectTransform.anchorMax = new Vector2(.5f, 1f);
                card.rectTransform.pivot = new Vector2(.5f, 1f);
                card.rectTransform.anchoredPosition = new Vector2(x, -34f - iconH + h);
                if (scoreSheet != null)
                {
                    card.texture = scoreSheet;
                    card.uvRect = new Rect(0f, .75f - i * .25f, 1f, .25f);
                }
                scoreCounts[i] = ScoreText(panel, "Count " + i, "0 CREDITS", font, 19);
                var countRect = scoreCounts[i].rectTransform;
                countRect.anchorMin = countRect.anchorMax = new Vector2(.5f, 1f);
                countRect.pivot = new Vector2(.5f, 1f);
                countRect.sizeDelta = new Vector2(iconW, 36f);
                countRect.anchoredPosition = new Vector2(x, -34f - iconH);
                scoreCounts[i].alignment = TextAnchor.MiddleCenter;
            }
        }

        void UpdateScores()
        {
            if (scoreCounts == null || world.players == null) return;
            for (int i = 0; i < 4 && i < world.players.Length; i++)
            {
                if (scoreCounts[i] == null || world.players[i] == null) continue;
                string count = world.players[i].burgers + (world.players[i].burgers == 1 ? " CREDIT" : " CREDITS");
                if (scoreCounts[i].text != count) scoreCounts[i].text = count;
            }
            if (scoreClock == null) return;
            double left = world.roundEnds > 0 ? System.Math.Max(0, world.roundEnds - world.time) : MatchRules.RoundSeconds;
            int sec = (int)System.Math.Ceiling(left);
            string clock = (sec / 60) + ":" + (sec % 60).ToString("00");
            if (scoreClock.text != clock) scoreClock.text = clock;
        }

        void ShowCountdown(int n)
        {
            if (countText == null)
            {
                countRoot = new GameObject("Countdown", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                var canvas = countRoot.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 80;
                var scaler = countRoot.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280, 720);
                scaler.matchWidthOrHeight = .5f;
                var font = Resources.Load<Font>("LilitaOne-Regular");
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                countText = ScoreText(countRoot.transform, "Number", n.ToString(), font, 160);
                var rect = countText.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(420f, 220f);
                rect.anchoredPosition = Vector2.zero;
                countText.alignment = TextAnchor.MiddleCenter;
                var outline = countText.GetComponent<Outline>();
                outline.effectDistance = new Vector2(4f, -4f);
            }
            countText.text = n.ToString();
            countRoot.SetActive(true);
        }

        void HideCountdown()
        {
            if (countRoot != null) countRoot.SetActive(false);
        }

        static Text ScoreText(Transform parent, string name, string value, Font font, int size)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            textObject.transform.SetParent(parent, false);
            var text = textObject.GetComponent<Text>();
            text.font = font;
            text.fontStyle = FontStyle.Normal;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleRight;
            text.color = new Color(.98f, .95f, .88f);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = value;
            var outline = textObject.GetComponent<Outline>();
            outline.effectColor = new Color(.12f, .08f, .06f, .9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }

        void BuildHitBars()
        {
            hitFills = new RectTransform[motors.Length];
            hitBars = new GameObject[motors.Length];
            hitBodies = new BoxCollider[motors.Length];
            shownHits = new int[motors.Length];
            hitCamera = Camera.main;
            for (int slot = 0; slot < motors.Length; slot++)
            {
                shownHits[slot] = -1;
                if (motors[slot] == null) continue;
                hitBodies[slot] = motors[slot].GetComponent<BoxCollider>();
                var bar = new GameObject("Hit " + slot, typeof(RectTransform), typeof(Canvas));
                hitBars[slot] = bar;
                var barCanvas = bar.GetComponent<Canvas>();
                barCanvas.renderMode = RenderMode.WorldSpace;
                barCanvas.worldCamera = hitCamera;
                var rect = (RectTransform)bar.transform;
                rect.sizeDelta = new Vector2(100f,12f);
                rect.localScale = Vector3.one * .005f;
                Image(rect,"Border",100f,12f,new Color(.10f,.10f,.11f));
                var track = Image(rect,"Track",96f,8f,new Color(.31f,.32f,.34f));
                var fill = Image(track.rectTransform,"Fill",0,0,Colors[slot]).rectTransform;
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = Vector2.up;
                fill.offsetMin = fill.offsetMax = Vector2.zero;
                hitFills[slot] = fill;
            }
            // Camera orbit finishes after gameplay LateUpdate. Orient the bars for the rendered frame.
            Canvas.preWillRenderCanvases += FaceHitBars;
        }

        void FaceHitBars()
        {
            if(hitCamera == null)hitCamera = Camera.main;
            for(int i=0;i<hitBars.Length;i++)
            {
                var bar = hitBars[i];
                if(bar == null)continue;
                var body = hitBodies[i];
                bool visible = hitCamera != null && body != null && hudRoot != null && hudRoot.gameObject.activeSelf
                    && !intro && world != null && world.players[i].respawnAt <= 0 && session.State.running;
                if(bar.activeSelf != visible)bar.SetActive(visible);
                if(!visible)continue;
                Vector3 top = body.transform.TransformPoint(body.center+Vector3.up*(body.size.y*.5f));
                bar.transform.SetPositionAndRotation(top+Vector3.up*hitBarClearance,hitCamera.transform.rotation);
            }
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
            Canvas.preWillRenderCanvases -= FaceHitBars;
            for (int slot = 0; slot < hitBars.Length; slot++)
                if (hitBars[slot] != null) Destroy(hitBars[slot]);
        }
    }
}
