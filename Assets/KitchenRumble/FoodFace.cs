using UnityEngine;
using UnityEngine.UI;

namespace KitchenRumble
{
    public enum FoodFacePose
    {
        Idle,
        Charge,
        Dash,
        Jump,
        Fall,
        Stun
    }

    /// <summary>
    /// Kaomoji on the front of the food. Swap the string when the body changes pose.
    /// </summary>
    public class FoodFace : MonoBehaviour
    {
        public string idle = "O v O";
        public string blink = "ーωー";
        public string charge = "＞﹏＜";
        public string dash = "＞皿＜";
        public string jump = "Ｏ▼Ｏ";
        public string fall = "＞Д＜";
        public string stun = "＠＿＠";

        [Tooltip("闭眼停多久")]
        public float blinkHold = 0.12f;

        [Tooltip("两次眨眼的间隔")]
        public float blinkGap = 3.2f;

        ThirdPersonController motor;
        SideKnife[] knives;
        Text label;
        RectTransform card;
        Transform faceBoard;
        Vector3 boardNormal = Vector3.forward;
        Vector3 boardWidth = Vector3.right;
        Vector3 boardHeight = Vector3.up;
        Vector2 boardScale;
        bool flipBoardUp;
        bool cycleFaces;
        string cycleShown;
        float cycleUntil = -1f;
        float cardScale = 0.0008f;
        float blinkIn;
        float expressAmt;
        float expressT = 1f;
        bool eyesShut;

        void Awake()
        {
            motor = GetComponent<ThirdPersonController>();
            knives = GetComponentsInChildren<SideKnife>(true);
            blinkIn = Random.Range(blinkGap * 0.4f, blinkGap);
            BuildCard();
        }

        void BuildCard()
        {
            Font font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "微软雅黑", "SimSun" }, 96);
            font.RequestCharactersInTexture(idle + blink + charge + dash + jump + fall + stun, 96, FontStyle.Bold);

            GameObject cardObject = new GameObject("Face");
            cardObject.layer = gameObject.layer;
            cardObject.transform.SetParent(transform, false);

            Canvas canvas = cardObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            card = canvas.GetComponent<RectTransform>();
            card.sizeDelta = new Vector2(420f, 160f);
            card.localRotation = Quaternion.Euler(0f, 180f, 0f);

            GameObject labelObject = new GameObject("Label");
            labelObject.layer = gameObject.layer;
            labelObject.transform.SetParent(card, false);
            label = labelObject.AddComponent<Text>();
            label.font = font;
            label.fontStyle = FontStyle.Bold;
            label.fontSize = 96;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.1f, 0.06f, 0.05f, 1f);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = idle;
            Shader faceShader = Shader.Find("KitchenRumble/FoodFace");
            if (faceShader != null)
                label.material = new Material(faceShader);

            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0.5f, 0.5f);
            labelRect.anchorMax = new Vector2(0.5f, 0.5f);
            labelRect.sizeDelta = card.sizeDelta;
            labelRect.anchoredPosition = Vector2.zero;

            PlaceCard();
        }

        public void UseBoard(Transform board, Vector3 normal, Vector3 width, Vector3 height, bool flipUp)
        {
            faceBoard = board;
            boardNormal = normal;
            boardWidth = width;
            boardHeight = height;
            flipBoardUp = flipUp;
            Refresh();
        }

        public void CycleExpressions(int slot)
        {
            cycleFaces = true;
            cycleShown = RandomFace(null);
            cycleUntil = Time.time + 0.8f + slot * 0.45f;
        }

        public void Follow(ThirdPersonController source)
        {
            motor = source;
            if (source != null) knives = source.GetComponentsInChildren<SideKnife>(true);
        }

        public Vector3 ExpressionPosition => card != null ? card.position : transform.position;
        public Vector3 ExpressionForward => card != null ? card.forward : transform.forward;
        public Vector2 ExpressionSize
        {
            get
            {
                if (card == null) return Vector2.one * 0.2f;
                Vector3 lossy = card.lossyScale;
                return new Vector2(Mathf.Abs(lossy.x) * card.sizeDelta.x, Mathf.Abs(lossy.y) * card.sizeDelta.y);
            }
        }

        public void SnapTo(Transform space, Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
        {
            if (card == null || space == null) return;
            card.SetParent(space, false);
            card.localPosition = localPosition;
            card.localRotation = localRotation;
            card.localScale = localScale;
            cardScale = Mathf.Max(Mathf.Abs(localScale.x), Mathf.Abs(localScale.y), 0.0001f);
        }

        public void Nudge(Vector3 world)
        {
            if (card != null) card.position += world;
        }

        public void Refresh()
        {
            if (card == null)
                return;
            PlaceCard();
        }

        void PlaceCard()
        {
            if (faceBoard != null)
            {
                PlaceOnBoard();
                return;
            }
            float bodyWidth = 0.36f;
            if (BodyBounds(out Vector3 center, out Vector3 size))
            {
                Vector3 half = size * 0.5f;
                bodyWidth = Mathf.Max(size.x, size.z);
                float lift = name.IndexOf("Patty", System.StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Steak", System.StringComparison.OrdinalIgnoreCase) >= 0 ? size.y * 0.5f : 0f;
                bool tomato = name.IndexOf("Tomato", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool cheese = name.IndexOf("Cheese", System.StringComparison.OrdinalIgnoreCase) >= 0;
                Vector3 nudge = tomato ? new Vector3(-size.x * 0.055f, -size.y * 0.07f, 0f) : Vector3.zero;
                if (cheese) nudge.z -= size.z * 0.2f;
                card.localPosition = center + new Vector3(0f, half.y * 0.08f + lift, half.z + 0.012f) + nudge;
                if (tomato) bodyWidth *= 1.08f;
            }
            else
            {
                card.localPosition = new Vector3(0f, 0.05f, 0.2f);
            }

            cardScale = bodyWidth * 0.92f / Mathf.Max(1f, card.sizeDelta.x);
            card.localScale = new Vector3(cardScale, cardScale, cardScale);
        }

        bool BodyBounds(out Vector3 center, out Vector3 size)
        {
            center = Vector3.zero;
            size = Vector3.zero;
            Transform body = null;
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
                if (children[i].name == "Ingredient body") { body = children[i]; break; }
            Renderer[] renderers = body != null ? body.GetComponentsInChildren<Renderer>(true) : null;
            if (renderers == null || renderers.Length == 0)
            {
                BoxCollider box = GetComponent<BoxCollider>();
                if (box == null) return false;
                center = box.center;
                size = box.size;
                return true;
            }
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) if (renderers[i] != null) bounds.Encapsulate(renderers[i].bounds);
            center = transform.InverseTransformPoint(bounds.center);
            Vector3 scaled = transform.InverseTransformVector(bounds.size);
            size = new Vector3(Mathf.Abs(scaled.x), Mathf.Abs(scaled.y), Mathf.Abs(scaled.z));
            return true;
        }

        void PlaceOnBoard()
        {
            Vector3 faceDir = faceBoard.TransformDirection(boardNormal);
            Vector3 textUp = faceBoard.TransformDirection(boardHeight);
            if (Vector3.Dot(textUp, Vector3.up) < 0f) textUp = -textUp;
            if (flipBoardUp) textUp = -textUp;
            card.position = faceBoard.position;
            card.rotation = Quaternion.LookRotation(-faceDir, textUp);
            card.localScale = Vector3.one;
            float worldWidth = faceBoard.TransformVector(boardWidth).magnitude;
            float worldHeight = faceBoard.TransformVector(boardHeight).magnitude;
            Vector3 lossy = card.lossyScale;
            boardScale = new Vector2(
                worldWidth / (Mathf.Max(0.0001f, Mathf.Abs(lossy.x)) * card.sizeDelta.x),
                worldHeight / (Mathf.Max(0.0001f, Mathf.Abs(lossy.y)) * card.sizeDelta.y));
            card.localScale = new Vector3(boardScale.x, boardScale.y, 1f);
        }

        void LateUpdate()
        {
            if (label == null)
                return;

            FoodFacePose pose = motor != null ? motor.CurrentPose : FoodFacePose.Idle;
            if (pose != FoodFacePose.Stun && KnifeSpinning())
                pose = FoodFacePose.Dash;
            if (pose == FoodFacePose.Idle)
                TickBlink();
            else
                eyesShut = false;

            string next = cycleFaces ? CycledText() : eyesShut ? blink : TextFor(pose);
            if (label.text != next)
            {
                bool blinkChange = next == blink || label.text == blink;
                label.text = next;
                expressAmt = cycleFaces ? 0.35f : blinkChange ? 0.45f : 1f;
                expressT = 0f;
            }

            expressT = Mathf.MoveTowards(expressT, 1f, Time.deltaTime / (cycleFaces ? 0.34f : 0.22f));
            float yMul = Mathf.Lerp(1f, ExpressionShape(expressT), expressAmt);
            float xMul = 1f / Mathf.Sqrt(Mathf.Max(0.5f, yMul));
            if (faceBoard != null)
                card.localScale = new Vector3(boardScale.x * xMul, boardScale.y * yMul, Mathf.Max(boardScale.x, boardScale.y));
            else
                card.localScale = new Vector3(cardScale * xMul, cardScale * yMul, cardScale);
        }

        static float ExpressionShape(float t)
        {
            if (t < 0.3f)
                return Mathf.Lerp(1f, 0.7f, t / 0.3f);
            if (t < 0.62f)
                return Mathf.Lerp(0.7f, 1.28f, (t - 0.3f) / 0.32f);
            return Mathf.Lerp(1.28f, 1f, Mathf.Clamp01((t - 0.62f) / 0.38f));
        }

        string CycledText()
        {
            if (Time.time < cycleUntil && cycleShown != null) return cycleShown;
            cycleShown = RandomFace(cycleShown);
            cycleUntil = Time.time + Random.Range(1.2f, 2.6f);
            return cycleShown;
        }

        string RandomFace(string current)
        {
            string[] faces = { idle, charge, dash, jump, fall, stun, blink };
            string pick = faces[Random.Range(0, faces.Length)];
            if (faces.Length > 1 && pick == current) pick = faces[(System.Array.IndexOf(faces, pick) + 1 + Random.Range(0, faces.Length - 1)) % faces.Length];
            return pick;
        }

        void TickBlink()
        {
            blinkIn -= Time.deltaTime;
            if (blinkIn > 0f)
                return;

            eyesShut = !eyesShut;
            blinkIn = eyesShut ? blinkHold : Random.Range(blinkGap * 0.75f, blinkGap * 1.25f);
        }

        bool KnifeSpinning()
        {
            if (knives == null)
                return false;

            for (int i = 0; i < knives.Length; i++)
            {
                if (knives[i] != null && knives[i].IsSpinning)
                    return true;
            }

            return false;
        }

        string TextFor(FoodFacePose pose)
        {
            switch (pose)
            {
                case FoodFacePose.Charge: return charge;
                case FoodFacePose.Dash: return dash;
                case FoodFacePose.Jump: return jump;
                case FoodFacePose.Fall: return fall;
                case FoodFacePose.Stun: return stun;
                default: return idle;
            }
        }
    }
}
