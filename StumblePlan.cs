// Agony Motion 2.0.0. Supported turn, knee release and descent. See NOTICE.
using System;

namespace AgonyMotion
{
    internal readonly struct StumblePlan
    {
        internal readonly float Goal; // signed radians
        internal readonly int Leg, Step;
        private StumblePlan(float goal, int leg, int step)
        {
            Goal = goal;
            Leg = leg;
            Step = step;
        }

        internal static StumblePlan Pick(uint seed, float turnChance, float turnStrength,
            float collapseChance, float twist, float speed, bool shuffle, bool backward,
            int side, int weak, int firstSwing, int steps)
        {
            if (steps < 1 || !(speed > .12f)) return new StumblePlan(0f, 0, -1);
            float goal = 0f;
            if (turnStrength > 0f && twist > 0f && Rhythm.Selected(Rhythm.Mix(seed ^ 0xCAC1u), turnChance))
            {
                uint roll = Rhythm.Mix(seed ^ 0x1085Fu);
                float t = (roll & 1023) / 1023f;
                float angle = t < .55f ? .38f + t * 1.15f :
                    t < .88f ? 1.02f + (t - .55f) * 2.9f : 2f + (t - .88f) * 9.6f;
                float scale = Math.Min(1f, .40f + .50f * speed);
                float normal = Math.Min(shuffle ? .68f : backward ? 1.24f : MathF.PI, angle) * scale;
                // Keep the 1.4.0 baseline. Above 1, open the range in BOTH
                // directions, including at a retreating walk.
                float high = (1.60f + 1.54f * t) * Math.Min(1f, .80f + .40f * speed);
                if (shuffle) high *= .76f;
                high = Math.Max(normal, high);
                float amount = normal * Math.Min(1f, turnStrength) +
                    (high - normal) * Ramp(turnStrength - 1f);
                int direction = (roll & 0xC00) == 0 ? -side : side;
                goal = direction * amount * Math.Min(1f, twist);
            }
            if (!Rhythm.Selected(Rhythm.Mix(seed ^ 0xAD16Bu), collapseChance))
                return new StumblePlan(goal, 0, -1);

            // With a turn, reserve the first exchange(s) for the pivot.
            // Of the final two supports exactly one matches an injured leg.
            int last = Math.Max(0, steps - 2);
            int index = (int)(Rhythm.Mix(seed ^ 0xFA79u) % (uint)(last + 1));
            if (weak != 0 && steps > 1 && ((index & 1) == 0 ? -firstSwing : firstSwing) != weak)
                index = index > 0 ? index - 1 : 1;
            // Shift by an even number of steps to preserve the same knee
            // when only the turn chance changes.
            if (goal != 0f)
                index += ((steps - 1 - index) / 2) * 2;
            return new StumblePlan(goal, (index & 1) == 0 ? -firstSwing : firstSwing, index);
        }

        internal static float Ramp(float x)
        {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        internal StumblePlan Follow(float signedMotion)
            => Goal * signedMotion < 0f ? new StumblePlan(-Goal, Leg, Step) : this;

        // A small anticipatory change uncouples first foot placement from
        // a stationary pelvis. Never advance the feet indefinitely on a block.
        internal float HeadingChange(float pelvis, float path, bool deep = false)
        {
            if (Goal == 0f) return 0f;
            float sign = Math.Sign(Goal);
            float target = Math.Clamp(pelvis * sign + .28f, 0f, Math.Min(Math.Abs(Goal), deep ? 2.96f : 2.25f));
            return sign * Math.Clamp(target - path * sign, 0f, deep ? .79f : .68f);
        }

        // Extend an established rotation only. A second pair of transfers
        // keeps the original supporting side when moving release from 3 to 5.
        internal StumblePlan ExtendTurn(int count, float yaw, float rate, float budget,
            float control, float slip, float slope, bool stable, out bool deep)
        {
            deep = stable && count == 4 && Math.Abs(Goal) >= 2.52f &&
                yaw * Math.Sign(Goal) >= .49f && yaw * Math.Sign(Goal) < 2.24f &&
                rate * Math.Sign(Goal) > 1.35f && Math.Abs(rate) < 7f &&
                budget >= (Step == 2 || Leg == 0 ? 3f : 2f) &&
                control >= .86f && slip < .055f && slope < .26f;
            if (!deep) return this;
            return new StumblePlan(Math.Sign(Goal) * Math.Min(Math.Abs(Goal), 2.96f),
                Leg, Leg != 0 && Step == 2 ? 4 : Step);
        }

        internal StumblePlan LateSupport(int index, int count, int stance, int injured,
            float yaw, float rate, float loaded, float next, bool canWait)
        {
            // Reserve one more normal exchange only if the next leg can take load.
            if (Leg == 0 || Leg != stance || injured != 0 || !canWait ||
                index != 2 || Step != index || count != 4 || Math.Abs(Goal) < 1.95f ||
                !(loaded >= 0f && next >= 0f && next < 88f && next <= loaded + 16f)) return this;
            float sign = Math.Sign(Goal);
            return yaw * sign >= .47f && (Goal - yaw) * sign > .64f &&
                rate * sign > 1.15f && Math.Abs(rate) < 7f ?
                new StumblePlan(Goal, -stance, index+1) : this;
        }

        internal float Curve(float path)
            => Math.Clamp(Goal - path, -.95f, .95f) * .16f;

        internal float Drive(float yaw, float rate, float elapsed, float stepRate, float dt)
        {
            if (Goal == 0f || !(Math.Abs(rate) < 7f) || !float.IsFinite(yaw)) return 0f;
            float s = Math.Sign(Goal);
            float left = Math.Max(0f, (Goal - yaw) * s);
            float target = s * Math.Min(5.15f, left * 8f) * stepRate;
            float ramp = Ramp((elapsed * stepRate - .018f) / .085f);
            return Math.Clamp(target - rate, -52f * dt, 52f * dt) * ramp;
        }

        // A broad turn needs more angular acceleration during the supported
        // part of the stride. Use different rate targets for chest and hips.
        // Leave the original fall controller and small turns alone.
        internal float SupportedDrive(float yaw, float rate, float age, float stepRate, float dt,
            float split, float lead, float boost, bool chest)
        {
            float original = Drive(yaw, rate, age + (chest ? .018f : 0f), stepRate, dt);
            if (!(boost > 0f) || Goal == 0f || !(Math.Abs(rate) < 7f) ||
                !float.IsFinite(yaw) || !float.IsFinite(split)) return original;
            float sign = Math.Sign(Goal);
            float left = Math.Max(0f, (Goal - yaw) * sign);
            float error = (lead - split) * sign;
            // Shoulder lead is transient. Stop pushing an already twisted
            // spine and give the pelvis room to catch up.
            float catchUp = Ramp((age * stepRate - .18f) / .16f);
            float bias = Math.Clamp(error * (chest ? 5.2f : -2.35f + 1.85f * catchUp), -2.4f, 2.4f);
            float limit = Math.Clamp((chest ? 5.70f : 5.55f) * stepRate + bias, 0f, 6.75f);
            if (chest) limit *= 1f - Ramp((split * sign - .57f) / .23f);
            float speed = Math.Min(limit, left * 9f * stepRate);
            float start = Ramp((age * stepRate - (chest ? 0f : .012f)) / (chest ? .055f : .080f));
            // Spend a little more torque only when the linked body lags.
            // No persistent error accumulator or stored kick after release.
            float lag = Ramp((speed - sign * rate - 1f) / 3f) * Ramp((age * stepRate - .06f) / .10f);
            float earlyLead = chest ? 7f * Ramp(error / .42f) * (1f - catchUp) : 0f;
            float cap = Math.Min(chest ? 104f : 92f, (chest ? 86f : 74f) + earlyLead + 18f * lag) * Math.Min(dt, .027f);
            float correction = Math.Clamp(sign * speed - rate, -cap, cap) * start;
            return original + (correction - original) * Math.Clamp(boost, 0f, 1f);
        }

        // At an exchange both legs are still near the floor. If the proposed
        // knee is deeply bent, use the other support slot, never a free leg.
        internal StumblePlan ChooseKnee(int index, int count, int stance, int injured,
            float loadedDeg, float otherDeg, bool canWait, float advantage = 0f)
        {
            if (Leg == 0 || injured != 0 || index < 0 || index+1 >= count ||
                !(loadedDeg >= 0f && otherDeg >= 0f && loadedDeg <= 180f && otherDeg <= 180f))
                return this;
            // Score the projected weight over the ankles in equivalent degrees.
            // Ignore small differences when both knees have plenty of travel.
            float bias = Math.Clamp(advantage, -18f, 18f);
            float deficit = loadedDeg - otherDeg - bias;
            if (Step == index && Leg == stance && canWait &&
                loadedDeg >= 54f && deficit > 17f && otherDeg < 100f)
                return new StumblePlan(Goal, -stance, index+1);
            if (Step == index+1 && Leg == -stance && index >= count-2 && index >= 2 &&
                otherDeg >= 54f && deficit < -17f && loadedDeg < 100f)
                return new StumblePlan(Goal, stance, index);
            return this;
        }

        internal static float KneeGoal(float initialDeg)
            => Math.Clamp(initialDeg * (MathF.PI / 180f) + .49f, 1.75f, 2.09f);

        internal float Buckle(int index, int supportSide, float phase, float age, float stepRate)
        {
            if (Leg == 0 || Leg != supportSide || index != Step) return 0f;
            // Phase may be inherited at 65% even on the first frame.
            float wait = Goal == 0f ? .035f : .19f;
            return Ramp(Math.Min((phase - .22f) / .54f, (age * stepRate - wait) / .11f));
        }

        internal static float Carry(float elapsed, float stepRate, float height, float upright)
            => (1f - Ramp((elapsed * stepRate - .09f) / .39f)) *
                Ramp((height - .32f) / .30f) * Ramp((upright - .16f) / .38f);

        internal static float Flinch(float t)
            => Ramp(t / .095f) * (1f - Ramp((t - .13f) / .34f));
    }
}
