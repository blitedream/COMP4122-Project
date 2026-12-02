using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace KitchenRumble.Pvp
{
    public sealed class PvpLobbyView : MonoBehaviour
    {
        public RawImage logo;
        public InputField address;
        public Button soloButton, hostButton, joinButton;
        PvpSession session;
        GameObject creditsPanel;
        public bool CreditsVisible => creditsPanel != null && creditsPanel.activeInHierarchy;
        public void CloseCredits() => creditsPanel.SetActive(false);

        public void Bind(PvpSession owner)
        {
            session = owner;
            if (logo.texture == null) logo.texture = Resources.Load<Texture2D>("KitchenRumbleLogo");
            if (logo.texture != null)
            {
                var fitter = logo.GetComponent<AspectRatioFitter>() ?? logo.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
                fitter.aspectRatio = (float)logo.texture.width / logo.texture.height;
            }
            address.targetGraphic = address.GetComponent<Image>();
            soloButton.onClick.AddListener(() => { KitchenAudio.PlayUiClick(); session.StartSolo(); });
            hostButton.onClick.AddListener(() => { KitchenAudio.PlayUiClick(); session.OpenRoom(true); });
            joinButton.onClick.AddListener(() => { KitchenAudio.PlayUiClick(); session.OpenRoom(false); });
            address.onValueChanged.AddListener(session.SetAddress);
            if (FindFirstObjectByType<EventSystem>() == null)
                new GameObject("Lobby Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var background = transform.Find("Lobby Background");
            if (background != null) background.gameObject.SetActive(false);
            address.gameObject.SetActive(false);
            Dress();
            creditsPanel = PvpCredits.AttachLobby(transform);
        }

        void Dress()
        {
            var existing = transform.Find("Lobby Card");
            if (existing != null) Destroy(existing.gameObject);
            logo.transform.SetParent(transform, false);
            address.transform.SetParent(transform, false);
            soloButton.transform.SetParent(transform, false);
            hostButton.transform.SetParent(transform, false);
            joinButton.transform.SetParent(transform, false);
            var fitter = logo.GetComponent<AspectRatioFitter>();
            if (fitter != null) fitter.enabled = false;
            float aspect = logo.texture != null && logo.texture.height > 0 ? (float)logo.texture.width / logo.texture.height : 1.9f;
            float logoW = 520f;
            float logoH = logoW / aspect;
            if (logoH > 240f) { logoH = 240f; logoW = logoH * aspect; }
            var logoRect = logo.rectTransform;
            logoRect.anchorMin = logoRect.anchorMax = new Vector2(0.5f, 1f);
            logoRect.pivot = new Vector2(0.5f, 1f);
            logoRect.sizeDelta = new Vector2(logoW, logoH);
            logoRect.anchoredPosition = new Vector2(0f, -12f);
            logoRect.localRotation = Quaternion.identity;
            logoRect.localScale = Vector3.one;
            logo.color = Color.white;
            logo.raycastTarget = false;

            var caption = transform.Find("Address Caption");
            if (caption != null) caption.gameObject.SetActive(false);
            var field = address.GetComponent<Image>();
            field.sprite = null;
            field.color = new Color(0f, 0f, 0f, 0.5f);
            if (address.textComponent != null)
            {
                address.textComponent.font = MarkFont();
                address.textComponent.fontStyle = FontStyle.Normal;
                address.textComponent.color = new Color(0.98f, 0.95f, 0.88f);
                address.textComponent.fontSize = 54;
                address.textComponent.alignment = TextAnchor.MiddleCenter;
                address.textComponent.horizontalOverflow = HorizontalWrapMode.Overflow;
                address.textComponent.verticalOverflow = VerticalWrapMode.Overflow;
                Edge(address.textComponent);
                Tilt(field.gameObject);
                Tilt(address.textComponent.gameObject);
            }
            Paint(soloButton, new Color(1f, 0.78f, 0.28f));
            Paint(hostButton, new Color(0.98f, 0.95f, 0.88f));
            Paint(joinButton, new Color(0.98f, 0.95f, 0.88f));
            const float buttonH = 124f;
            const float gap = 28f;
            const float fieldH = 104f;
            float logoLeft = (1280f - logoW) * 0.5f;
            float width = Mathf.Min(480f, logoLeft - 56f);
            float y = (fieldH + buttonH * 3f + gap * 3f) * 0.5f - fieldH * 0.5f;
            Park(address.GetComponent<RectTransform>(), new Vector2(width, fieldH), y);
            var tutorial = MakeButton(transform, "Salad Tutorial Button", "SALAD TUTORIAL", 0f);
            Paint(tutorial, new Color(.83f, .95f, .61f));
            var tutorialLabel = tutorial.GetComponentInChildren<Text>();
            tutorialLabel.fontSize = 46;
            // LobbyTilt projects each vertex inside the label rectangle, including the outline.
            // Give this longer title enough space before applying the same tilt as the other entries.
            float tutorialWidth = Mathf.Max(width, Mathf.Ceil(tutorialLabel.preferredWidth) + 52f);
            Park(tutorial.GetComponent<RectTransform>(), new Vector2(tutorialWidth, fieldH), y);
            var tutorialOutline = tutorialLabel.GetComponent<Outline>();
            tutorialOutline.effectColor = new Color32(27, 37, 26, 255);
            tutorialOutline.effectDistance = new Vector2(3.5f, -3.5f);
            Tilt(tutorialLabel.gameObject);
            tutorial.onClick.AddListener(() => { KitchenAudio.PlayUiClick(); session.StartSaladTutorial(); });
            y -= fieldH * 0.5f + gap + buttonH * 0.5f;
            Park(soloButton.GetComponent<RectTransform>(), new Vector2(width, buttonH), y);
            y -= buttonH + gap;
            Park(hostButton.GetComponent<RectTransform>(), new Vector2(width, buttonH), y);
            y -= buttonH + gap;
            Park(joinButton.GetComponent<RectTransform>(), new Vector2(width, buttonH), y);
            var soloLabel = soloButton.GetComponentInChildren<Text>();
            var hostLabel = hostButton.GetComponentInChildren<Text>();
            var joinLabel = joinButton.GetComponentInChildren<Text>();
            if (soloLabel != null) Tilt(soloLabel.gameObject);
            if (hostLabel != null) { hostLabel.text = "HOST GAME"; Tilt(hostLabel.gameObject); }
            if (joinLabel != null) { joinLabel.text = "JOIN GAME"; Tilt(joinLabel.gameObject); }
        }

        static void Park(RectTransform rect, Vector2 size, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(36f, y);
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
        }

        static Font markFont;
        static Font MarkFont()
        {
            if (markFont != null) return markFont;
            markFont = Resources.Load<Font>("LilitaOne-Regular");
            if (markFont == null) markFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return markFont;
        }

        static void Tilt(GameObject go)
        {
            if (go.GetComponent<LobbyTilt>() == null) go.AddComponent<LobbyTilt>();
        }

        static void Paint(Button button, Color ink)
        {
            var image = button.GetComponent<Image>();
            image.sprite = null;
            image.color = new Color(1f, 1f, 1f, 0f);
            var colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.pressedColor = colors.selectedColor = Color.white;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            var label = button.GetComponentInChildren<Text>();
            if (label == null) return;
            label.font = MarkFont();
            label.fontStyle = FontStyle.Normal;
            label.color = ink;
            label.fontSize = 62;
            if (button.GetComponent<LobbyHover>() == null) button.gameObject.AddComponent<LobbyHover>();
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            Edge(label);
        }

        static void Edge(Text label)
        {
            var outline = label.GetComponent<Outline>() ?? label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.04f, 0.13f, 0.12f, 0.95f);
            outline.effectDistance = new Vector2(2.4f, -2.4f);
        }

        static Text NewText(Transform parent, string name, string value, int size, Color color, TextAnchor align)
        {
            var text = Element<Text>(parent, name, new Vector2(280f, 22f), Vector2.zero);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = align;
            text.color = color;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        void Update()
        {
            if (session != null) GetComponent<Canvas>().enabled = !session.Manager.IsListening && !session.State.aborted;
        }

        public static PvpLobbyView Create()
        {
            var root = new GameObject("PvpLobby", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            var background = Element<Image>(root.transform, "Lobby Background", Vector2.zero, Vector2.zero);
            background.color = new Color(.08f, .13f, .12f, 1);
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            var view = root.AddComponent<PvpLobbyView>();
            view.logo = Element<RawImage>(root.transform, "Kitchen Rumble Logo", new Vector2(380, 210), new Vector2(0, 190));
            view.logo.texture = Resources.Load<Texture2D>("KitchenRumbleLogo");
            view.logo.raycastTarget = false;
            var fieldImage = Element<Image>(root.transform, "Room Address", new Vector2(300, 36), new Vector2(0, 35));
            view.address = fieldImage.gameObject.AddComponent<InputField>();
            var fieldText = Label(fieldImage.transform, "Address Text", "127.0.0.1");
            fieldText.color = Color.black;
            view.address.targetGraphic = fieldImage;
            view.address.textComponent = fieldText;
            view.address.text = "127.0.0.1";
            view.soloButton = MakeButton(root.transform, "Solo Button", "SOLO VS AI", -25);
            view.hostButton = MakeButton(root.transform, "Host Button", "HOST GAME", -85);
            view.joinButton = MakeButton(root.transform, "Join Button", "JOIN GAME", -145);
            return view;
        }

        static Button MakeButton(Transform parent, string name, string text, float y)
        {
            var image = Element<Image>(parent, name, new Vector2(300, 44), new Vector2(0, y));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Label(image.transform, "Label", text);
            return button;
        }

        static Text Label(Transform parent, string name, string value)
        {
            var text = Element<Text>(parent, name, Vector2.zero, Vector2.zero);
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(10, 0);
            rect.offsetMax = new Vector2(-10, 0);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 20;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.black;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        static T Element<T>(Transform parent, string name, Vector2 size, Vector2 position) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(T));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return go.GetComponent<T>();
        }
    }

    public sealed class LobbyHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        Text label;
        float shown = 1f;
        float goal = 1f;

        void Awake() { label = GetComponentInChildren<Text>(); }

        public void OnPointerEnter(PointerEventData eventData) { goal = 1.18f; }

        public void OnPointerExit(PointerEventData eventData) { goal = 1f; }

        void Update()
        {
            if (label == null) return;
            shown = Mathf.Lerp(shown, goal, 1f - Mathf.Exp(-14f * Time.deltaTime));
            label.rectTransform.localScale = new Vector3(shown, shown, 1f);
        }
    }

    public sealed class LobbyTilt : BaseMeshEffect
    {
        const float Angle = 26f * Mathf.Deg2Rad;
        const float Depth = 2.15f;

        public override void ModifyMesh(VertexHelper vh)
        {
            var area = graphic.rectTransform.rect;
            float width = area.width;
            if (width < 1f || vh.currentVertCount == 0) return;
            float sin = Mathf.Sin(Angle);
            float cos = Mathf.Cos(Angle);
            float left = area.xMin;
            var vert = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vert, i);
                float u = Mathf.Clamp01((vert.position.x - left) / width);
                float denom = 1f + u * sin / Depth;
                vert.position.x = left + u * width * cos / denom;
                vert.position.y /= denom;
                vh.SetUIVertex(vert, i);
            }
        }
    }
}

