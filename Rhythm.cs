// Agony Motion 2.0.0. Adjustable gesture and joint rates. See NOTICE.
using System;

namespace AgonyMotion
{
    internal enum Region { Spine, Head, Shoulder, Elbow, Hip, Knee, Foot }

    // Radians around the flexion axis, axial turn and lateral bend.
    internal readonly struct Pose
    {
        internal readonly float Bend, Turn, Lean;
        internal Pose(float bend, float turn = 0f, float lean = 0f)
        {
            Bend = bend; Turn = turn; Lean = lean;
        }
    }

    internal enum Gesture { Fold, Reach, Roll, Brace, Pedal, Recoil }

    // The fall plays once. The clock of the second phase starts when
    // the pelvis descends and slows, or the body is already lying down.
    internal struct Rhythm
    {
        private int _side, _freeSide, _sequence;
        private uint _seed;
        private float _pace, _offset, _weight, _landed;
        private bool _belly, _legHit, _armHit, _prone;
        private float _knee, _bend, _brace, _tip, _shock, _hand, _gather, _follow;
        private float _mix, _pull, _other, _curl, _roll, _extend, _reach, _tuck, _lift;
        internal float Effort, Balance;
        internal float Ground => _mix;
        internal float HandReach, Contraction;
        // A brief leading shoulder contraction followed by a pelvic response
        // inside the existing beat. No extra clock or change to pauses.
        internal Pose Emphasize(Region part, int side, Pose pose, float amount)
        {
            if (!(amount > 0f)) return pose;
            float hand = side == _freeSide ? 1f : .45f;
            return part switch
            {
                Region.Spine => new Pose(Math.Min(1.09f,pose.Bend+.19f*amount),
                    pose.Turn+.14f*_freeSide*amount, pose.Lean-.10f*_freeSide*amount),
                Region.Hip => new Pose(Math.Min(1.94f,pose.Bend+.16f*amount*hand),
                    pose.Turn-.11f*_freeSide*amount, pose.Lean),
                Region.Shoulder => new Pose(Math.Min(1.64f,pose.Bend+.29f*amount*hand),
                    pose.Turn-.18f*side*amount, pose.Lean-.14f*side*amount),
                _ => pose
            };
        }
        internal int Beat { get; private set; }
        internal int LeadingSide => _freeSide;
        internal Gesture Style { get; private set; }
        internal bool Settled { get; private set; }
        internal float GroundAt => Settled ? _landed : -1f;

        internal static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                return x ^ (x >> 16);
            }
        }

        internal static bool Selected(uint seed, float percent)
            => percent >= 100f || (seed >> 8) * (100f / 16777216f) < percent;

        internal Rhythm(uint seed, EBodyPart hit) : this()
        {
            _seed = seed;
            uint random = Mix(seed ^ 0x71a4fb01u);
            _pace = .92f + .18f * (random & 255) / 255f;
            _weight = .86f + .14f * ((random >> 8) & 255) / 255f;
            _offset = .025f * (((random >> 16) & 255) / 127.5f - 1f);
            _belly = hit == EBodyPart.Stomach;
            _legHit = hit == EBodyPart.LeftLeg || hit == EBodyPart.RightLeg;
            _armHit = hit == EBodyPart.LeftArm || hit == EBodyPart.RightArm;
            _side = hit == EBodyPart.LeftLeg || hit == EBodyPart.LeftArm ? -1 :
                hit == EBodyPart.RightLeg || hit == EBodyPart.RightArm ? 1 :
                (random & 0x1000000u) == 0 ? 1 : -1;
            _freeSide = _side;
            Style = (Gesture)(Mix(random) % 6);
            if (_belly && (random & 0x2000000u) != 0) Style = Gesture.Fold;
        }

        internal void React(float impact, float side)
        {
            uint pick = Mix(_seed ^ 0x7ab19723u);
            if (!_legHit && !_armHit && Math.Abs(side) > .3f)
                _side = _freeSide = side > 0f ? 1 : -1;
            // Keep some independent variation for repeated hits at the same spot.
            if (pick % 3 == 0) return;
            bool alternate = (pick & 256u) != 0;
            if (_legHit) Style = alternate ? Gesture.Pedal : Gesture.Fold;
            else if (_armHit) Style = alternate ? Gesture.Brace : Gesture.Reach;
            else if (_belly) Style = alternate ? Gesture.Fold : Gesture.Recoil;
            else if (impact >= .54f) Style = alternate ? Gesture.Recoil : Gesture.Roll;
            else if (impact < .36f) Style = alternate ? Gesture.Brace : Gesture.Reach;
        }

        internal void Observe(float time, float upright, float drop, float speed, float tilt)
        {
            if (Settled || time < 0f || Math.Abs(speed) > 2.1f) return;
            bool horizontal = upright < .46f;
            bool low = drop > .48f && upright < .83f;
            // Last resort covers missing bones or a slump against cover.
            if (!horizontal && !low && time < 1.48f) return;
            Settled = true;
            _landed = time;
            _prone = horizontal && time < .10f;
            if (!_legHit && Math.Abs(tilt) > .32f) _freeSide = tilt > 0f ? 1 : -1;
        }

        private static float Smooth(float value)
        {
            if (value <= 0f) return 0f;
            if (value >= 1f) return 1f;
            return value * value * (3f - 2f * value);
        }

        // Separate rise, hold and relaxation. Zero between gestures gives
        // gravity and constraints control instead of driving a standing pose.
        private static float Pulse(float t, float start, float top, float leave, float end)
            => Smooth((t - start) / (top - start)) * Smooth((end - t) / (end - leave));

        private float _lastGroundTime, _extraPhase;
        // The default and fastest settings retain their 1.2.0 cadence.
        // Only the tempo sampled at death drives the clock, even if the
        // player changes Intensity while a gesture is in progress.
        internal static float FastRange(float tempo) =>
            Math.Max(0f, tempo - Plugin.StandardTempo) / (Plugin.MaxTempo - Plugin.StandardTempo);

        internal void Advance(float time, float duration, float stride, float tempo)
        {
            Effort = Balance = Contraction = 0f;
            if (!(time >= 0f && time < duration)) return;
            float t = (Math.Min(time, stride) * .22f + Math.Max(0f, time - stride)) * _pace * tempo;
            _mix = _prone ? 1f : Settled ? Smooth((time - _landed) * tempo / .32f) : 0f;
            Balance = Smooth((.78f - t) / .46f) * (1f - _mix);
            _shock = Pulse(t, 0f, .10f, .14f, .35f);
            _knee = Smooth(t / (_legHit ? .28f : .43f));
            _bend = Pulse(t, .08f, .44f, .54f, 1.04f);
            _brace = Pulse(t, .38f, .68f, .76f, 1.18f);
            _tip = Smooth((t - .22f) / .57f);
            _hand = Smooth(t / .25f);
            float fall = Smooth(time * tempo / .09f) * Smooth((1.55f - t) / .58f);
            if (!Settled) { Effort = fall * Smooth((duration - time) / .35f); return; }

            // Split long settings into roughly seven-second sequences.
            // Every transition is at zero effort. No extra arrays or timers.
            float progress = (time - _landed) / Math.Max(.7f, duration - _landed);
            int count = Math.Max(1, (int)((duration - _landed + 3.5f) / 7f));
            // Retain the old order of floating point operations at 1.40.
            // The former top setting contributed (3.2 - 1) * 0.60 extra cycles.
            float dt = Math.Max(0f, time - Math.Max(_lastGroundTime, _landed));
            _lastGroundTime = time;
            _extraPhase += dt * (2.2f * FastRange(tempo)) * .60f * count / Math.Max(.7f, duration - _landed);
            // Play more gestures inside the same lifetime. Fatigue and the
            // final fade still follow elapsed seconds, even after a late fall.
            float phase = Math.Max(0f, progress * count + _extraPhase) * tempo;
            int index = (int)phase;
            while (_sequence < index)
            {
                _sequence++;
                uint variation = Mix(unchecked(_seed + 0x9e3779b9u * (uint)_sequence));
                Style = (Gesture)(((int)Style + 1 + (int)(variation % 5u)) % 6);
                if ((variation & 2u) != 0) _freeSide = -_freeSide;
                _offset = .04f * (((variation >> 8) & 255) / 127.5f - 1f);
                _weight = .79f + .21f * ((variation >> 16) & 255) / 255f;
            }
            float x = phase - index;
            float u = x + _offset * 4f * x * (1f - x);
            float first, second, last;
            switch (Style)
            {
                case Gesture.Fold:
                    // Knees come in unevenly. The outside leg releases first.
                    first = Pulse(u, 0f, .09f, .20f, .36f);
                    second = Pulse(u, .39f, .48f, .52f, .69f);
                    last = Pulse(u, .72f, .78f, .82f, .98f);
                    _pull = first + .77f * second + .32f * last;
                    _other = .75f * Pulse(u, .07f, .18f, .25f, .34f) + .25f * last;
                    _roll = .64f * first - .35f * second + .18f * last;
                    _reach = .48f * Pulse(u, .18f, .25f, .28f, .35f) + .23f * second;
                    _extend = Pulse(u, .20f, .28f, .32f, .37f) + .64f * Pulse(u, .51f, .59f, .62f, .69f);
                    break;
                case Gesture.Reach:
                    // A long arm reach, then a late draw of the opposite leg.
                    first = Pulse(u, 0f, .10f, .14f, .29f);
                    second = Pulse(u, .33f, .46f, .51f, .64f);
                    last = Pulse(u, .69f, .79f, .84f, .99f);
                    _pull = .78f * first + .35f * last;
                    _other = .96f * second;
                    _roll = -.44f * first + .57f * second - .29f * last;
                    _reach = Pulse(u, .02f, .13f, .18f, .27f) + .59f * last;
                    _extend = Pulse(u, .12f, .20f, .23f, .29f) + .69f * Pulse(u, .49f, .56f, .59f, .65f);
                    break;
                case Gesture.Brace:
                    // Plant the near elbow first, then pull the opposite knee in.
                    first = Pulse(u, 0f, .07f, .15f, .30f);
                    second = Pulse(u, .34f, .42f, .54f, .66f);
                    last = Pulse(u, .73f, .78f, .82f, .96f);
                    _pull = .28f * first + .94f * second;
                    _other = .78f * first + .61f * last;
                    _roll = -.72f * first + .88f * second - .32f * last;
                    _reach = .94f * first + .48f * last;
                    _extend = .92f * Pulse(u, .11f, .18f, .23f, .30f) + .36f * last;
                    break;
                case Gesture.Pedal:
                    // Stagger the legs, then draw one heel back sharply.
                    first = Pulse(u, 0f, .075f, .12f, .25f);
                    second = Pulse(u, .29f, .36f, .43f, .57f);
                    last = Pulse(u, .64f, .73f, .79f, .96f);
                    _pull = .94f * first + .91f * last;
                    _other = second;
                    _roll = .39f * first - .63f * second + .48f * last;
                    _reach = .35f * second + .26f * last;
                    _extend = .88f * second + .72f * Pulse(u,.75f,.82f,.86f,.96f);
                    break;
                case Gesture.Recoil:
                    // Brief contraction, delayed release, then a smaller echo.
                    first = Pulse(u, 0f, .055f, .11f, .27f);
                    second = Pulse(u, .39f, .46f, .49f, .60f);
                    last = Pulse(u, .68f, .77f, .80f, .97f);
                    _pull = first + .57f * second;
                    _other = .83f * first + .78f * last;
                    _roll = .76f * first - .45f * second - .68f * last;
                    _reach = .82f * last;
                    _extend = .91f * Pulse(u,.11f,.17f,.20f,.28f) + .59f * second;
                    break;
                default:
                    // Shoulders lead the pelvis over, then settle back.
                    first = Pulse(u, 0f, .11f, .23f, .38f);
                    second = Pulse(u, .41f, .53f, .56f, .71f);
                    last = Pulse(u, .76f, .81f, .84f, .98f);
                    _pull = Pulse(u, .02f, .14f, .19f, .32f) + .24f * last;
                    _other = .34f * first + .90f * second;
                    _roll = first - .83f * second - .19f * last;
                    _reach = .82f * Pulse(u, .11f, .21f, .25f, .35f) + .56f * second;
                    _extend = Pulse(u, .16f, .26f, .30f, .38f) + .50f * last;
                    break;
            }
            Beat = _sequence * 3 + (u < .36f ? 0 : u < .70f ? 1 : 2);
            HandReach = _reach;
            // Draw both thighs toward the abdomen in staggered waves. Leave
            // room for the original single-leg releases between contractions.
            _gather = Pulse(u, .00f, .09f, .21f, .34f) + .78f * second + .43f * last;
            _follow = Pulse(u, .045f, .15f, .25f, .35f) + .60f * second + .28f * last;
            _curl = .81f * first + .68f * second + .29f * last;
            _tuck = Pulse(u, 0f, .06f, .12f, .30f) + .76f * second + .48f * last;
            _lift = Pulse(u, .09f, .17f, .20f, .32f) + .51f * second;
            if (Style == Gesture.Pedal)
            {
                _gather = .98f * first + .88f * last;
                _follow = second + .11f * last;
                _curl *= .52f;
                _lift = .28f * second;
            }
            else if (Style == Gesture.Brace)
            {
                _gather = .25f * first + .96f * second;
                _follow = .78f * first + .51f * last;
                _lift = first + .61f * last;
            }
            else if (Style == Gesture.Recoil)
            {
                _gather = first + .66f * second;
                _follow = .94f * first + .79f * last;
                _curl = first + .74f * second + .33f * last;
            }
            Contraction = _mix * (Pulse(u,.022f,.089f,.113f,.228f) +
                .83f * Pulse(u,.374f,.445f,.48f,.592f) + .57f * Pulse(u,.718f,.779f,.80f,.91f));
            float fatigue = count == 1 ? 1f : 1f - .42f * Smooth(progress);
            float ground = fatigue * _weight * Math.Min(1f, first + .85f * second + .53f * last + .44f * _extend);
            Effort = ((1f - _mix) * fall + _mix * ground) * Smooth((duration - time) / .48f);
        }

        private float Blend(float a, float b) => a + (b - a) * _mix;

        internal Pose Target(Region part, int side, float twist)
        {
            bool near = side == _side;
            bool free = side == _freeSide;
            float leg = near ? 1f : (_legHit ? .44f : .69f);
            float draw = free ? _pull : _other;
            float tuck = free ? _gather : _follow;
            float push = free ? _extend : .33f * _extend;
            float turn = twist * Blend(_side * _tip, _freeSide * _roll);
            float cover = near ? _tuck : .55f * _curl;
            float reach = near ? .12f * _reach : _reach;
            switch (part)
            {
                case Region.Knee:
                    return new Pose(Blend(1.85f * leg * _knee,
                        Math.Max(.18f + (free ? 2.03f : 1.74f) * tuck, .24f + 1.78f * draw - .63f * push)));
                case Region.Hip:
                    return new Pose(Blend((.72f * _knee + .53f * _bend - .12f * _brace) * leg,
                        Math.Max(.14f + (free ? 1.66f : 1.35f) * tuck, .14f + 1.49f * draw - .26f * push)),
                        -.32f * turn,
                        side * twist * Blend(.14f * _knee, .10f + .21f * draw + .13f * push));
                case Region.Spine:
                    return new Pose(Blend(.38f * _shock + (_belly ? .74f : .56f) * _bend + .12f * _tip,
                        .39f * _curl + .21f * _lift + .27f * _gather - .12f * _extend),
                        Blend(.46f, -.14f) * turn,
                        twist * Blend(-.46f * _side * _tip, -.36f * _freeSide * (_pull - _other)));
                case Region.Shoulder:
                    return new Pose(Blend(.60f * _hand + .16f * _shock + (near ? .09f : .49f) * _brace,
                        .23f + .58f * cover + 1.18f * reach),
                        -side * Blend(.49f * _hand, .64f * cover - .24f * reach),
                        -side * Blend(.17f * _hand, .33f * cover - .39f * reach));
                case Region.Elbow:
                    float fold = near && _armHit ? 1.03f : .76f;
                    return new Pose(Blend(.96f + fold * _hand - (near ? 0f : .82f * _brace),
                        Math.Max(.19f, .66f + 1.39f * cover - .82f * reach)));
                case Region.Head:
                    return new Pose(Blend(.24f * _bend + .16f * _shock, .27f * _lift + .08f * _curl),
                        -.30f * turn);
                default:
                    return new Pose(Blend(.18f * _knee, .18f * draw - .14f * push));
            }
        }

        // A joint constrained by the ground has a much higher effective
        // inertia than two free bodies. Build extra torque only if movement
        // lags, and drop assistance as soon as the joint gains speed.
        internal static float Assist(ref float load, float error, float velocity, float dt, float limit)
        {
            float speed = Math.Abs(velocity);
            float lag = Math.Min(1f, Math.Abs(error) * 3f) * Math.Max(0f, 1f - speed / 5f);
            load += (lag - load) * Math.Min(1f, dt * 11.5f);
            float direction = Math.Max(-1f, Math.Min(1f, (error - .115f * velocity) * 3f));
            return load * limit * direction * Math.Max(0f, 1f - speed / 6f) * Math.Min(.04f, dt);
        }

        internal static float Impulse(float error, float velocity, float inverseInertia,
            float dt, float limit, float jointRate)
        {
            if (!(dt > 0f && inverseInertia > .00001f && limit > 0f) ||
                float.IsNaN(error) || float.IsNaN(velocity) ||
                float.IsInfinity(error) || float.IsInfinity(velocity)) return 0f;
            float speed = Math.Max(-6.5f, Math.Min(6.5f, error * 16f)) * jointRate;
            float delta = (speed - velocity) * Math.Min(.82f, dt * 33f);
            float cap = limit * Math.Min(.04f, dt);
            return Math.Max(-cap, Math.Min(cap, delta / inverseInertia));
        }
    }
}
