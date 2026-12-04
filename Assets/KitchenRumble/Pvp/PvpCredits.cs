using UnityEngine;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    /// <summary>In-game credits. The lobby button opens the full CC BY 4.0 attribution.</summary>
    public static class PvpCredits
    {
        public const string MusicTitle = "\u201CBumbly March\u201D \u2014 Kevin MacLeod (incompetech.com)";
        public const string LicenseLine = "Licensed under Creative Commons: By Attribution 4.0";
        public const string LicenseUrl = "https://creativecommons.org/licenses/by/4.0/";
        public const string ShortLine = "Music: \u201CBumbly March\u201D \u2014 Kevin MacLeod (incompetech.com) \u00B7 CC BY 4.0";

        public const string FullText =
            "CREDITS\n\n" +
            "MUSIC\n" +
            MusicTitle + "\n" +
            LicenseLine + "\n" +
            LicenseUrl + "\n" +
            "Lobby loop edited with a tail-to-head crossfade.\n\n" +
            "SOUND DESIGN\n" +
            "Meat Your Maker \u2014 original procedural sound effects\n\n" +
            "Click CLOSE to return.";

        public static GameObject AttachLobby(Transform lobbyRoot)
        {
            if (lobbyRoot == null) return null;
            var existing = lobbyRoot.Find("Credits Panel");
            if (existing != null) return existing.gameObject;
            var font = Resources.Load<Font>("LilitaOne-Regular");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var buttonObject = new GameObject("Credits", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(lobbyRoot, false);
            var rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.sizeDelta = new Vector2(170f, 46f);
            rect.anchoredPosition = new Vector2(-24f, 24f);
            var image = buttonObject.GetComponent<Image>();
            image.color = new Color(.04f, .10f, .09f, .78f);
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(buttonObject.transform, false);
            var labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 4f);
            labelRect.offsetMax = new Vector2(-8f, -4f);
            var label = labelObject.GetComponent<Text>();
            label.font = font;
            label.fontSize = 26;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(1f, .94f, .80f);
            label.raycastTarget = false;
            label.text = "CREDITS";
            var outline = labelObject.AddComponent<Outline>();
            outline.effectColor = new Color(.03f, .10f, .09f, .95f);
            outline.effectDistance = new Vector2(1.6f, -1.6f);

            var footerObject = new GameObject("Music credit", typeof(RectTransform), typeof(Text));
            footerObject.transform.SetParent(lobbyRoot, false);
            var footerRect = footerObject.GetComponent<RectTransform>();
            footerRect.anchorMin = footerRect.anchorMax = new Vector2(.5f, 0f);
            footerRect.pivot = new Vector2(.5f, 0f);
            footerRect.sizeDelta = new Vector2(900f, 24f);
            footerRect.anchoredPosition = new Vector2(0f, 8f);
            var footer = footerObject.GetComponent<Text>();
            footer.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            footer.fontSize = 13;
            footer.alignment = TextAnchor.MiddleCenter;
            footer.color = new Color(1f, .94f, .80f, .58f);
            footer.raycastTarget = false;
            footer.text = ShortLine;

            var panelObject = new GameObject("Credits Panel", typeof(RectTransform), typeof(Image));
            panelObject.transform.SetParent(lobbyRoot, false);
            var panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            var panelImage = panelObject.GetComponent<Image>();
            panelImage.color = new Color(.03f, .07f, .06f, .94f);
            var panelButton = panelObject.AddComponent<Button>();
            panelButton.targetGraphic = panelImage;
            panelButton.transition = Selectable.Transition.None;

            var titleObject = new GameObject("Credit text", typeof(RectTransform), typeof(Text));
            titleObject.transform.SetParent(panelObject.transform, false);
            var titleRect = titleObject.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(.5f, .5f);
            titleRect.anchorMax = new Vector2(.5f, .5f);
            titleRect.sizeDelta = new Vector2(1000f, 440f);
            titleRect.anchoredPosition = new Vector2(0f, 22f);
            var body = titleObject.GetComponent<Text>();
            body.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            body.fontSize = 26;
            body.lineSpacing = 1.18f;
            body.alignment = TextAnchor.MiddleCenter;
            body.color = new Color(1f, .95f, .84f);
            body.raycastTarget = false;
            body.text = FullText;

            var closeObject = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
            closeObject.transform.SetParent(panelObject.transform, false);
            var closeRect = closeObject.GetComponent<RectTransform>();
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(.5f, 0f);
            closeRect.pivot = new Vector2(.5f, 0f);
            closeRect.sizeDelta = new Vector2(180f, 48f);
            closeRect.anchoredPosition = new Vector2(0f, 52f);
            var closeImage = closeObject.GetComponent<Image>();
            closeImage.color = new Color(1f, .78f, .28f, 1f);
            var closeButton = closeObject.GetComponent<Button>();
            closeButton.targetGraphic = closeImage;
            var closeLabel = new GameObject("Label", typeof(RectTransform), typeof(Text));
            closeLabel.transform.SetParent(closeObject.transform, false);
            var closeLabelRect = closeLabel.GetComponent<RectTransform>();
            closeLabelRect.anchorMin = Vector2.zero;
            closeLabelRect.anchorMax = Vector2.one;
            closeLabelRect.offsetMin = Vector2.zero;
            closeLabelRect.offsetMax = Vector2.zero;
            var closeText = closeLabel.GetComponent<Text>();
            closeText.font = font;
            closeText.fontSize = 26;
            closeText.alignment = TextAnchor.MiddleCenter;
            closeText.color = new Color(.12f, .20f, .17f);
            closeText.raycastTarget = false;
            closeText.text = "CLOSE";

            panelObject.SetActive(false);
            button.onClick.AddListener(() =>
            {
                KitchenAudio.PlayUiClick();
                panelObject.SetActive(true);
                panelObject.transform.SetAsLastSibling();
            });
            closeButton.onClick.AddListener(() =>
            {
                KitchenAudio.PlayUiClick();
                panelObject.SetActive(false);
            });
            panelButton.onClick.AddListener(() => panelObject.SetActive(false));
            return panelObject;
        }
    }
}
