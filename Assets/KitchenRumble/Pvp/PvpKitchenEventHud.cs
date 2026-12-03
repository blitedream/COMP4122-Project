using UnityEngine;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        const float CalloutLifetime = 2.4f;
        const float IncomingLifetime = 1.65f;
        RectTransform eventLayer;
        KitchenEventDial eventDial, extinguishDial, respawnDial;
        Text eventTitle, eventClock, respawnNumber;
        CanvasGroup incomingNotice;
        RectTransform incomingRect;
        double lastWarnedStart = double.NegativeInfinity;
        float incomingShownAt;
        int lastRespawnSecond;
        float visibleDouse = -1f;
        float dousedAt = -10f;
        float lastTapAt = -10f;
        KitchenEventDial.Face lastFace;
        static readonly Color32 WarningGold = new Color32(255,201,91,255);
        readonly Text[] eventHeads = new Text[4];
        readonly RaycastHit[] eventSightHits = new RaycastHit[12];
        float eventAnnouncedAt;
        KitchenEventKind displayedEvent;
        int displayedEventRound, displayedEventSeconds = -1;

        static (string title, Color accent) EventStyle(KitchenEventKind kind)
        {
            switch (kind)
            {
                case KitchenEventKind.Flood: return ("Sink overflow", new Color32(124, 221, 240, 255));
                case KitchenEventKind.PanFire: return ("Grease fire", new Color32(255, 160, 83, 255));
                case KitchenEventKind.HauntedBin: return ("Haunted bin", new Color32(196, 170, 235, 255));
                case KitchenEventKind.LowGravity: return ("Low gravity", new Color32(255, 216, 117, 255));
                case KitchenEventKind.Ice: return ("Slippery floor", new Color32(174, 227, 255, 255));
                default: return ("", Color.white);
            }
        }

        void BuildKitchenEventHud()
        {
            eventLayer = new GameObject("Kitchen event HUD", typeof(RectTransform)).GetComponent<RectTransform>();
            eventLayer.SetParent(hudRoot, false);
            eventLayer.anchorMin = Vector2.zero;
            eventLayer.anchorMax = Vector2.one;
            eventLayer.offsetMin = eventLayer.offsetMax = Vector2.zero;

            var font = Resources.Load<Font>("LilitaOne-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            eventDial = MakeDial(eventLayer, "Event timer", 86);
            var dialRect = eventDial.rectTransform;
            dialRect.anchorMin = dialRect.anchorMax = Vector2.up;
            dialRect.anchoredPosition = new Vector2(63, -58);
            eventClock = DialText(dialRect, "Time remaining", font, 24, new Vector2(0,-11), new Vector2(52,28));
            eventClock.GetComponent<Outline>().enabled = false;
            eventTitle = DialText(dialRect, "Event", font, 17, new Vector2(0,-54), new Vector2(122,22));

            incomingRect = new GameObject("Incoming event", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            incomingRect.SetParent(eventLayer, false);
            incomingRect.sizeDelta = new Vector2(300, 80);
            incomingNotice = incomingRect.GetComponent<CanvasGroup>();
            incomingNotice.blocksRaycasts = false;
            var badge = MakeDial(incomingRect, "Warning badge", 48);
            badge.rectTransform.anchoredPosition = Vector2.up * 13;
            badge.SetFace(KitchenEventDial.Face.Announcement, KitchenEventKind.None, WarningGold, 0);
            var caption = DialText(incomingRect, "Warning caption", font, 25, Vector2.down * 26, new Vector2(300,32));
            caption.text = "Kitchen event incoming!";
            incomingRect.gameObject.SetActive(false);

            extinguishDial = MakeDial(eventLayer, "Extinguish prompt", 84);
            var qte = extinguishDial.rectTransform;
            qte.anchoredPosition = Vector2.zero;
            DialText(qte, "Tap key", font, 34, Vector2.zero, new Vector2(52,40)).text = "H";
            DialText(qte, "Extinguish action", font, 23, Vector2.down*57, new Vector2(240,32)).text = "Tap H to put out fire";
            qte.gameObject.SetActive(false);

            respawnDial = MakeDial(eventLayer, "Respawn countdown", 104);
            var dial = respawnDial.rectTransform;
            respawnNumber = DialText(dial, "Seconds", font, 45, Vector2.zero, new Vector2(66, 58));
            DialText(dial, "Respawn caption", font, 23, Vector2.down * 66, new Vector2(180, 32)).text = "Respawning";
            dial.gameObject.SetActive(false);
            for (int i = 0; i < eventHeads.Length; i++)
            {
                var label = ScoreText(eventLayer, "Event above P" + (i+1), "", font, i == local ? 30 : 24);
                label.alignment = TextAnchor.MiddleCenter;
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f,.5f);
                label.rectTransform.pivot = new Vector2(.5f, 0);
                label.rectTransform.sizeDelta = new Vector2(220, 36);
                var outline = label.GetComponent<Outline>();
                outline.effectDistance = new Vector2(2, -2);
                outline.effectColor = new Color32(43, 35, 27, 255);
                eventHeads[i] = label;
            }
            Canvas.preWillRenderCanvases += AlignEventHeads;
        }

        internal static KitchenEventDial MakeDial(Transform parent, string name, float size)
        {
            var dial = new GameObject(name, typeof(RectTransform), typeof(KitchenEventDial)).GetComponent<KitchenEventDial>();
            dial.rectTransform.SetParent(parent, false);
            dial.rectTransform.sizeDelta = Vector2.one * size;
            dial.raycastTarget = false;
            return dial;
        }

        internal static Text DialText(Transform parent, string name, Font font, int size, Vector2 position, Vector2 bounds)
        {
            var text = ScoreText(parent, name, "", font, size);
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = bounds;
            text.alignment = TextAnchor.MiddleCenter;
            return text;
        }

        void DrawKitchenEventHud(KitchenEventKind kind, int secondsLeft, int ordinal)
        {
            if (Application.isBatchMode || hudRoot == null) return;
            if (world == null || world.roundEnds <= 0 || intro || RoundOver || session.State.aborted)
            {
                if (eventLayer != null) eventLayer.gameObject.SetActive(false);
                return;
            }
            if (eventLayer == null) BuildKitchenEventHud();
            if (!eventLayer.gameObject.activeSelf) eventLayer.gameObject.SetActive(true);

            double now = WeaponPresentationTime;
            double warning = MatchRules.WarningRemaining(world.roundEnds, now);
            var face = kind != KitchenEventKind.None ? KitchenEventDial.Face.Event :
                warning > 0 ? KitchenEventDial.Face.Warning : KitchenEventDial.Face.Idle;
            var style = EventStyle(kind);
            float progress = face == KitchenEventDial.Face.Event ? (float)(KitchenEventAge / MatchRules.EventDuration)
                : face == KitchenEventDial.Face.Warning ? 1f - (float)warning / MatchRules.WarningSeconds : 0;
            eventDial.SetFace(face,kind,face == KitchenEventDial.Face.Event ? style.accent : WarningGold,progress);
            int seconds = face == KitchenEventDial.Face.Warning ? Mathf.CeilToInt((float)warning) : secondsLeft;
            if (lastFace != face || displayedEventSeconds != seconds || displayedEvent != kind)
            {
                eventClock.text = face == KitchenEventDial.Face.Idle ? "" : seconds.ToString();
                eventTitle.text = face == KitchenEventDial.Face.Idle ? "Events" :
                    face == KitchenEventDial.Face.Warning ? "Incoming" : style.title;
                displayedEventSeconds = seconds;
                lastFace = face;
            }
            if (kind != KitchenEventKind.None && (displayedEvent != kind || displayedEventRound != ordinal))
            {
                displayedEventRound = ordinal;
                eventAnnouncedAt = Time.unscaledTime;
                foreach (var label in eventHeads)
                {
                    label.text = style.title + "!";
                    label.color = style.accent;
                }
            }
            displayedEvent = kind;

            var player = net.IsServer ? session.Rules.Players[local] : world.players[local];
            float remaining = (float)(player.respawnAt - WeaponPresentationTime);
            bool respawning = player.respawnAt > 0 && remaining > 0;
            if (respawnDial.gameObject.activeSelf != respawning) respawnDial.gameObject.SetActive(respawning);
            if (respawning)
            {
                int second = Mathf.Clamp(Mathf.CeilToInt(remaining), 1, MatchRules.RespawnSeconds);
                if (lastRespawnSecond != second) respawnNumber.text = second.ToString();
                lastRespawnSecond = second;
                respawnDial.SetFace(KitchenEventDial.Face.Respawn, KitchenEventKind.None, WarningGold, remaining / MatchRules.RespawnSeconds);
            }
            float progressToDouse = LocalDouseProgress;
            DrawIncomingNotice(face == KitchenEventDial.Face.Warning, now + warning, respawning || progressToDouse >= 0);
            if (respawning)
            {
                visibleDouse = -1f;
                dousedAt = -10f;
                lastTapAt = -10f;
                if (extinguishDial.gameObject.activeSelf) extinguishDial.gameObject.SetActive(false);
            }
            else DrawExtinguishPrompt(progressToDouse);
        }

        void DrawIncomingNotice(bool warning, double scheduledStart, bool centerOccupied)
        {
            // The public host time identifies the same warning across repeated LAN snapshots.
            if (warning && scheduledStart > lastWarnedStart + .5)
            {
                lastWarnedStart = scheduledStart;
                incomingShownAt = Time.unscaledTime;
                KitchenAudio.Play("event_warning", volume: .88f);
            }
            float age = Time.unscaledTime - incomingShownAt;
            bool show = warning && age < IncomingLifetime;
            if (incomingRect.gameObject.activeSelf != show) incomingRect.gameObject.SetActive(show);
            if (!show) return;
            incomingRect.anchoredPosition = centerOccupied ? Vector2.up * 108 : Vector2.zero;
            float enter = Mathf.SmoothStep(0f, 1f, age / .10f);
            incomingRect.localScale = Vector3.one * Mathf.Lerp(.91f, 1f, enter);
            incomingNotice.alpha = Mathf.Min(enter, Mathf.Clamp01((IncomingLifetime - age) / .22f));
        }

        void DrawExtinguishPrompt(float progress)
        {
            float now = Time.unscaledTime;
            if (progress < 0 && visibleDouse >= 0) dousedAt = now;
            visibleDouse = progress < 0 ? -1f : Mathf.MoveTowards(Mathf.Max(0f,visibleDouse), progress, Time.unscaledDeltaTime * 1.35f);
            bool visible = progress >= 0 || now - dousedAt < .17f;
            if (extinguishDial.gameObject.activeSelf != visible) extinguishDial.gameObject.SetActive(visible);
            if (!visible) return;
            extinguishDial.SetFace(KitchenEventDial.Face.Extinguish, KitchenEventKind.None, Color.white, progress < 0 ? 1f : visibleDouse);
            ShakeDouseDial(extinguishDial.rectTransform, now - lastTapAt);
        }

        internal static void ShakeDouseDial(RectTransform rect, float secondsSinceTap)
        {
            float t = Mathf.Clamp01(secondsSinceTap / .16f);
            float kick = (1f-t) * (1f-t);
            rect.anchoredPosition = kick * new Vector2(Mathf.Cos(t*13.5f)*4f, Mathf.Sin(t*17f)*2.5f);
            rect.localRotation = Quaternion.Euler(0f,0f,-2f*kick*Mathf.Cos(t*13.5f));
        }

        void AlignEventHeads()
        {
            if (eventLayer == null || !eventLayer.gameObject.activeInHierarchy) return;
            float age = Time.unscaledTime - eventAnnouncedAt;
            var camera = hitCamera != null ? hitCamera : Camera.main;
            float pop = Mathf.Clamp01(age / .32f);
            float lift = Mathf.Sin(pop * Mathf.PI) * 14f + pop * 5f;
            float alpha = Mathf.Clamp01((CalloutLifetime - age) / .28f);
            for (int i = 0; i < eventHeads.Length; i++)
            {
                var label = eventHeads[i];
                var body = hitBodies != null ? hitBodies[i] : null;
                bool show = displayedEvent != KitchenEventKind.None && age < CalloutLifetime && camera != null && body != null && world != null && world.players[i].respawnAt <= 0
                    && session.State.IsParticipant(i) && !intro;
                Vector3 view = default;
                if (show)
                {
                    Vector3 head = body.transform.TransformPoint(body.center + Vector3.up * (body.size.y * .5f)) + Vector3.up * hitBarClearance;
                    view = camera.WorldToViewportPoint(head);
                    if (i == local)
                    {
                        if (view.z < camera.nearClipPlane) view = new Vector3(.5f, .42f, 1f);
                        view.x = Mathf.Clamp(view.x, .15f, .85f);
                        view.y = Mathf.Clamp(view.y, .18f, .74f);
                    }
                    else show = view.z > 0 && view.x >= 0 && view.x <= 1 && view.y >= 0 && view.y <= 1 && HeadIsVisible(camera.transform.position, head);
                }
                if (label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
                if (!show) continue;
                var rect = eventLayer.rect;
                float halfWidth = label.preferredWidth * .5f + 3;
                float x = Mathf.Clamp((view.x-.5f)*rect.width, rect.xMin+halfWidth, rect.xMax-halfWidth);
                // Keep popups below the score clock, event sign and settings control.
                float topMargin = Mathf.Abs(x) < 240f + halfWidth ? 196f : 102f;
                float y = Mathf.Clamp((view.y-.5f)*rect.height+8f+lift, rect.yMin+95f, rect.yMax-topMargin);
                label.rectTransform.anchoredPosition = new Vector2(x,y);
                float scale = Mathf.Lerp(.70f, 1f, pop) + Mathf.Sin(pop * Mathf.PI) * .20f;
                label.rectTransform.localScale = Vector3.one * scale;
                label.canvasRenderer.SetAlpha(alpha);
            }
        }

        bool HeadIsVisible(Vector3 eye, Vector3 head)
        {
            Vector3 direction = head - eye;
            int n = Physics.RaycastNonAlloc(eye, direction.normalized, eventSightHits, direction.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (StaticObstacle(eventSightHits[i].collider)) return false;
            return true;
        }

        void ReleaseKitchenEventHud()
        {
            Canvas.preWillRenderCanvases -= AlignEventHeads;
            if (eventLayer != null) Destroy(eventLayer.gameObject);
            eventLayer = null;
        }
    }
}
