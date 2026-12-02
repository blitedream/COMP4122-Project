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
        static readonly Vector2 TopRight = Vector2.one;

        SaladTutorial lesson;
        Canvas canvas;
        RectTransform canvasRect, ticket, coachPanel, finishPanel, marker;
        Font heading, body;
        Text instruction, dialogue, prompt, chapter, stepCount, portions;
        RectTransform stepProgress;
        int shownStep = -1;
        Image lettuceMark, tomatoMark;

        public void Bind(SaladTutorial owner)
        {
            lesson = owner;
            if (canvas != null) return;

            var root = new GameObject("Tutorial HUD", typeof(RectTransform), typeof(Canvas),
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
            ticket = Swatch(canvasRect, "Salad order", TopRight, TopRight, -18, -18, 188, 94, Ink).rectTransform;
            var inner = Swatch(ticket, "Paper", TopLeft, TopLeft, 3, -3, 182, 88, Paper);
            Label(inner.transform, "Order", 10, -2, 120, 26, "Garden salad", 21, Ink, heading);
            portions = Label(inner.transform, "Portions", 132, -2, 39, 26, "", 18, Ink, heading, TextAnchor.MiddleRight);
            Swatch(inner.transform, "Rule", TopLeft, TopLeft, 11, -31, 160, 1, Muted);
            lettuceMark = IngredientRow(inner.transform, "Lettuce", -38);
            tomatoMark = IngredientRow(inner.transform, "Tomato", -62);
        }

        Image IngredientRow(Transform parent, string ingredient, float y)
        {
            var box = Swatch(parent, ingredient + " box", TopLeft, TopLeft, 12, y - 3, 15, 15, Ink);
            var fill = Swatch(box.transform, "Portion", TopLeft, TopLeft, 2, -2, 11, 11, Paper);
            Label(parent, ingredient, 35, y, 127, 22, ingredient, 18, Ink, body);
            return fill;
        }

        void BuildCoachPanel()
        {
            coachPanel = Swatch(canvasRect, "Coach guidance", Vector2.zero, Vector2.zero, 18, 18, 464, 153, Ink).rectTransform;
            Swatch(coachPanel, "Paper", TopLeft, TopLeft, 3, -30, 458, 119, Paper);
            chapter = Label(coachPanel, "Chapter", 13, -2, 348, 27, "", 17, Leaf, heading);
            stepCount = Label(coachPanel, "Lesson step", 352, -2, 97, 27, "", 17, Paper, heading, TextAnchor.MiddleRight);
            instruction = Label(coachPanel, "Objective", 14, -33, 436, 31, "", 26, Ink, heading);
            dialogue = Label(coachPanel, "Coach line", 15, -64, 434, 43, "", 17, Ink, body);
            var key = Swatch(coachPanel, "Control strip", TopLeft, TopLeft, 3, -111, 458, 38, new Color32(246, 222, 161, 255));
            prompt = Label(key.transform, "Action", 12, -1, 433, 36, "", 19, Ink, heading);
            stepProgress = Swatch(coachPanel, "Lesson progress", TopLeft, TopLeft, 0, -150, 0, 3, Gold).rectTransform;
        }

        void BuildFinishPanel()
        {
            finishPanel = Swatch(canvasRect, "Tutorial complete", BottomCenter, BottomCenter, 0, 22, 460, 160, Paper).rectTransform;
            Swatch(finishPanel, "Edge", TopLeft, TopLeft, 0, 0, 460, 6, Leaf);
            Label(finishPanel, "Result", 18, -14, 424, 48, "Training complete!", 37, Ink, heading, TextAnchor.MiddleCenter);
            Label(finishPanel, "Dish", 20, -62, 420, 27, "In a match, serve all four burger ingredients for 1 credit.", 17, Ink, body, TextAnchor.MiddleCenter);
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
            ticket.gameObject.SetActive(playing && (lesson.Chapter == "Salad" || lesson.LettuceServed && !lesson.TomatoServed));
            coachPanel.gameObject.SetActive(playing);
            finishPanel.gameObject.SetActive(!playing);
            marker.gameObject.SetActive(playing && lesson.Target != null);
            if (!playing) return;

            if (shownStep != lesson.StepNumber)
            {
                shownStep = lesson.StepNumber;
                int total = Mathf.Max(1, lesson.StepCount);
                chapter.text = "CHEF LETTUCE   /   " + lesson.Chapter;
                stepCount.text = shownStep + " / " + total;
                stepProgress.sizeDelta = new Vector2(coachPanel.rect.width * Mathf.Clamp01(shownStep / (float)total), 3f);
            }
            int served = (lesson.LettuceServed ? 1 : 0) + (lesson.TomatoServed ? 1 : 0);
            portions.text = served == 0 ? "0/2" : served == 1 ? "1/2" : "2/2";
            lettuceMark.color = lesson.LettuceServed ? new Color32(115, 169, 65, 255) : Paper;
            tomatoMark.color = lesson.TomatoServed ? new Color32(223, 74, 54, 255) : Paper;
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
            var position = center + offset;
            if (position.x < coachPanel.anchoredPosition.x + coachPanel.rect.width + 15f)
                position.y = Mathf.Max(position.y, coachPanel.anchoredPosition.y + coachPanel.rect.height + 13f);
            marker.anchoredPosition = position;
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
