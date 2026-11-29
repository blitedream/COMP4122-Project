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
            soloButton.onClick.AddListener(() => session.StartSolo());
            hostButton.onClick.AddListener(() => session.EnterPractice());
            joinButton.onClick.AddListener(() => session.EnterPractice());
            address.onValueChanged.AddListener(session.SetAddress);
            if (FindFirstObjectByType<EventSystem>() == null)
                new GameObject("Lobby Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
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
}

