using UnityEngine;

namespace KitchenRumble.Pvp
{
    public sealed partial class SaladTutorialWorld
    {
        const int PortionCount = 3;
        int boardIngredient = -1;
        float strokeTime = 1f;
        float cutLine;

        Transform BuildPortions(SaladIngredient ingredient)
        {
            bool lettuce = ingredient == SaladIngredient.Lettuce;
            GameObject prefab = lettuce ? assets.choppedLettuce : assets.tomatoSlice;
            Transform portions = Node(lettuce ? "Cut leaves" : "Cut tomato slices", world, Vector3.zero);
            for (int i = 0; i < PortionCount; i++)
            {
                // Fan pieces out across the board so the next cut doesn't cover the preceding one.
                Vector3 position = new Vector3(.36f - i * .28f, .015f + i * .016f, i == 1 ? -.11f : .045f);
                Transform piece = Model(prefab, portions, position, lettuce ? .39f : .43f);
                piece.localRotation = Quaternion.Euler(i == 1 ? 7f : -5f, i * 46f, 8f - i * 9f);
            }
            return portions;
        }

        void UpdateBoardPresentation(int slot, SaladLocation location)
        {
            if (location == SaladLocation.BoardWhole)
            {
                boardIngredient = slot;
                cut[slot].SetParent(boardFood, false);
                cut[slot].SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                cut[slot].localScale = Vector3.one;
                SetVisiblePortions(slot, 0);
                ResetPrepKnife();
            }
            else if (location == SaladLocation.BoardCut)
            {
                SetVisiblePortions(slot, PortionCount);
            }
            else if (slot == boardIngredient)
            {
                boardIngredient = -1;
                ResetPrepKnife();
            }
        }

        void SetVisiblePortions(int slot, int count)
        {
            for (int i = 0; i < PortionCount; i++)
                cut[slot].GetChild(i).gameObject.SetActive(i < count);
        }

        public void ShowChop(float progress)
        {
            if (boardIngredient < 0) return;
            int count = Mathf.Clamp(Mathf.RoundToInt(progress * PortionCount), 1, PortionCount);
            cutLine = .25f - count * .15f;
            strokeTime = 0f;
            SetVisiblePortions(boardIngredient, count);
            cut[boardIngredient].gameObject.SetActive(true);
            Transform remainder = whole[boardIngredient];
            remainder.localScale = new Vector3(1f - count * .28f, 1f - count * .06f, 1f);
            remainder.localPosition = Vector3.left * (count * .075f);
        }

        void ResetPrepKnife()
        {
            strokeTime = 1f;
            cutLine = .10f;
        }

        void AnimatePrepKnife()
        {
            strokeTime = Mathf.MoveTowards(strokeTime, 1f, Time.deltaTime / .30f);
            bool ready = boardIngredient >= 0 && !chopped[boardIngredient];
            Vector3 parked = new Vector3(.45f, .06f, .01f);
            if (strokeTime >= 1f && !ready)
            {
                blade.SetLocalPositionAndRotation(parked, Quaternion.identity);
                return;
            }

            // Quick downward stroke, short contact, then lift from this cut for the next click.
            float drop = 1f - Mathf.SmoothStep(0f, 1f, strokeTime / .28f);
            float recovery = Mathf.SmoothStep(0f, 1f, (strokeTime - .42f) / .58f);
            float lift = Mathf.Max(drop, recovery);
            Vector3 grip = new Vector3(cutLine, .065f + .42f * lift, -.40f);
            Quaternion angle = Quaternion.Euler(-8f * lift, 80f, -8f * lift);
            if (!ready)
            {
                grip = Vector3.Lerp(grip, parked, recovery);
                angle = Quaternion.Slerp(angle, Quaternion.identity, recovery);
            }
            blade.SetLocalPositionAndRotation(grip, angle);
        }
    }
}
