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
        Fall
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

        [Tooltip("闭眼停多久")]
        public float blinkHold = 0.12f;

        [Tooltip("两次眨眼的间隔")]
        public float blinkGap = 3.2f;

        ThirdPersonController motor;
        SideKnife[] knives;
        Text label;
        RectTransform card;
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
            font.RequestCharactersInTexture(idle + blink + charge + dash + jump + fall, 96, FontStyle.Bold);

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

        public void Refresh()
        {
            if (card == null)
                return;
            PlaceCard();
        }

        void PlaceCard()
        {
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

        void LateUpdate()
        {
            if (label == null)
                return;

            FoodFacePose pose = motor != null ? motor.CurrentPose : FoodFacePose.Idle;
            if (KnifeSpinning())
                pose = FoodFacePose.Dash;
            if (pose == FoodFacePose.Idle)
                TickBlink();
            else
                eyesShut = false;

            string next = eyesShut ? blink : TextFor(pose);
            if (label.text != next)
            {
                label.text = next;
                punch = 1f;
            }

            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 5f);
            float scale = cardScale * Mathf.Lerp(1f, 1.28f, punch);
            card.localScale = new Vector3(scale, scale, scale);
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
                default: return idle;
            }
        }
    }
}
