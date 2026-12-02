using UnityEngine;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    public sealed partial class PvpGame
    {
        const float CalloutLifetime = 2.4f;
        RectTransform eventLayer;
        RawImage eventAccent;
        Text eventTitle, eventClock;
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

            var sign = Panel(eventLayer, "Event timer", new Color32(35, 56, 47, 248), 251, 46);
            sign.anchorMin = sign.anchorMax = sign.pivot = Vector2.up;
            sign.anchoredPosition = new Vector2(16, -16);
            eventAccent = Image(sign, "Event color", 5, 34, Color.white);
            var stripe = eventAccent.rectTransform;
            stripe.anchorMin = stripe.anchorMax = stripe.pivot = new Vector2(0, .5f);
            stripe.anchoredPosition = new Vector2(6, 0);
            var font = Resources.Load<Font>("LilitaOne-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            eventTitle = ScoreText(sign, "Event", "", font, 24);
            var title = eventTitle.rectTransform;
            title.anchorMin = title.anchorMax = title.pivot = new Vector2(0, .5f);
            title.anchoredPosition = new Vector2(21, 0);
            title.sizeDelta = new Vector2(168, 38);
            eventTitle.alignment = TextAnchor.MiddleLeft;

            eventClock = ScoreText(sign, "Time remaining", "", font, 25);
            var clock = eventClock.rectTransform;
            clock.anchorMin = clock.anchorMax = clock.pivot = new Vector2(1, .5f);
            clock.anchoredPosition = new Vector2(-14, 0);
            clock.sizeDelta = new Vector2(52, 38);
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

        void DrawKitchenEventHud(KitchenEventKind kind, int secondsLeft, int ordinal)
        {
            if (Application.isBatchMode || hudRoot == null) return;
            if (kind == KitchenEventKind.None || secondsLeft <= 0 || !session.State.running || RoundOver)
            {
                if (eventLayer != null && eventLayer.gameObject.activeSelf) eventLayer.gameObject.SetActive(false);
                displayedEvent = KitchenEventKind.None;
                return;
            }
            if (eventLayer == null) BuildKitchenEventHud();
            if (!eventLayer.gameObject.activeSelf) eventLayer.gameObject.SetActive(true);
            if (displayedEvent != kind || displayedEventRound != ordinal)
            {
                displayedEvent = kind;
                displayedEventRound = ordinal;
                eventAnnouncedAt = Time.unscaledTime;
                var style = EventStyle(kind);
                eventTitle.text = style.title;
                eventClock.color = eventAccent.color = style.accent;
                foreach (var label in eventHeads)
                {
                    label.text = style.title + "!";
                    label.color = style.accent;
                }
            }
            if (displayedEventSeconds != secondsLeft)
            {
                displayedEventSeconds = secondsLeft;
                eventClock.text = secondsLeft + "s";
            }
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
                bool show = age < CalloutLifetime && camera != null && body != null && world != null && world.players[i].respawnAt <= 0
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
