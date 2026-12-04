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
        float[] layerPulseUntil;
        const float LayerPulseSeconds = .34f;
        float showServedLayersUntil;
        RectTransform[] hitFills;
        BoxCollider[] hitBodies;
        Camera hitCamera;
        GameObject[] hitBars;
        int[] shownHitSerial;
        RectTransform dashRoot;
        RawImage dashFill;
        Text[] scoreCounts;
        Text scoreClock;
        GameObject countRoot;
        Text countText;
        static Texture2D whitePixel;

        int displayedCredits;
        float creditFlashUntil;
        Text plateProgress;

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
                float width = mine ? 1.20f : 1.10f;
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
                anchor.position=seat+inward*(width*.5f+.1f)+Vector3.up*.20f;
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
                HideResults();
                return;
            }
            if (hudRoot == null) BuildHud();
            bool over = world.over || world.winner >= 0;
            hudRoot.gameObject.SetActive(!over);
            UpdateResults();
            if (over) return;
            UpdateScores();
            var player = world.players[local];
            DrawBurgerProgress(player);
            double now = WeaponPresentationTime;
            int threshold = world.hitsToDrop > 0 ? world.hitsToDrop : Mathf.Max(1, session.settings.hitsToDrop);
            for (int slot = 0; slot < motors.Length; slot++)
            {
                var fill = hitFills[slot];
                if (fill == null) continue;
                var target = world.players[slot];
                float amount = Mathf.Clamp01((float)(target.HitsAt(now) / threshold));
                float previous = fill.anchorMax.x;
                // Packet timing can move the estimated clock back; only a real hit can refill the bar.
                if (shownHitSerial[slot] == target.weaponHits) amount = Mathf.Min(previous, amount);
                shownHitSerial[slot] = target.weaponHits;
                if (previous != amount) fill.anchorMax = new Vector2(amount, 1f);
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

        void DrawBurgerProgress(PlayerState player)
        {
            float now = Time.unscaledTime;
            int filled = 0;
            foreach (bool placed in player.plate) if (placed) filled++;
            if (player.burgers > displayedCredits)
            {
                // The host clears the plate on the same tick that it awards the credit.
                showServedLayersUntil = now + .55f;
                creditFlashUntil = now + 1.4f;
                displayedCredits = player.burgers;
            }
            if (filled > 0) showServedLayersUntil = 0f;
            for (int i = 0; i < burgerLayers.Length; i++)
            {
                var layer = KitchenUi.PlateLayers[i];
                bool lit = now < showServedLayersUntil || player.plate[(int)layer.ingredient];
                if (burgerLit[i] != lit)
                {
                    burgerLit[i] = lit;
                    burgerLayers[i].texture = layer.Texture(lit);
                    layerPulseUntil[i] = lit ? now + LayerPulseSeconds : 0f;
                }
                float remaining = Mathf.Clamp01((layerPulseUntil[i] - now) / LayerPulseSeconds);
                burgerLayers[i].rectTransform.localScale = Vector3.one * (1f + .18f * Mathf.Sin(remaining * Mathf.PI));
            }
            plateProgress.text = now < creditFlashUntil && filled == 0 ? "SERVED   +1 CREDIT" : "YOUR PLATE   " + filled + "/4";
        }

        void BuildBurgerProgress()
        {
            var layers = KitchenUi.PlateLayers;
            burgerLayers = new RawImage[layers.Length];
            burgerLit = new bool[layers.Length];
            layerPulseUntil = new float[layers.Length];
            displayedCredits = world.players[local].burgers;
            float y = burgerPosition.y;
            for (int i = layers.Length - 1; i >= 0; i--)
            {
                var layer = layers[i];
                var icon = layer.Texture(false);
                float height = icon != null ? burgerWidth * icon.height / icon.width : 18f;
                var image = Image(hudRoot, layer.name, burgerWidth, height, Color.white);
                var rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.anchoredPosition = new Vector2(burgerPosition.x + burgerWidth / 2f, y + height / 2f);
                if (icon != null) image.texture = icon;
                burgerLayers[i] = image;
                y += height;
                if (i > 0) y += burgerWidth * 0.041f;
            }
            var font = Resources.Load<Font>("LilitaOne-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            plateProgress = ScoreText(hudRoot, "Plate progress", "", font, 19);
            plateProgress.alignment = TextAnchor.MiddleLeft;
            var label = plateProgress.rectTransform;
            label.anchorMin = label.anchorMax = label.pivot = Vector2.zero;
            label.anchoredPosition = new Vector2(burgerPosition.x + 2f, y);
            label.sizeDelta = new Vector2(210f, 24f);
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
            BuildBurgerProgress();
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
            shownHitSerial = new int[motors.Length];
            hitCamera = Camera.main;
            for (int slot = 0; slot < motors.Length; slot++)
            {
                shownHitSerial[slot] = -1;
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
            ReleaseResults();
            if (hudRoot != null) Destroy(hudRoot.gameObject);
            if (hitBars == null) return;
            Canvas.preWillRenderCanvases -= FaceHitBars;
            for (int slot = 0; slot < hitBars.Length; slot++)
                if (hitBars[slot] != null) Destroy(hitBars[slot]);
        }
    }
}
