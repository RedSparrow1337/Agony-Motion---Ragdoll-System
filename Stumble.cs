// Agony Motion 2.0.0. Step steering and short continuation into the fall. See NOTICE.
using System;
using UnityEngine;

namespace AgonyMotion
{
    internal sealed partial class Motion
    {
        private StumblePlan _stumble;
        private Vector3 _lastRight, _lastChestRight;
        private float _hipYaw, _chestYaw, _pathYaw, _arc, _pathBase, _shoulderLead;
        private float _buckle, _peakBuckle, _carryTurn, _carrySeconds, _stepHipYaw, _stepChestYaw;
        private bool _turnStarted, _directionFixed, _carryDone, _measureYaw;

        private float _pivot, _kneeTarget = 1.75f;
        private float _supportFlex = -1f, _otherFlex = -1f;
        private bool _kneeChosen, _kneeSwitched, _lateSupport;
        private float _peakAhead;

        private void PlanStumble()
        {
            _stumble = StumblePlan.Pick(_seed, Plugin.TurnChance.Value, Plugin.TurnStrength.Value,
                Plugin.CollapseChance.Value, Plugin.Twist.Value, _motionSpeed, _shuffle, _backStep,
                _softSide, _weakLeg, _leadLeg, _stepCount);
            if (_stumble.Goal == 0f) return;
            _pivot = StumblePlan.Ramp((Math.Abs(_stumble.Goal) - .68f) / .95f) *
                (.40f + .60f * StumblePlan.Ramp(Plugin.TurnStrength.Value - 1f));
            float rate = _pelvis.angularVelocity.y * .65f + _torso.angularVelocity.y * .35f;
            if (Mathf.Abs(rate) > .85f && Mathf.Abs(rate) < 7f)
            {
                _stumble = _stumble.Follow(rate);
                _directionFixed = true;
            }
        }

        // Track the horizontal projection of the right axis, which remains
        // meaningful during a forward fall. Skip singularities and discontinuities.
        private static float ReadYaw(Bank frame, Rigidbody body, ref Vector3 previous)
        {
            frame.Axes(body, out Vector3 right, out _, out _);
            right.y = 0f;
            if (!(right.sqrMagnitude > .32f)) { previous = Vector3.zero; return 0f; }
            right.Normalize();
            float delta = previous.sqrMagnitude < .5f ? 0f :
                Mathf.Atan2(Vector3.Cross(previous, right).y, Vector3.Dot(previous, right));
            previous = right;
            return Mathf.Abs(delta) <= .6f ? delta : 0f;
        }

        private void MeasureTurn(float age)
        {
            if (!_measureYaw || _pelvis == null || _torso == null || _pelvis.isKinematic ||
                _torso.isKinematic || _segments[_chestIndex].Detached || _rhythm.Settled) return;
            _hipYaw += ReadYaw(_hipBank, _pelvis, ref _lastRight);
            _chestYaw += ReadYaw(_chestBank, _torso, ref _lastChestRight);
            if (_striding)
            {
                _stepHipYaw = _hipYaw;
                _stepChestYaw = _chestYaw;
                // Commit once, early. Do not reverse a rotation that the
                // inherited gait has already established in the other direction.
                if (!_directionFixed && _stumble.Goal != 0f)
                {
                    if (Mathf.Abs(_hipYaw) >= .13f && age <= .20f)
                    {
                        if (_hipYaw * _stumble.Goal < 0f) _peakAhead = 0f;
                        _stumble = _stumble.Follow(_hipYaw);
                        _directionFixed = true;
                    }
                    else if (age > .20f) _directionFixed = true;
                }
                if (_stumble.Goal != 0f)
                    _peakAhead = Math.Max(_peakAhead, (_chestYaw - _hipYaw) * Math.Sign(_stumble.Goal));
            }
            if (_turnStarted && _forwardFall && (_striding || _carryTurn > 0f) &&
                _lastRight.sqrMagnitude > .5f)
            {
                _fallAxis = _lastRight;
                _facingAtHit = Vector3.Cross(_lastRight, Vector3.up);
            }
        }

        // Keep one coordinate system per swing for ground probes, IK and step
        // measurements. Rebase distance before changing the next stride.
        private void CurveStride(int index)
        {
            if (_stumble.Goal == 0f) return;
            if (index > 0 && _turnStarted)
            {
                // Let a rotating pelvis lead the next placement slightly.
                // Do not advance the arc from velocity alone against a block.
                float sign = Math.Sign(_stumble.Goal);
                float rate = _pelvis.angularVelocity.y * sign;
                float anticipation = _pivot * StumblePlan.Ramp(_hipYaw * sign / .30f) *
                    Mathf.Clamp(rate * .055f, 0f, .22f);
                float change = _stumble.HeadingChange(_hipYaw + sign * anticipation, _pathYaw, _deep);
                if (change != 0f)
                {
                    _pathBase = _distance;
                    _origin = _pelvis.worldCenterOfMass;
                    _pathYaw += change;
                    _heading = (_heading * Mathf.Cos(change) + _lateral * Mathf.Sin(change)).normalized;
                    _lateral = Vector3.Cross(Vector3.up, _heading);
                    _bodySide = _heading * _across + _lateral * _along;
                    if (Surface(_stancePoint, out _, out Vector3 normal)) ReadSlope(normal);
                }
            }
            _arc = _stumble.Curve(_pathYaw) * (_shuffle ? .44f : .91f);
        }

        private Vector3 KneeForward => _turnStarted && _lastRight.sqrMagnitude > .5f
            ? Vector3.Cross(_lastRight, Vector3.up) : _heading * _along - _lateral * _across;

        // Geometry is available with diagnostics off. Skip missing or
        // detached links and keep the original plan if a reading is invalid.
        private float KneeFlex(int index)
        {
            if (index < 0 || index >= _length) return -1f;
            ref Segment link = ref _segments[index];
            if (link.Part != Region.Knee || link.Detached || link.Upstream < 0 ||
                _segments[link.Upstream].Part != Region.Hip || link.Body == null || link.Parent == null)
                return -1f;
            Vector3 joint = link.Body.position;
            Vector3 thigh = joint - link.Parent.position;
            Vector3 shin = link.Body.worldCenterOfMass - joint;
            if (!(thigh.sqrMagnitude >= .01f && shin.sqrMagnitude >= .0001f)) return -1f;
            return Mathf.Atan2(Vector3.Cross(thigh, shin).magnitude, Vector3.Dot(thigh, shin)) * Mathf.Rad2Deg;
        }

        private bool BuckleStance(float strength, float age)
        {
            if (_stumble.Leg == 0 || !_supported || _torso.isKinematic || !(strength > 0f) || _control <= 0f)
                return false;
            if (!_kneeChosen && _stepPhase <= .35f && _strideIndex+1 < _stepCount &&
                (_stumble.Step == _strideIndex || (_strideIndex == _stepCount-2 && _stumble.Step == _strideIndex+1)))
            {
                _kneeChosen = true;
                int loaded = _swingSide > 0 ? _leftShin : _rightShin;
                int other = _swingSide > 0 ? _rightShin : _leftShin;
                _supportFlex = KneeFlex(loaded);
                _otherFlex = KneeFlex(other);
                bool canWait = _strideTime - age > (1.90f - _stepPhase) * _stepPeriod &&
                    _control >= .78f;
                _supportBias = _strideIndex > 0 ? SupportBias() : 0f;
                var choice = _stumble.ChooseKnee(_strideIndex, _stepCount, -_swingSide, _weakLeg,
                    _supportFlex, _otherFlex, canWait, _supportBias);
                if (!_shuffle && _shortSteps <= 1 && _peakSlip < .065f && choice.Leg == _stumble.Leg)
                {
                    choice = choice.LateSupport(_strideIndex, _stepCount, -_swingSide, _weakLeg,
                        _hipYaw, _pelvis.angularVelocity.y, _supportFlex, _otherFlex, canWait);
                    _lateSupport = choice.Leg != _stumble.Leg;
                }
                _kneeSwitched = choice.Leg != _stumble.Leg;
                _stumble = choice;
            }
            float requested = _stumble.Buckle(_strideIndex, -_swingSide, _stepPhase, age, _stepRate);
            if (requested > 0f && _peakBuckle == 0f)
            {
                float actual = KneeFlex(_swingSide > 0 ? _leftShin : _rightShin);
                if (actual >= 0f)
                {
                    _flexAtLoad = actual;
                    _kneeTarget = StumblePlan.KneeGoal(actual);
                }
            }
            _buckle = Math.Max(_buckle, requested);
            _peakBuckle = Math.Max(_buckle, _peakBuckle);
            return _buckle >= .999f;
        }

        private void SteerStumble(float age, float dt, float strength)
        {
            _shoulderLead = 0f;
            if (_stumble.Goal == 0f || !_supported || !(Plugin.Twist.Value > 0f) ||
                _torso.isKinematic || !(strength > 0f) || _control <= 0f) return;
            _turnStarted = true;
            float weight = Math.Min(1f, strength) * _control * (1f - .40f * _buckle);
            float sign = Math.Sign(_stumble.Goal);
            float remaining = Math.Max(0f, (_stumble.Goal - _hipYaw) * sign);
            float split = sign * (_chestYaw - _hipYaw);
            float lead = Math.Min(.70f + .08f * _pivot, (.62f + .18f * _pivot) * remaining);
            if (!_shuffle && split < .30f)
                lead += .085f * _pivot * StumblePlan.Ramp(remaining) *
                    (1f - StumblePlan.Ramp(Math.Max(0f, split) / .30f));
            float ease = 1f - .60f * StumblePlan.Ramp((split - .52f) / .30f);
            _shoulderLead = sign * lead * StumblePlan.Ramp(age * _stepRate / .068f) * weight * ease;
            float lag = sign * (_hipYaw - _pathYaw);
            weight *= 1f - StumblePlan.Ramp((lag - 1.05f) / .60f);
            DriveTurn(age, dt, weight);
        }

        // Couple the arms and free thigh to the angular velocity change.
        // Equal and opposite impulses about the trunk add no net travel or lift.
        // The loaded leg remains a pivot, never a world-space rotation target.
        private void DriveTurn(float age, float dt, float weight)
        {
            if (!(weight > 0f)) return;
            float split = _chestYaw - _hipYaw;
            float boost = _striding ? _pivot : 0f;
            float hip = _stumble.SupportedDrive(_hipYaw, _pelvis.angularVelocity.y, age,
                _stepRate, dt, split, _shoulderLead, boost, false) * weight;
            float chest = _stumble.SupportedDrive(_chestYaw, _torso.angularVelocity.y, age,
                _stepRate, dt, split, _shoulderLead, boost, true) * weight;
            _pelvis.AddTorque(Vector3.up * hip, ForceMode.VelocityChange);
            _torso.AddTorque(Vector3.up * chest, ForceMode.VelocityChange);
            if (Mathf.Abs(hip) + Mathf.Abs(chest) < .001f) return;
            Vector3 center = _torso.worldCenterOfMass;
            Vector3 pivot = _pelvis.worldCenterOfMass;
            Vector3 arms = Vector3.zero, thighs = Vector3.zero;
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                bool leg = link.Part == Region.Hip;
                if (leg ? _striding && link.Side != _swingSide :
                    link.Part != Region.Shoulder && link.Part != Region.Elbow) continue;
                if (link.Detached || link.Body.isKinematic) continue;
                Vector3 lever = link.Body.worldCenterOfMass - (leg ? pivot : center);
                Vector3 dv = Vector3.Cross(Vector3.up, lever) * (leg ? hip : chest);
                float limit = (20f + 6f * boost) * Math.Min(dt, .025f);
                if (dv.sqrMagnitude > limit * limit) dv = dv.normalized * limit;
                Vector3 impulse = dv * (link.Body.mass * (.74f + .18f * boost));
                link.Body.AddForce(impulse, ForceMode.Impulse);
                if (leg) thighs += impulse;
                else arms += impulse;
            }
            _torso.AddForce(-arms, ForceMode.Impulse);
            _pelvis.AddForce(-thighs, ForceMode.Impulse);
        }

        private void ContinueTurn(float age, float dt, float strength)
        {
            _carryTurn = 0f;
            if (_striding || !_turnStarted || _carryDone) return;
            _carryDone = true;
            float elapsed = Math.Max(0f, age - _strideTime);
            if (!_canFall || _rhythm.Settled || !(Plugin.Twist.Value > 0f) ||
                elapsed * _stepRate >= .48f || _pelvis == null || _torso == null ||
                _pelvis.isKinematic || _torso.isKinematic || BrokenChain() ||
                _exit == "edge" || _exit == "lostFloor") return;
            Vector3 hip = _pelvis.worldCenterOfMass, chest = _torso.worldCenterOfMass;
            if (!Surface(hip - Vector3.up * .46f, out float floor, out _)) return;
            float height = chest.y - floor;
            if (Surface(chest, out float local, out _)) height = Math.Min(height, chest.y - local);
            _carryTurn = StumblePlan.Carry(elapsed, _stepRate, height, (chest - hip).normalized.y);
            if (_carryTurn <= 0f) return;
            _carryDone = false;
            _carrySeconds += dt;
            DriveTurn(age, dt, .76f * _carryTurn * Math.Min(1f, strength));
        }

        private Pose StumblePose(Region part, int side, Pose pose, float age)
        {
            float fade = _striding ? 1f : 1f - StumblePlan.Ramp((age - _strideTime) * _tempo / .34f);
            if (fade <= 0f) return pose;
            float fold = Math.Max(_buckle * fade, _foldAssist);
            if (part == Region.Spine)
            {
                float lead = _shoulderLead * fade;
                return new Pose(pose.Bend, pose.Turn + lead,
                    pose.Lean - .28f * lead - .16f * _stumble.Leg * fold);
            }
            if (_striding && part == Region.Hip && side == _swingSide && _supported)
            {
                float sweep = 4f * _stepPhase * (1f - _stepPhase) * _shoulderLead;
                return new Pose(pose.Bend, pose.Turn + .36f * sweep, pose.Lean + .18f * sweep * _along);
            }
            if (fold <= 0f || side != _stumble.Leg) return pose;
            if (part == Region.Knee)
            {
                float target = Math.Min(2.09f, _kneeTarget + .18f * _foldAssist);
                return new Pose(pose.Bend + Math.Max(0f, target - pose.Bend) * fold, pose.Turn, pose.Lean);
            }
            if (part == Region.Hip)
                return new Pose(pose.Bend + Math.Max(0f, .78f - pose.Bend) * fold,
                    pose.Turn - .12f * side * fold, pose.Lean - .13f * side * fold);
            return pose;
        }
    }
}
