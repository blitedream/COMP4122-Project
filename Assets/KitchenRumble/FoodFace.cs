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
        float punch;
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
            BoxCollider box = GetComponent<BoxCollider>();
            float bodyWidth = 0.36f;
            if (box != null)
            {
                Vector3 half = box.size * 0.5f;
                bodyWidth = Mathf.Max(box.size.x, box.size.z);
                card.localPosition = box.center + new Vector3(0f, half.y * 0.08f, half.z + 0.012f);
            }
            else
            {
                card.localPosition = new Vector3(0f, 0.05f, 0.2f);
            }

            cardScale = bodyWidth * 0.92f / Mathf.Max(1f, card.sizeDelta.x);
            card.localScale = new Vector3(cardScale, cardScale, cardScale);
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
                label.text = next;
                punch = cycleFaces ? 0.35f : 1f;
            }

            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * (cycleFaces ? 1.4f : 5f));
            float pulse = Mathf.Lerp(1f, cycleFaces ? 1.06f : 1.28f, punch);
            if (faceBoard != null)
                card.localScale = new Vector3(boardScale.x, boardScale.y, Mathf.Max(boardScale.x, boardScale.y)) * pulse;
            else
            {
                float scale = cardScale * pulse;
                if (Mathf.Abs(card.localScale.x - scale) > 0.00001f)
                    card.localScale = new Vector3(scale, scale, scale);
            }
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
