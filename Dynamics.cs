// Agony Motion 2.0.0. Bounded hit, support and pitch responses. See NOTICE.
using System;
using UnityEngine;

namespace AgonyMotion
{
    internal static class Dynamics
    {
        internal static float LocalImpulse(float raw, float mass, float shock, float setting)
        {
            if (!(raw > 0f && mass > 0f && setting > 0f) ||
                !float.IsFinite(raw + mass + shock + setting)) return 0f;
            float cap = Math.Min(5.5f, .78f * mass);
            return Math.Min(raw, cap) * (.56f + .44f * Math.Clamp(shock,0f,1f)) * Math.Min(setting,1f);
        }

        internal static float KickSpeed(float setting, float shock, bool limb)
        {
            if (!float.IsFinite(setting + shock)) return 0f;
            float x = Math.Clamp(setting, 0f, 1f);
            return x * (.55f + .45f*x) * (.32f + .91f * Math.Clamp(shock,0f,1f)) *
                (limb ? .56f : 1f);
        }

        internal static float Sink(float flex, float other, float drop, float down, float buckle)
        {
            if (!(flex >= 0f && other >= 0f && drop < .31f && down < 1.45f)) return 0f;
            return StumblePlan.Ramp((Math.Min(flex,other)-67f)/29f) * buckle *
                StumblePlan.Ramp((.31f-drop)/.14f) * StumblePlan.Ramp((1.45f-down)/.9f);
        }

        internal static int PitchSide(float speed, float projected, float tilt, float spin)
        {
            if (!(speed >= .55f && Math.Abs(spin) < 4.5f && Math.Abs(tilt) < .78f)) return 0;
            if (projected < -.39f && tilt < .27f) return -1;
            return projected > .72f && tilt > -.19f ? 1 : 0;
        }

        internal static float PitchGain(float time, float vertical, float rate)
        {
            if (!(time >= 0f && time < .77f && vertical > -.73f && rate > -2f && rate < 6.4f)) return 0f;
            return StumblePlan.Ramp((time+.018f)/.105f) * StumblePlan.Ramp((.77f-time)/.22f) *
                StumblePlan.Ramp((vertical+.73f)/.44f);
        }
    }

    internal sealed partial class Motion
    {
        private float _pushSetting, _rawImpulse, _kickApplied, _sinkPeak;
        private Vector3 _kick;
        private bool _tryTumble, _checkedTumble, _tumbling;
        private int _pitchSide;
        private string _rollEnd = "off";
        private Vector3 _pitchAxis;
        private float _foldRoll, _maxPitch, _lastPitch, _bestPitchTime, _inversion;

        private void QueueImpact(Vector3 direction, float damage, float force)
        {
            if (_pushSetting <= 0f || _start - _created >= .1f ||
                !(_rawImpulse > 0f || damage > 0f || force > 0f) ||
                !(direction.sqrMagnitude > .0001f && float.IsFinite(direction.sqrMagnitude))) return;
            Vector3 axis = direction.normalized;
            axis.y = Mathf.Clamp(axis.y, -.38f, .12f);
            _kick = axis * Dynamics.KickSpeed(_pushSetting, _shock, _hurtArm != 0 || _weakLeg != 0);
        }

        private void ApplyImpact(float age, float strength)
        {
            if (!(_kick.sqrMagnitude > 0f)) return;
            if (age <= .10f && _torso != null && _torso.isKinematic) return;
            Vector3 kick = _kick;
            _kick = Vector3.zero;
            if (age > .12f || _rhythm.Settled || _torso == null || _torso.isKinematic ||
                _chestIndex < 0 || _segments[_chestIndex].Detached || !(strength > 0f)) return;
            // Do not add a second full kick to a fast departing chest.
            float speed = Vector3.Dot(_torso.linearVelocity, kick.normalized);
            float limit = Math.Max(0f, 4.9f - speed);
            _kickApplied = Math.Min(limit, kick.magnitude);
            if (_kickApplied > 0f)
                _torso.AddForce(kick.normalized * _kickApplied, ForceMode.VelocityChange);
        }

        private void YieldHips(float dt, float strength)
        {
            if (!_striding || !_supported || _buckle <= 0f || _pelvis.isKinematic ||
                _stumble.Leg != -_swingSide || _flexAtLoad < 0f) return;
            int other = _stumble.Leg < 0 ? _rightShin : _leftShin;
            float sink = Dynamics.Sink(_flexAtLoad, KneeFlex(other), HipDrop(),
                -_pelvis.linearVelocity.y, _buckle) * Math.Min(1f, strength);
            if (sink <= 0f) return;
            _sinkPeak = Math.Max(_sinkPeak,sink);
            _pelvis.AddForce(-Vector3.up * (sink * 7.2f * Math.Min(dt,.025f)), ForceMode.VelocityChange);
        }

        // Latch the pitch axis once after leaving support. Read actual travel
        // in the current body frame; a yaw turn may have reversed the facing.
        private void Tumble(float age, float dt, float strength)
        {
            _foldRoll = 0f;
            if (!_tryTumble || _striding || (_checkedTumble && !_tumbling)) return;
            float t = Math.Max(0f,age-_strideTime) * _tempo;
            _rollEnd = "support";
            if (_pelvis == null || _torso == null || _torso.isKinematic || _pelvis.isKinematic ||
                _transfers < 1 || BrokenChain() || !(strength > 0f) ||
                _exit == "edge" || _exit == "lostFloor" || _exit == "obstacle")
            { _checkedTumble = true; _tumbling = false; return; }
            Vector3 p = _pelvis.worldCenterOfMass, c = _torso.worldCenterOfMass;
            Vector3 trunk = c - p;
            if (!(trunk.sqrMagnitude > .025f && trunk.sqrMagnitude < .64f))
            { _checkedTumble = true; _tumbling = false; return; }
            Vector3 up = trunk.normalized;
            if (!_checkedTumble)
            {
                _checkedTumble = true;
                _rollEnd = "pose";
                if (_rhythm.Settled || !_canFall || t > .12f || up.y < .57f ||
                    _lastRight.sqrMagnitude < .5f || Mathf.Abs(_grade)+Mathf.Abs(_crossSlope) > .42f ||
                    !Surface(p - Vector3.up*.39f, out float floor, out _) ||
                    p.y - floor < .39f || p.y - floor > 1.16f) return;
                Vector3 front = Vector3.Cross(_lastRight,Vector3.up);
                float forward = Vector3.Dot(_pelvis.linearVelocity*.7f + _torso.linearVelocity*.3f,front);
                int side = Dynamics.PitchSide(_motionSpeed,forward,Vector3.Dot(up,front),_pelvis.angularVelocity.y);
                if (side == 0) { _rollEnd = "momentum"; return; }
                _pitchSide = side;
                _pitchAxis = _lastRight * side;
                _tumbling = true;
                _carryDone = true;
                _bestPitchTime = t;
            }
            Vector3 tangent = Vector3.Cross(_pitchAxis, trunk);
            float span = tangent.magnitude;
            float pitch = Mathf.Atan2(Vector3.Dot(up,Vector3.Cross(_pitchAxis,Vector3.up)), up.y);
            _inversion = Math.Max(_inversion,p.y-c.y);
            if (pitch > _lastPitch + .07f) { _lastPitch = pitch; _bestPitchTime = t; }
            _maxPitch = Math.Max(_maxPitch,pitch);
            if (t >= .77f || span < .13f || up.y < -.73f || t-_bestPitchTime > .24f ||
                pitch < -.50f || !Surface((p.y<c.y?p:c)-Vector3.up*.25f,out float surface,out _) ||
                Math.Min(p.y,c.y) - surface > 1.1f || Math.Min(p.y,c.y) < surface-.04f)
            {
                _rollEnd = up.y < -.73f ? "inverted" : t >= .77f ? "timeout" :
                    t-_bestPitchTime > .24f ? "stalled" : "geometry";
                _tumbling=false;
                return;
            }
            _rollEnd = "active";
            tangent = tangent.normalized;
            float relative = Vector3.Dot(_torso.linearVelocity - _pelvis.linearVelocity, tangent);
            float rate = relative / span;
            float gain = Dynamics.PitchGain(t,up.y,rate) * Math.Min(1f,strength);
            if (rate < -2f && t > .11f) { _rollEnd="reversal"; _tumbling=false; return; }
            _foldRoll = StumblePlan.Ramp(t/.18f)*StumblePlan.Ramp((.77f-t)/.18f);
            if (gain <= 0f) return;
            float wanted = Math.Min(5.8f, (3.95f + .42f*Math.Min(2f,_motionSpeed))*_stepRate);
            float reduced = 1f/(1f/_torso.mass+1f/_pelvis.mass);
            // Equal and opposite impulses: pitch without launching the body.
            Vector3 impulse = tangent * (gain * reduced *
                Mathf.Clamp(wanted * span - relative,0f,Math.Min(dt,.025f)*24f));
            _torso.AddForce(impulse, ForceMode.Impulse);
            _pelvis.AddForce(-impulse, ForceMode.Impulse);
            float rateP = Vector3.Dot(_pelvis.angularVelocity,_pitchAxis);
            float rateC = Vector3.Dot(_torso.angularVelocity,_pitchAxis);
            float cap = Math.Min(dt,.025f)*38f;
            _pelvis.AddTorque(_pitchAxis*(gain*Mathf.Clamp(wanted-rateP,0f,cap)),ForceMode.VelocityChange);
            _torso.AddTorque(_pitchAxis*(gain*Mathf.Clamp(wanted-rateC,0f,cap)),ForceMode.VelocityChange);
        }

        private Pose TuckRoll(Region part, int side, Pose pose)
        {
            float target;
            switch(part)
            {
                case Region.Hip: target = (_pitchSide < 0 ? 1.69f : 1.38f) + .11f*side*_softSide; break;
                case Region.Knee: target = (_pitchSide < 0 ? 1.39f : 1.85f) - .16f*side*_softSide; break;
                case Region.Spine: target = .66f; break;
                case Region.Head: target = .26f; break;
                default: return pose;
            }
            return new Pose(pose.Bend + (target-pose.Bend)*_foldRoll,
                pose.Turn*(1f-.62f*_foldRoll),pose.Lean*(1f-.60f*_foldRoll));
        }
    }
}
