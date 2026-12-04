using System;

namespace KitchenRumble
{
    // One accepted stroke drives exactly one visual revolution and one contact settlement.
    internal sealed class KnifeSwingCycle
    {
        public const float HoldToRepeatSeconds = .25f;
        public bool IsSpinning { get; private set; }
        public float TotalDegrees => completed * 360f + angle;

        int completed;
        bool bufferedPress;
        float elapsed, fullSpeedSeconds, rampUp, rampDown, angle;

        public bool Step(bool pressed, bool repeatHeld, float deltaTime, float secondsPerTurn,
            float spinUpTime, float spinDownTime)
        {
            bufferedPress |= pressed;
            if (!IsSpinning)
            {
                if (!bufferedPress && !repeatHeld)
                {
                    elapsed = 0f;
                    return false;
                }
                fullSpeedSeconds = Math.Max(.05f, secondsPerTurn);
                // Ease a discrete tap in and out within its own revolution.
                rampUp = bufferedPress ? Math.Clamp(spinUpTime, 0f, fullSpeedSeconds) : 0f;
                rampDown = bufferedPress ? Math.Clamp(spinDownTime, 0f, fullSpeedSeconds) : 0f;
                if (bufferedPress) elapsed = 0f;
                bufferedPress = false;
                IsSpinning = true;
            }

            float duration = fullSpeedSeconds + (rampUp + rampDown) * .5f;
            elapsed += Math.Max(0f, deltaTime);
            if (elapsed >= duration)
            {
                completed++;
                angle = 0f;
                IsSpinning = false;
                // Preserve cadence while held, without counting unsampled turns after a frame hitch.
                elapsed = repeatHeld ? Math.Min(elapsed - duration, fullSpeedSeconds * .5f) : 0f;
                return true;
            }

            float travel = elapsed - rampUp * .5f;
            if (elapsed < rampUp)
                travel = elapsed * elapsed / (2f * rampUp);
            else if (elapsed > duration - rampDown)
            {
                float remaining = duration - elapsed;
                travel = fullSpeedSeconds - remaining * remaining / (2f * rampDown);
            }
            angle = travel * 360f / fullSpeedSeconds;
            return false;
        }

        public void Cancel()
        {
            bufferedPress = false;
            IsSpinning = false;
            elapsed = angle = 0f;
        }
    }
}
