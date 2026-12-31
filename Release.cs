// Agony Motion 2.0.0 for SPT 5.0. Modified for Unity 6 and IL2CPP. See NOTICE.
using System;
using UnityEngine;

namespace AgonyMotion
{
    internal sealed partial class Motion
    {
        private float _reserve, _yield, _control, _naturalPeriod, _lowHold;
        private int _softSide;
        private bool _automatic, _limp, _lastEffort;
        private bool _running => !_shuffle && _motionSpeed >= 1.55f;
        private float _hipSpeedAtHit, _initialSpan;
        private float Progress => (_strideIndex + _stepPhase) / _stepCount;

        private float TravelSpeed() =>
            Vector3.Dot(_pelvis.linearVelocity * .62f + _torso.linearVelocity * .38f, _heading);

        // Sample only once. The existing hit, gait and support determine the
        // motion; variation changes the effort available to arrest that fall.
        private void PrepareRecovery()
        {
            float variation = (Rhythm.Mix(_seed ^ 0xC3841u) & 1023) / 1023f;
            float injury = _part == EBodyPart.Head ? (_headResponse ? .08f : .28f) : _weakLeg != 0 ? .20f : 0f;
            _reserve = Mathf.Clamp(.24f + .86f * variation - .33f * _shock - injury, 0f, 1f);
            _limp = !_headResponse && _reserve < .12f && _shock > .38f && (_weakLeg != 0 || _part == EBodyPart.Head);
            _softSide = _weakLeg != 0 ? _weakLeg : Mathf.Abs(_impactSide) > .23f ?
                (_impactSide > 0f ? 1 : -1) : _rhythm.LeadingSide;
            _yield = .24f + .65f * ((Rhythm.Mix(_seed ^ 0x42a75u) & 1023) / 1023f);
        }

        private void PlanRecovery(float cadence)
        {
            _automatic = _strideTime <= 0f;
            // Keep the 2.3.1 support window independent of how fast the
            // foot swings. A fast first landing must leave room for the other foot.
            if (_automatic) _strideTime = .72f + .14f * (Rhythm.Mix(_seed ^ 619u) & 255) / 255f;
            else _strideTime = Math.Max(.185f, _strideTime);
            float tempo = Mathf.Clamp(cadence, 2.8f, 5.4f);
            _naturalPeriod = Mathf.Clamp(1f / tempo, .185f, .32f);
            _stepCount = Math.Min(4, Math.Max(1, (int)(_strideTime / _naturalPeriod + .5f)));
            if (_motionSpeed < .35f) _stepCount = Math.Min(2, _stepCount);
            _naturalPeriod = Math.Min(_naturalPeriod, _strideTime / _stepCount);
            _control = 1f;
        }

        private float HipDrop()
        {
            return _hipHeight + (_supportFloor - _baseFloor) - _pelvis.worldCenterOfMass.y;
        }

        // Keep support through a real exchange. Only a collapse, loss of
        // contact, a blocked step or the configured clock can cut it short.
        private string RecoveryLimit(float dt)
        {
            float drop = HipDrop();
            float downward = -_pelvis.linearVelocity.y;
            float trunk = (_torso.worldCenterOfMass - _pelvis.worldCenterOfMass).normalized.y;
            if (drop > .18f && downward < .8f) _lowHold += dt;
            float slack = Math.Max((drop - .245f) * 7f, (.70f - trunk) * 5f);
            _control = Math.Min(_control, 1f - Mathf.Clamp(slack, 0f, 1f));
            if (trunk < .55f) return "tilt";
            if (downward > 2.55f) return "descent";
            if (drop > .38f) return "drop";
            if (_lowHold > .105f && drop > .20f) return "lowHold";
            return null;
        }

        private int _shortSteps;
        private string FinishTransfer(float age, float lead, float advance, bool lifted, bool setDown)
        {
            if (!_supported) { _yieldReason = "unloaded"; return "yield"; }
            if (!setDown && !lifted && (_clearance < .04f || advance < .025f)) return "miss";
            if (!setDown && (!lifted || (_passing && lead < .04f) ||
                (_shuffle && !_lastSideLand)) && ++_shortSteps >= 2) return "blocked";
            if (_strideIndex + 1 >= _stepCount) return "complete";
            if (_strideTime - age < Math.Max(.11f, .62f * _naturalPeriod)) return "budget";
            if (_strideIndex > 0 && TravelSpeed() < .12f && _distance > .025f && !TurningOnFoot) return "spent";
            return null;
        }

        // Retain the lost support when EndSteps changes the time origin.
        // Dropping the release factor to zero here would re-tighten both legs.
        private float Relaxation(float age)
        {
            float lost = Mathf.Clamp(age * 6f, 0f, 1f) * (1f - _control);
            if (_striding) return lost;
            return Math.Max(lost, Mathf.Clamp((age - _strideTime) * 6f, 0f, 1f));
        }

        // Let the two sides fold at different rates. Do not change ground gestures.
        private Pose YieldPose(Region part, int side, Pose pose, float age, ref float power)
        {
            if (_rhythm.Settled || (!_canFall && _stepCount == 0 && !_limp)) return pose;
            if (_limp) { power *= .06f; return pose; }
            float relaxed = Relaxation(age);
            if (part == Region.Spine || part == Region.Hip || part == Region.Knee)
                power = Math.Min(power, 1.12f + .68f * _reserve) * (1f - relaxed * (.65f - .48f * _reserve));
            if (part == Region.Spine)
                return new Pose(pose.Bend, pose.Turn + .17f * _softSide * _yield * relaxed,
                    pose.Lean - .28f * _softSide * _yield * relaxed);
            if (part == Region.Hip || part == Region.Knee)
            {
                float fraction = side == _softSide ? .34f : -.38f;
                return new Pose(Mathf.Clamp(pose.Bend + fraction * _yield * relaxed, .02f, 2.2f),
                    pose.Turn, pose.Lean);
            }
            return pose;
        }
    }
}
