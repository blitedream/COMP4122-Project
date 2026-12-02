using UnityEngine;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    public sealed class SaladTutorialHud : MonoBehaviour
    {
        static readonly Color Ink = new Color32(24, 49, 43, 255);
        static readonly Color Paper = new Color32(255, 243, 209, 255);
        static readonly Color Gold = new Color32(255, 194, 72, 255);
        static readonly Color Leaf = new Color32(161, 217, 116, 255);
        static readonly Color Muted = new Color32(119, 130, 108, 255);
        static readonly Vector2 TopLeft = new Vector2(0, 1);
        static readonly Vector2 BottomCenter = new Vector2(.5f, 0);

        SaladTutorial lesson;
        Canvas canvas;
        RectTransform canvasRect, ticket, coachPanel, finishPanel, marker;
        Font heading, body;
        Text instruction, dialogue, prompt, portions;
        Image lettuceMark, tomatoMark;

        public void Bind(SaladTutorial owner)
        {
            lesson = owner;
            if (canvas != null) return;

            var root = new GameObject("Salad tutorial HUD", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvasRect = (RectTransform)root.transform;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            body = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            heading = Resources.Load<Font>("LilitaOne-Regular") ?? body;

            BuildMarker();
            BuildTicket();
            BuildCoachPanel();
            BuildFinishPanel();
            Refresh();
        }

        void BuildTicket()
        {
            ticket = Swatch(canvasRect, "Recipe ticket", TopLeft, TopLeft, 18, -18, 236, 116, Paper).rectTransform;
            Swatch(ticket, "Edge", TopLeft, TopLeft, 0, 0, 236, 5, Leaf);
            Label(ticket, "Recipe", 14, -9, 169, 36, "Garden salad", 24, Ink, heading);
            portions = Label(ticket, "Served portions", 186, -12, 36, 30, "", 19, Ink, heading, TextAnchor.MiddleRight);
            Swatch(ticket, "Rule", TopLeft, TopLeft, 14, -47, 208, 1, Muted);
            lettuceMark = IngredientRow("Lettuce", -55);
            tomatoMark = IngredientRow("Tomato", -82);
        }

        Image IngredientRow(string ingredient, float y)
        {
            var box = Swatch(ticket, ingredient + " box", TopLeft, TopLeft, 16, y - 4, 17, 17, Muted);
            var fill = Swatch(box.transform, "Served", TopLeft, TopLeft, 2, -2, 13, 13, Paper);
            Label(ticket, ingredient, 43, y, 156, 26, ingredient, 19, Ink, body);
            return fill;
        }

        void BuildCoachPanel()
        {
            Color green = new Color32(24, 49, 43, 244);
            coachPanel = Swatch(canvasRect, "Chef guidance", Vector2.zero, Vector2.zero, 18, 18, 492, 142, green).rectTransform;
            Swatch(coachPanel, "Edge", TopLeft, TopLeft, 0, 0, 5, 142, Leaf);
            Label(coachPanel, "Speaker", 19, -9, 220, 21, "CHEF BUN", 16, Leaf, heading);
            Label(coachPanel, "Menu shortcut", 344, -9, 130, 22, "[Esc]  Menu", 17, Paper, body, TextAnchor.MiddleRight);
            instruction = Label(coachPanel, "Step", 18, -31, 456, 32, "", 27, Paper, heading);
            dialogue = Label(coachPanel, "Chef line", 19, -63, 454, 45, "", 18, Color.white, body);
            prompt = Label(coachPanel, "Action", 19, -110, 460, 24, "", 18, Gold, heading);
        }

        void BuildFinishPanel()
        {
            finishPanel = Swatch(canvasRect, "Salad served", BottomCenter, BottomCenter, 0, 22, 460, 160, Paper).rectTransform;
            Swatch(finishPanel, "Edge", TopLeft, TopLeft, 0, 0, 460, 6, Leaf);
            Label(finishPanel, "Result", 18, -14, 424, 48, "Salad served!", 37, Ink, heading, TextAnchor.MiddleCenter);
            Label(finishPanel, "Dish", 20, -62, 420, 27, "Lettuce + tomato", 21, Ink, body, TextAnchor.MiddleCenter);
            AddAction("Replay lesson", 24, Gold, () => lesson.RestartLesson());
            AddAction("Main menu", 238, Color.white, () => lesson.ExitLesson());
            finishPanel.gameObject.SetActive(false);
        }

        void AddAction(string name, float x, Color faceColor, UnityEngine.Events.UnityAction action)
        {
            var edge = Swatch(finishPanel, name, TopLeft, TopLeft, x, -101, 198, 42, Ink);
            edge.raycastTarget = true;
            var face = Swatch(edge.transform, "Face", TopLeft, TopLeft, 2, -2, 194, 35, faceColor);
            Label(face.transform, "Label", 0, 0, 194, 35, name, 21, Ink, heading, TextAnchor.MiddleCenter);
            var button = edge.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.highlightedColor = new Color(.91f, .94f, .83f);
            colors.pressedColor = new Color(.79f, .79f, .68f);
            button.colors = colors;
            button.onClick.AddListener(() => { KitchenAudio.PlayUiClick(); action(); });
        }

        void BuildMarker()
        {
            marker = new GameObject("Current station", typeof(RectTransform)).GetComponent<RectTransform>();
            marker.SetParent(canvasRect, false);
            Place(marker, Vector2.zero, new Vector2(.5f,.5f), 0, 0, 30, 24);
            var center = new Vector2(.5f,.5f);
            for (int i = -1; i <= 1; i += 2)
            {
                var outline = Swatch(marker, "Chevron", center, center, i * 6, 0, 22, 9, Ink);
                outline.rectTransform.localRotation = Quaternion.Euler(0, 0, i * 41);
                Swatch(outline.transform, "Gold", center, center, 0, 0, 16, 4, Gold);
            }
        }

        void LateUpdate()
        {
            if (canvas != null && lesson != null) Refresh();
        }

        void Refresh()
        {
            canvas.enabled = !lesson.Paused;
            if (!canvas.enabled) return;
            bool playing = !lesson.Complete;
            ticket.gameObject.SetActive(playing);
            coachPanel.gameObject.SetActive(playing);
            finishPanel.gameObject.SetActive(!playing);
            marker.gameObject.SetActive(playing && lesson.Target != null);
            if (!playing) return;

            int served = (lesson.LettuceServed ? 1 : 0) + (lesson.TomatoServed ? 1 : 0);
            portions.text = served == 0 ? "0/2" : served == 1 ? "1/2" : "2/2";
            lettuceMark.color = lesson.LettuceServed ? Ink : Paper;
            tomatoMark.color = lesson.TomatoServed ? Ink : Paper;
            instruction.text = lesson.Instruction;
            dialogue.text = lesson.CoachLine;
            prompt.text = lesson.Prompt;
            if (marker.gameObject.activeSelf) TrackStation();
        }

        void TrackStation()
        {
            var camera = Camera.main;
            if (camera == null) { marker.gameObject.SetActive(false); return; }
            Vector3 spot = lesson.Target.position + Vector3.up * .6f;
            Vector3 viewport = camera.WorldToViewportPoint(spot);
            Vector2 size = canvasRect.rect.size;
            Vector2 center = size * .5f;
            Vector2 offset = Vector2.Scale(new Vector2(viewport.x - .5f, viewport.y - .5f), size);
            if (viewport.z < 0f) offset = -offset;
            // Clamp a direction behind the camera to the edge, including targets directly behind.
            Vector2 extents = center - new Vector2(25f, 28f);
            float ratio = Mathf.Max(Mathf.Abs(offset.x) / extents.x, Mathf.Abs(offset.y) / extents.y);
            bool offscreen = ratio > 1f || viewport.z <= 0;
            if (offscreen) offset = ratio > .001f ? offset / ratio : Vector2.down * extents.y;
            marker.anchoredPosition = center + offset;
            marker.localRotation = offscreen
                ? Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.down, offset))
                : Quaternion.identity;
        }

        static Image Swatch(Transform parent, string name, Vector2 anchor, Vector2 pivot,
            float x, float y, float width, float height, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            Place(image.rectTransform, anchor, pivot, x, y, width, height);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Text Label(Transform parent, string name, float x, float y, float width, float height,
            string value, int size, Color color, Font font, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            Place(text.rectTransform, TopLeft, TopLeft, x, y, width, height);
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
