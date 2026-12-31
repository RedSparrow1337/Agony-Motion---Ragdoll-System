// Agony Motion 2.0.0. Transitions between support, release and contact. See NOTICE.
using System;
using UnityEngine;

namespace AgonyMotion
{
    internal sealed partial class Motion
    {
        private bool _deep, _cutStep;
        private float _pivotLoad, _peakPivotLoad, _swingLag, _peakLag;
        private float _flexAtLoad = -1f, _foldAssist, _peakAssist, _supportBias;

        // At a transfer, the old stance foot has
        // just unloaded. A raised ankle cannot be selected as current support.
        private float SupportBias()
        {
            Vector3 center = _pelvis.worldCenterOfMass * .62f + _torso.worldCenterOfMass * .38f;
            Vector3 load = center + _pelvis.linearVelocity * .06f;
            Vector3 a = load - _stancePoint, b = load - _swingFrom;
            a.y = b.y = 0f;
            return Mathf.Clamp((b.magnitude - a.magnitude) * 78f, -18f, 18f);
        }

        private bool TurningOnFoot => _deep && _supported && _control > .78f &&
            _stumble.Goal * _pelvis.angularVelocity.y > 4f && Mathf.Abs(_pelvis.angularVelocity.y) < 7f &&
            (_stumble.Goal - _hipYaw) * Math.Sign(_stumble.Goal) > .28f;

        private void PreparePivot(int index, float age)
        {
            _swingLag = _pivotLoad = 0f;
            if (index != 2 || _shuffle || _pivot < .80f || _peakBuckle > 0f ||
                _kneeChosen || _transfers != 1 || _naturalPeriod <= 0f) return;
            float remaining = Math.Min(_strideTime, _duration) - age;
            bool stable = _turnStarted && _weakLeg == 0 && _shortSteps <= 1 &&
                HipDrop() < .18f && _pelvis.linearVelocity.y > -1.35f && _lastRight.sqrMagnitude > .5f;
            _stumble = _stumble.ExtendTurn(_stepCount, _hipYaw, _pelvis.angularVelocity.y,
                remaining / _naturalPeriod, _control, _peakSlip,
                Mathf.Abs(_grade) + Mathf.Abs(_crossSlope), stable, out _deep);
            if (_deep && (_stumble.Leg == 0 || _stumble.Step == 4)) _stepCount = 5;
        }

        // Preserve the tangential component of an existing rotation in the
        // travel controller. The friction joint remains free to yield.
        private Vector3 PivotVelocity()
        {
            _pivotLoad = 0f;
            if (!_supported || _strideIndex < 1 || _pivot <= 0f || _shuffle ||
                _stumble.Goal == 0f || _weakLeg == -_swingSide || _cutStep) return Vector3.zero;
            float rate = _pelvis.angularVelocity.y;
            if (!(rate * _stumble.Goal > 0f && Mathf.Abs(rate) < 7f)) return Vector3.zero;
            Vector3 radius = _pelvis.worldCenterOfMass - _stancePoint;
            radius.y = 0f;
            float weight = StumblePlan.Ramp((.42f - radius.magnitude) / .22f) *
                StumblePlan.Ramp((Mathf.Abs(rate) - .8f) / 2f) * _pivot * _control *
                (1f - _buckle) * (_deep ? .82f : .26f);
            _pivotLoad = weight;
            _peakPivotLoad = Math.Max(weight, _peakPivotLoad);
            Vector3 tangent = Vector3.Cross(Vector3.up, radius) * rate;
            if (tangent.sqrMagnitude > 1f) tangent.Normalize();
            return tangent * weight;
        }

        // Shorten the last swing as balance runs out. Keep the landing
        // probes and normal per-step clock, including the collision exits.
        private bool LosingStep(float advance, float gap)
        {
            if (!_supported || _strideIndex < 1 || _shuffle || _stepPhase < .34f ||
                _stepPhase > .83f || _buckle > 0f || (_stumble.Step == _strideIndex &&
                _stumble.Leg != 0) || _control <= 0f || gap <= .03f) return false;
            float down = -_pelvis.linearVelocity.y;
            float drop = HipDrop();
            bool late = advance < .57f * _footReach && _stepPhase > .47f;
            // Do not steal a clean exchange or a planned buckle. Allow a
            // falling pelvis to release before the hard tilt/drop exits.
            return down > .62f && (_imbalance > .45f || _control < .74f) &&
                (_control < .73f || late && drop > .115f ||
                drop > .19f && down > 1.18f && _stepPhase > .49f);
        }

        // Reduce both lift and forward reach. The original controller
        // still checks spacing, floor height and touchdown before transfer.
        private void SwingProfile(ref float rise, ref float length, ref float moveTime)
        {
            if (_swingLag <= 0f || !_supported) return;
            // Keep a single low arc, even near full extension.
            rise *= 1f - 1.36f * _swingLag;
            length *= 1f - .54f * _swingLag;
            moveTime += .24f * _swingLag;
        }

        private void TrailFoot()
        {
            if (!_supported || _strideIndex < 1 || _shuffle || _swingLag > 0f ||
                _stepPhase > .28f || _liftStart > .20f ||
                Mathf.Abs(_landingY - _swingFloor) > .06f ||
                Mathf.Abs(_grade) + Mathf.Abs(_crossSlope) > .24f) return;
            bool ending = _strideIndex == _stepCount - 1 ||
                _stumble.Leg != 0 && _strideIndex == _stumble.Step;
            if (!ending || (_stumble.Leg != 0 && !_kneeChosen &&
                _strideIndex + 1 < _stepCount)) return;
            float strain = Math.Max(_imbalance, 1f - _control);
            if (_deep) strain = Math.Max(.55f, strain);
            float amount = StumblePlan.Ramp((strain - .18f) / .62f);
            _swingLag = .54f * amount * (1.45f - .45f * amount);
            _peakLag = Math.Max(_peakLag, _swingLag);
        }

        // Use the measured response, independently of diagnostics. Only
        // help a lagging knee during loading and the first instants of release.
        private void AssistFold(float age)
        {
            _foldAssist = 0f;
            if (_buckle <= 0f || _flexAtLoad < 0f || _rhythm.Settled ||
                (_striding ? !_supported : _exit != "buckle")) return;
            float t = _striding ? 0f : Math.Max(0f, age - _strideTime) * _tempo;
            if (t >= .21f) return;
            int index = _stumble.Leg < 0 ? _leftShin : _rightShin;
            float actual = KneeFlex(index);
            if (!(actual >= 0f && actual < 103f)) return;
            float need = StumblePlan.Ramp((Math.Min(_flexAtLoad + 26f, 103f) - actual) / 22f);
            _foldAssist = need * _buckle * (1f - StumblePlan.Ramp(t / .21f));
            _peakAssist = Math.Max(_peakAssist, _foldAssist);
        }

        private bool _landingRead;
        private float _landTime, _coast, _coastPeak, _maxCoast, _asymmetry;
        private int _lateLeg;

        // A timeout alone isn't contact. Sample a low torso or hip once
        // the ground controller takes over. Never add spin after impact.
        private void ContactBlend(float age)
        {
            _coast = _asymmetry = 0f;
            if (!_rhythm.Settled || _striding || _transfers < 1) return;
            if (_landingRead ? (age - _landTime) * _tempo >= .48f : age - _rhythm.GroundAt > .32f) return;
            if (_pelvis == null || _torso == null || _torso.isKinematic ||
                _pelvis.isKinematic || BrokenChain()) return;
            if (!_landingRead)
            {
                Vector3 p = _pelvis.worldCenterOfMass, c = _torso.worldCenterOfMass;
                Vector3 low = p.y < c.y ? p : c;
                if (!Surface(low, out float floor, out _) || low.y - floor > .30f || low.y < floor) return;
                _landingRead = true;
                _landTime = age;
                float l = KneeFlex(_leftShin), r = KneeFlex(_rightShin);
                if (l >= 0f && r >= 0f)
                    _lateLeg = Mathf.Abs(l-r) > 12f ? (l > r ? -1 : 1) :
                        (_peakBuckle > 0f ? _stumble.Leg : _swingSide);
                float rate = (_pelvis.angularVelocity.y + _torso.angularVelocity.y) * .5f;
                if (_turnStarted && rate * _stepHipYaw > 0f && Mathf.Abs(rate) < 7f)
                    _coastPeak = StumblePlan.Ramp((Mathf.Abs(rate) - .45f) / 2.4f);
            }
            float t = (age - _landTime) * _tempo;
            if (_coastPeak > 0f)
            {
                float rate = (_pelvis.angularVelocity.y + _torso.angularVelocity.y) * .5f;
                if (rate * _stepHipYaw <= 0f || Mathf.Abs(rate) >= 7f) _coastPeak = 0f;
                _maxCoast = Math.Max(_maxCoast, _coastPeak);
                _coast = _coastPeak * (1f - StumblePlan.Ramp(t / .32f));
            }
            if (_lateLeg != 0)
                _asymmetry = StumblePlan.Ramp(t / .09f) * (1f - StumblePlan.Ramp((t - .12f) / .36f));
        }

        private void TransitionPower(Region part, int side, float age, ref float power)
        {
            if (part == Region.Spine || part == Region.Hip) power *= 1f - .46f * _coast;
            if (part != Region.Knee && part != Region.Hip) return;
            if (_foldAssist > 0f && power > 0f && side == _stumble.Leg)
                power += Math.Min(power * .55f, Math.Max(0f, 1.10f - power)) * _foldAssist;
            if (side == _swingSide && _striding && _supported)
                power *= 1f - _swingLag * .55f;
            if (side == _swingSide && _cutStep && !_rhythm.Settled)
                power *= .32f + .68f * StumblePlan.Ramp((age - _strideTime) * _tempo / .18f);
            if (side == _lateLeg) power *= 1f - .64f * _asymmetry;
        }
    }
}
