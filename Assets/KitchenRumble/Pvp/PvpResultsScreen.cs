using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KitchenRumble.Pvp
{
    // Results screen: dim the kitchen, reveal the four players row by row on the four result
    // stingers, then pop the win/lose title.
    // Beat source: KitchenAudio.ResultRoutine (.14s delay, then one layer every .17s, then
    // .24s after the fourth layer the win stinger plays).
    public sealed partial class PvpGame
    {
        const float ResultFirstBeat = 0.14f;
        const float ResultRowBeat = 0.17f;
        const float ResultTitleAt = 1.08f;
        // Debug key: pressing F10 on the server ends the round immediately and jumps to the
        // results screen. Editor only, so submitted builds ignore F10 entirely.
#if UNITY_EDITOR
        static bool debugSkipRound = true;
#else
        static bool debugSkipRound = false;
#endif

        RectTransform resultRoot;
        RectTransform resultCard;
        CanvasGroup resultFade;
        CanvasGroup resultTitleFade;
        Text resultTitle;
        Text resultSubtitle;

        readonly CanvasGroup[] rowFade = new CanvasGroup[4];
        readonly RectTransform[] rowRect = new RectTransform[4];
        readonly bool[] rowRevealed = new bool[4];
        readonly float[] rowAt = new float[4];
        readonly float[] rowY = new float[4];

        readonly int[] resultRoles = new int[4];
        int resultField, resultWinner = -2;
        float resultAt;
        bool resultHooked;
        public bool RoundOver => session.State.running && ((world != null && (world.over || world.winner >= 0)) ||
            (net.IsServer && session.Rules != null && session.Rules.MatchOver));
        static Sprite resultPanelSprite;
        static readonly string[] ResultNames = { "BUN", "PATTY", "CHEESE", "TOMATO" };

        void UpdateResults()
        {
            bool over = world != null && local >= 0 && (world.over || world.winner >= 0);
            if (!over)
            {
                if (debugSkipRound && net.IsServer && session.Rules != null && !session.Rules.MatchOver
                    && Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame)
                    session.Rules.Tick(double.MaxValue);
                HideResults();
                return;
            }
            if (resultRoot == null)
            {
                BuildResults();
                if (resultRoot == null) return;
            }
            if (!resultRoot.gameObject.activeSelf) resultRoot.gameObject.SetActive(true);

            float now = Time.unscaledTime;
            float t = now - resultAt;
            resultFade.alpha = Mathf.Clamp01(t / 0.25f);
            float cardScale = 0.93f + 0.07f * Pop(Mathf.Clamp01(t / 0.32f));
            resultCard.localScale = new Vector3(cardScale, cardScale, 1f);

            for (int i = 0; i < resultField; i++)
            {
                // Timer fallback so every row still lights up even when the stingers never play
                // (no audio device, or a draw).
                if (!rowRevealed[i] && t >= ResultFirstBeat + i * ResultRowBeat + 0.30f) RevealRow(i, now);
                CanvasGroup fade = rowFade[i];
                if (fade == null) continue;
                if (!rowRevealed[i]) { fade.alpha = 0f; continue; }
                float u = Mathf.Clamp01((now - rowAt[i]) / 0.22f);
                float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                fade.alpha = ease;
                rowRect[i].anchoredPosition = new Vector2(-26f * (1f - ease), rowY[i]);
            }

            float titleAge = t - ResultTitleAt;
            float titleIn = Mathf.Clamp01(titleAge / 0.34f);
            resultTitleFade.alpha = titleIn;
            float titlePop = Mathf.Max(0.02f, Pop(titleIn));
            resultTitle.transform.localScale = new Vector3(titlePop, titlePop, 1f);
            float subIn = Mathf.Clamp01((titleAge - 0.16f) / 0.30f);
            resultSubtitle.color = new Color(0.98f, 0.95f, 0.88f, 0.65f * subIn);
        }

        void RevealRow(int i, float now)
        {
            if (i < 0 || i >= 4 || rowFade[i] == null) return;
            rowRevealed[i] = true;
            rowAt[i] = now;
        }

        void ResultBeat(int layer)
        {
            RevealRow(layer, Time.unscaledTime);
        }

        void HideResults()
        {
            UnhookResultBeats();
            if (resultRoot != null && resultRoot.gameObject.activeSelf) resultRoot.gameObject.SetActive(false);
        }

        void UnhookResultBeats()
        {
            if (!resultHooked) return;
            KitchenAudio.ResultLayerPlayed -= ResultBeat;
            resultHooked = false;
        }

        void ReleaseResults()
        {
            UnhookResultBeats();
            if (resultRoot != null) Destroy(resultRoot.gameObject);
            resultRoot = null;
            resultCard = null;
            resultFade = null;
            resultTitleFade = null;
            resultTitle = null;
            resultSubtitle = null;
            for (int i = 0; i < 4; i++)
            {
                rowFade[i] = null;
                rowRect[i] = null;
                rowRevealed[i] = false;
                rowAt[i] = 0f;
            }
        }

        void BuildResults()
        {
            if (world == null || world.players == null) return;
            EnsureWhitePixel();
            resultField = 0;
            for (int role = 0; role < resultRoles.Length; role++)
                if (session.State.IsParticipant(role)) resultRoles[resultField++] = role;
            resultWinner = world.winner;
            resultAt = Time.unscaledTime;
            for (int i = 0; i < 4; i++) { rowRevealed[i] = false; rowAt[i] = 0f; }

            var rootObject = new GameObject("Match Results", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = rootObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = rootObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            resultRoot = rootObject.GetComponent<RectTransform>();
            resultFade = rootObject.GetComponent<CanvasGroup>();
            resultFade.alpha = 0f;
            resultFade.interactable = false;
            resultFade.blocksRaycasts = false;

            // Full-screen dim so the kitchen drops into the background and the card takes focus.
            var backdrop = Image(resultRoot, "Backdrop", 1280f, 720f, new Color(0.03f, 0.05f, 0.05f, 0.78f));
            Stretch(backdrop.rectTransform);

            // Cream outer frame and dark green card face, matching the cel palette of the kitchen.
            resultCard = Panel(resultRoot, "Frame", new Color(0.98f, 0.95f, 0.88f, 0.95f), 900f, 560f);
            Place(resultCard, new Vector2(0.5f, 0.5f), new Vector2(900f, 560f), new Vector2(0f, 10f));
            var body = Panel(resultCard, "Card", new Color(0.10f, 0.17f, 0.15f, 1f), 888f, 548f);
            Place(body, new Vector2(0.5f, 0.5f), new Vector2(888f, 548f), Vector2.zero);

            var kicker = ResultText(body, "Kicker", "ROUND OVER", 20, new Color(0.98f, 0.95f, 0.88f, 0.55f), TextAnchor.MiddleCenter);
            Place(kicker.rectTransform, new Vector2(0.5f, 1f), new Vector2(600f, 26f), new Vector2(0f, -28f));

            string title = "IT'S A DRAW!";
            if (resultWinner >= 0) title = resultWinner == local ? "YOU WIN!" : ResultNames[resultWinner] + " WINS!";
            resultTitle = ResultText(body, "Title", title, 66, Color.white, TextAnchor.MiddleCenter);
            if (resultWinner >= 0 && resultWinner < 4) resultTitle.color = Colors[resultWinner];
            else resultTitle.color = new Color(0.98f, 0.95f, 0.88f);
            Place(resultTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(830f, 96f), new Vector2(0f, -54f));
            var titleOutline = resultTitle.GetComponent<Outline>();
            titleOutline.effectDistance = new Vector2(3f, -3f);
            resultTitleFade = resultTitle.gameObject.AddComponent<CanvasGroup>();
            resultTitleFade.alpha = 0f;

            int total = Mathf.RoundToInt((float)MatchRules.RoundSeconds);
            string clock = (total / 60) + ":" + (total % 60).ToString("00");
            resultSubtitle = ResultText(body, "Subtitle", "MOST BURGERS IN " + clock, 17, new Color(0.98f, 0.95f, 0.88f, 0f), TextAnchor.MiddleCenter);
            Place(resultSubtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(700f, 24f), new Vector2(0f, -158f));

            var divider = Image(body, "Divider", 800f, 2f, new Color(0.98f, 0.95f, 0.88f, 0.2f));
            Place(divider.rectTransform, new Vector2(0.5f, 1f), new Vector2(800f, 2f), new Vector2(0f, -190f));

            int bestBurgers = 0;
            for (int i = 0; i < resultField; i++)
                bestBurgers = Mathf.Max(bestBurgers, world.players[resultRoles[i]].burgers);

            const float rowStep = 74f;
            const float rowTop = 198f;
            for (int i = 0; i < resultField; i++)
            {
                int role = resultRoles[i];
                PlayerState player = world.players[role];
                int burgers = player != null ? player.burgers : 0;
                int rank = 1;
                for (int j = 0; j < resultField; j++)
                    if (world.players[resultRoles[j]].burgers > burgers) rank++;
                bool lead = burgers == bestBurgers;

                var rowObject = new GameObject("Row " + (i + 1), typeof(RectTransform));
                rowObject.transform.SetParent(body, false);
                rowRect[i] = rowObject.GetComponent<RectTransform>();
                rowY[i] = -rowTop - i * rowStep;
                Place(rowRect[i], new Vector2(0.5f, 1f), new Vector2(780f, 68f), new Vector2(0f, rowY[i]));
                rowFade[i] = rowObject.AddComponent<CanvasGroup>();
                rowFade[i].alpha = 0f;
                rowFade[i].interactable = false;
                rowFade[i].blocksRaycasts = false;

                if (lead)
                {
                    Panel(rowRect[i], "Lead band", new Color(Colors[role].r, Colors[role].g, Colors[role].b, 0.16f), 780f, 68f);
                    var accent = Image(rowRect[i], "Lead accent", 5f, 48f, Colors[role]);
                    Place(accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(5f, 48f), new Vector2(2f, 0f));
                }

                float portraitH = 54f;
                float portraitW = Mathf.Clamp(portraitH * Mathf.Max(0.85f, scoreCellAspect), 46f, 132f);
                var portraitFrame = Panel(rowRect[i], "Portrait frame", new Color(0.98f, 0.95f, 0.88f, 0.85f), portraitW + 6f, portraitH + 6f);
                Place(portraitFrame, new Vector2(0f, 0.5f), new Vector2(portraitW + 6f, portraitH + 6f), new Vector2(48f, 0f));
                var portrait = Image(rowRect[i], "Portrait", portraitW, portraitH, Color.white);
                Place(portrait.rectTransform, new Vector2(0f, 0.5f), new Vector2(portraitW, portraitH), new Vector2(51f, 0f));
                if (scoreSheet != null)
                {
                    portrait.texture = scoreSheet;
                    portrait.uvRect = new Rect(0f, 0.75f - role * 0.25f, 1f, 0.25f);
                }

                var rankLabel = ResultText(rowRect[i], "Rank", rank.ToString(), 26, lead ? Colors[role] : new Color(0.98f, 0.95f, 0.88f, 0.45f), TextAnchor.MiddleLeft);
                Place(rankLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f, 34f), new Vector2(18f, 0f));

                bool bot = session.State.bots[role];
                int human = System.Array.IndexOf(session.State.roles, role);
                string label = bot ? "AI OPPONENT" : "PLAYER " + (human + 1);
                if (role == local) label += " (YOU)";
                var name = ResultText(rowRect[i], "Name", label, 24, new Color(0.98f, 0.95f, 0.88f), TextAnchor.MiddleLeft);
                Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(240f, 28f), new Vector2(portraitW + 64f, 14f));

                var kind = ResultText(rowRect[i], "Kind", ResultNames[role], 15, new Color(0.98f, 0.95f, 0.88f, 0.55f), TextAnchor.MiddleLeft);
                Place(kind.rectTransform, new Vector2(0f, 0.5f), new Vector2(240f, 22f), new Vector2(portraitW + 64f, -16f));

                var barBack = Image(rowRect[i], "Bar", 190f, 10f, new Color(0.98f, 0.95f, 0.88f, 0.16f));
                Place(barBack.rectTransform, new Vector2(1f, 0.5f), new Vector2(190f, 10f), new Vector2(-108f, 0f));
                float ratio = bestBurgers > 0 ? Mathf.Clamp01(burgers / (float)bestBurgers) : 0f;
                if (ratio > 0f)
                {
                    var barFill = Image(barBack.rectTransform, "Fill", 190f * ratio, 10f, lead ? Colors[role] : new Color(0.98f, 0.95f, 0.88f, 0.55f));
                    Place(barFill.rectTransform, new Vector2(0f, 0.5f), new Vector2(190f * ratio, 10f), Vector2.zero);
                }

                var count = ResultText(rowRect[i], "Count", burgers.ToString(), 40, lead ? Colors[role] : new Color(0.98f, 0.95f, 0.88f), TextAnchor.MiddleRight);
                Place(count.rectTransform, new Vector2(1f, 0.5f), new Vector2(84f, 48f), new Vector2(-8f, 0f));
            }

            var hint = ResultText(body, "Hint", "ESC   MAIN MENU", 15, new Color(0.98f, 0.95f, 0.88f, 0.6f), TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(720f, 22f), new Vector2(0f, 34f));

            // Music credit uses the system font because LilitaOne has no em dash or middle dot.
            var creditObject = new GameObject("Credit", typeof(RectTransform), typeof(Text));
            creditObject.transform.SetParent(body, false);
            var credit = creditObject.GetComponent<Text>();
            credit.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            credit.fontSize = 12;
            credit.alignment = TextAnchor.MiddleCenter;
            credit.color = new Color(1f, 1f, 1f, 0.38f);
            credit.raycastTarget = false;
            credit.horizontalOverflow = HorizontalWrapMode.Overflow;
            credit.verticalOverflow = VerticalWrapMode.Overflow;
            credit.text = PvpCredits.ShortLine;
            Place(credit.rectTransform, new Vector2(0.5f, 0f), new Vector2(820f, 18f), new Vector2(0f, 14f));

            if (!resultHooked)
            {
                KitchenAudio.ResultLayerPlayed += ResultBeat;
                resultHooked = true;
            }
        }

        static void Place(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 position)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static RectTransform Panel(Transform parent, string name, Color color, float width, float height)
        {
            var panelObject = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            panelObject.transform.SetParent(parent, false);
            var image = panelObject.GetComponent<UnityEngine.UI.Image>();
            image.sprite = PanelSprite();
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            var rect = panelObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }

        // Bake a rounded white texture at runtime; the 9-slice stretch keeps corners round at any
        // size, so no extra art asset is needed.
        static Sprite PanelSprite()
        {
            if (resultPanelSprite != null) return resultPanelSprite;
            const int size = 64, radius = 12;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float cx = Mathf.Clamp(px, radius, size - radius);
                    float cy = Mathf.Clamp(py, radius, size - radius);
                    float d = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                    float alpha = Mathf.Clamp01(radius - d + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            resultPanelSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return resultPanelSprite;
        }

        static Text ResultText(Transform parent, string name, string value, int size, Color color, TextAnchor align)
        {
            var text = ScoreText(parent, name, value, ResultFont(), size);
            text.alignment = align;
            text.color = color;
            return text;
        }

        static Font ResultFont()
        {
            var font = Resources.Load<Font>("LilitaOne-Regular");
            return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static void EnsureWhitePixel()
        {
            if (whitePixel != null) return;
            whitePixel = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            whitePixel.SetPixel(0, 0, Color.white);
            whitePixel.Apply(false, true);
        }
    }
}
