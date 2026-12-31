// Agony Motion 2.0.0 for SPT 5.0. Modified for Unity 6 and IL2CPP. See NOTICE.
using System;
using UnityEngine;

namespace AgonyMotion
{
    internal sealed partial class Motion
    {
        private enum ArmStyle { Loose, Out, Brace, Low, Reach }
        private uint _seed;
        private EBodyPart _part;
        private ArmStyle _leftArm, _rightArm;
        private float _lastRound, _reachEnd, _rollGoal, _hipGoal;
        private bool _bullet, _directed;
        private float _along, _across, _motionSpeed;
        private string _directionSource = "none";
        private float _footReach, _phaseStart, _stepPeriod, _legHeight;
        private int _plants;
        private int _clearSteps, _lastClear, _stepPairs;
        private float _clearance, _leadTarget;
        private bool _passing, _wideStep, _backStep;
        private bool _shuffle, _opening, _lastSideLand, _firstClear, _firstPair;
        private int _sideSteps, _sidePairs, _closeOpenPairs;
        private float _configuredDuration, _swingStart, _singleSupport;
        private float _widthAtLift, _reachAcross, _swingFloor, _unloadTime;
        private Vector3 _bodySide;
        private Vector3 _heading;
        private bool _collapseDone;
        private int _leadLeg, _leftShin = -1, _rightShin = -1;
        private float _strideTime, _pace, _distance;
        // Snapshot the controller speed once. All timestamps, grace periods
        // and physics integration still use the game's unscaled-by-mod seconds.
        private float _tempo, _stepRate, _rollRateScale;
        private Vector3 _origin;
        private bool _canFall;
        private int _stepCount, _strideIndex = -1;
        private Vector3 _swingFrom, _stancePoint, _lateral;
        private float _stepLength, _stepPhase;
        private int _swingSide;
        private bool _striding;
        private Rigidbody _anchor;
        private int _anchorIndex = -1;
        private Vector3 _localHit;
        private int _hands;
        private int _beat = -1;
        private float _startFace;

        private void Plan(uint seed, EBodyPart part)
        {
            _seed = seed;
            float tempo = Plugin.Tempo.Value;
            _tempo = float.IsFinite(tempo) ? Mathf.Clamp(tempo, 1f, Plugin.MaxTempo) : 1f;
            _stepRate = 1f + .55f * (_tempo - 1f);
            // Calibrate the two ends of the fast range against 1.2.0's
            // default and full-strength rolls, without reading either slider.
            const float fullRate = (.60f + .20f * 3.2f) * (.8f + .2f * 1.5f + .42f * 1.5f);
            float fast = Rhythm.FastRange(_tempo);
            _rollRateScale = (fullRate * fast + .80f * (1f - fast)) * _tempo;
            _part = part;
            _lastRound = _created;
            _leftArm = (ArmStyle)(Rhythm.Mix(seed ^ 8453u) % 5);
            _rightArm = (ArmStyle)(((int)_leftArm + 1 + (int)(Rhythm.Mix(seed ^ 4181u) % 4)) % 5);
        }

        internal bool IsLaterRound(string id)
        {
            float now = Time.time;
            if (Time.frameCount == _birthFrame)
                return false;
            _lastRound = now;
            return now - _created >= Plugin.ShotGrace.Value;
        }

        private static bool Excluded(EBodyPartColliderType zone)
        {
            switch(zone)
            {
                case EBodyPartColliderType.HeadCommon: case EBodyPartColliderType.ParietalHead:
                case EBodyPartColliderType.BackHead: case EBodyPartColliderType.Ears:
                case EBodyPartColliderType.Eyes: case EBodyPartColliderType.Jaw:
                case EBodyPartColliderType.NeckFront: case EBodyPartColliderType.NeckBack:
                case EBodyPartColliderType.SpineTop: case EBodyPartColliderType.SpineDown:
                case EBodyPartColliderType.PelvisBack: return true;
                default: return false;
            }
        }

        private float _impactSide, _reactionTime;
        private static float Positive(float value) =>
            value > 0f && !float.IsInfinity(value) ? value : 0f;

        // Dimensionless animation weight. The game force and the damage
        // are in different units, so compress each before blending them.
        internal static float ReactionWeight(float impulse, float reference, float damage)
        {
            impulse = Positive(impulse);
            damage = Positive(damage);
            float half = Positive(reference) > 0f ? reference * .57f : 65f;
            float hit = impulse / (impulse + half);
            float wound = damage / (damage + 60f);
            if (impulse == 0f) return wound;
            return damage == 0f ? hit : .65f * hit + .35f * wound;
        }

        // Snapshot the hit before scaling the physics impulse.
        internal void Bullet(Vector3 point, Vector3 direction, EBodyPartColliderType zone,
            float damage = 0f, float playerForce = 0f, float referenceForce = 0f)
        {
            if (_bullet || !Live) return;
            _bullet = true;
            _pace = Plugin.StumbleSpeed.Value;
            _configuredDuration = Plugin.StumbleDuration.Value;
            float force = _ragdoll._hasImpulse ? Positive(_ragdoll._impulseThrust) : 0f;
            _shock = ReactionWeight(force > 0f ? force : playerForce, referenceForce, damage);
            _reactionTime = (.22f + .15f * _shock + .08f * (Rhythm.Mix(_seed ^ 967u) & 255) / 255f) / _tempo;
            _weakLeg = _part == EBodyPart.LeftLeg ? -1 : _part == EBodyPart.RightLeg ? 1 : 0;
            _hurtArm = _part == EBodyPart.LeftArm ? -1 : _part == EBodyPart.RightArm ? 1 : 0;
            if (_pelvis != null && _chestIndex >= 0 && !_rhythm.Settled)
                LoadTrunk();
            _pushSetting = Plugin.Impact.Value;
            LimitHit(_pushSetting);
            if (_chestIndex < 0 || _torso == null || _pelvis == null) return;
            _chestBank.Axes(_torso, out Vector3 right, out Vector3 up, out Vector3 front);
            _impactSide = Mathf.Clamp(Vector3.Dot(point - _torso.worldCenterOfMass, right) * 4f, -1f, 1f);
            _rhythm.React(_shock, _impactSide);
            _headResponse = _part == EBodyPart.Head && Plugin.HeadReaction.Value &&
                up.y > .58f && !_rhythm.Settled;
            PrepareRecovery();
            if (up.y > .48f)
            {
                _canFall = true;
                // Only pre-hit travel can initiate steps. A shot cannot create a gait.
                Vector3 facing = Vector3.ProjectOnPlane(front, Vector3.up).normalized;
                Vector3 sideAxis = Vector3.Cross(Vector3.up, facing);
                Vector3 travel = Vector3.ProjectOnPlane(_pelvis.linearVelocity, Vector3.up);
                _hipSpeedAtHit = travel.magnitude;
                if (travel.sqrMagnitude < .0144f && _tracked && _recentVelocity.sqrMagnitude > .04f)
                    travel = _recentVelocity;
                _motionSpeed = travel.magnitude;
                _forwardSetting = Plugin.ForwardChance.Value;
                _fallAxis = sideAxis;
                _facingAtHit = facing;
                _forwardFall = facing.sqrMagnitude > .5f &&
                    Rhythm.Selected(Rhythm.Mix(_seed ^ 2791u), _forwardSetting);
                if (_motionSpeed > .12f)
                {
                    _heading = travel.normalized;
                    _directionSource = "movement";
                    // The initial pelvis can be capped at 2 m/s even when the
                    // last live sample was a sprint. Keep the ragdoll heading
                    // and use only a recent velocity in the same direction.
                    float previous = Vector3.Dot(_recentVelocity, _heading);
                    if (_tracked && _motionSpeed >= 1.65f && previous > _motionSpeed + .05f &&
                        previous > .90f * _recentVelocity.magnitude && _recentVelocity.sqrMagnitude <= 49f)
                    {
                        _motionSpeed = Math.Min(4.5f, Math.Min(_motionSpeed * 1.85f, previous));
                        _directionSource = "sampled";
                    }
                }
                else
                {
                    _directionSource = "rest";
                    _chestAtHit = _torso.worldCenterOfMass;
                }
                _directed = _heading.sqrMagnitude > .5f;
                _along = Vector3.Dot(_heading, facing);
                _across = Vector3.Dot(_heading, sideAxis);
                _lateral = Vector3.Cross(Vector3.up, _heading);
                // A moving body can still attempt a transfer on a weak leg.
                // Preserve immediate collapse if no safe gait is found.
                _lastEffort = _limp && _motionSpeed > .12f;
                if (_limp && !_lastEffort) _exit = "limp";
                else if (!_directed) _exit = "rest";
                else if (up.y <= .58f) _exit = "posture";
                else if (!Rhythm.Selected(Rhythm.Mix(_seed ^ 557u), Plugin.StumbleChance.Value)) _exit = "chance";
                else PlanSteps();
                _tryTumble = _striding && Plugin.Twist.Value > 0f &&
                    Rhythm.Selected(Rhythm.Mix(_seed ^ 0x5F093u), Plugin.TumbleChance.Value);
                BeginTurnTracking();
                // Only after taking the pre-hit gait snapshot.
                QueueImpact(direction, damage, playerForce);
            }
            if (_part == EBodyPart.Head || _part == EBodyPart.Common || Excluded(zone) ||
                !Rhythm.Selected(Rhythm.Mix(_seed ^ 0x9532u), Plugin.ReachChance.Value)) return;

            bool trunk = _part == EBodyPart.Chest || _part == EBodyPart.Stomach;
            bool arm = _part == EBodyPart.LeftArm || _part == EBodyPart.RightArm;
            int side = _part == EBodyPart.LeftArm || _part == EBodyPart.LeftLeg ? -1 : 1;
            var center = _torso.worldCenterOfMass;
            // Conservative fallback if the hit collider did not identify a back.
            if (trunk && (Vector3.Dot(direction.normalized, front) > .42f ||
                Vector3.Dot(point - center, front) < -.055f)) return;
            Rigidbody hit = _ragdoll._hasImpulse && _ragdoll._impulseRigidbodySpawner != null ?
                _ragdoll._impulseRigidbodySpawner.Rigidbody : null;
            float best = .55f * .55f;
            if (trunk && (point - _pelvis.worldCenterOfMass).sqrMagnitude < best)
            {
                _anchor = _pelvis;
                best = (point - _pelvis.worldCenterOfMass).sqrMagnitude;
                if (hit == _pelvis) best = -1f;
            }
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                bool eligible = trunk ? link.Part == Region.Spine :
                    link.Side == side && (arm ? link.Part == Region.Shoulder || link.Part == Region.Elbow :
                    link.Part == Region.Hip || link.Part == Region.Knee);
                if (!eligible || link.Body == null) continue;
                float dist = (point - link.Body.worldCenterOfMass).sqrMagnitude;
                if (dist > .55f * .55f || (link.Body != hit && dist >= best)) continue;
                _anchor = link.Body;
                _anchorIndex = i;
                best = link.Body == hit ? -1f : dist;
            }
            if (_anchor == null) return;
            _localHit = Quaternion.Inverse(_anchor.rotation) * (point - _anchor.worldCenterOfMass);
            if (trunk) side = Vector3.Dot(point - center, right) < 0f ? -1 : 1;
            // A hand cannot reach its own arm. A distant lower leg will
            // produce an attempt in that direction, not a stretched limb.
            _hands = trunk && Rhythm.Selected(Rhythm.Mix(_seed ^ 7141u), Plugin.BothChance.Value)
                ? 2 : arm ? -side : side;
            _reachEnd = (1.85f + 2.45f * (Rhythm.Mix(_seed ^ 3547u) & 255) / 255f) / _tempo;
        }

        private void PlanSteps()
        {
            _exit = "legs";
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                if (link.Part != Region.Knee || link.Upstream < 0 ||
                    _segments[link.Upstream].Part != Region.Hip) continue;
                // Require two extended legs. Don't try to stand a kneeling bot up.
                if (link.Body.isKinematic || _hipHeight - link.Body.worldCenterOfMass.y < .13f) return;
                if (link.Side < 0) _leftShin = i;
                if (link.Side > 0) _rightShin = i;
            }
            if (_leftShin < 0 || _rightShin < 0) return;
            _origin = _pelvis.worldCenterOfMass;
            if (_hipHeight - Math.Min(_segments[_leftShin].Body.worldCenterOfMass.y,
                _segments[_rightShin].Body.worldCenterOfMass.y) < .375f) return;
            Vector3 gap = _segments[_rightShin].Body.worldCenterOfMass - _segments[_leftShin].Body.worldCenterOfMass;
            float ahead = Vector3.Dot(gap, _heading);
            _leadLeg = Mathf.Abs(ahead) > .06f ? (ahead > 0f ? -1 : 1) : _rhythm.LeadingSide;
            if (Mathf.Abs(_across) > .6f) _leadLeg = _across > 0f ? 1 : -1;
            if (!BeginFooting(_segments[_leftShin].Body, _segments[_rightShin].Body)) return;
            // A nearly planted leading shoe can still have a high inherited speed.
            // In double support, recover with the trailing ankle, in travel space.
            Vector3 separation = Ankle(_segments[_rightShin].Body) - Ankle(_segments[_leftShin].Body);
            float span = Vector3.Dot(separation, _heading);
            _passing = Mathf.Abs(_along) >= .72f;
            _backStep = _passing && _along < 0f;
            _shuffle = Mathf.Abs(_along) < .72f && _motionSpeed > .12f;
            _bodySide = _heading * _across + _lateral * _along;
            if (_shuffle)
            {
                int outside = _across > 0f ? 1 : -1;
                float width = Vector3.Dot(separation, _bodySide);
                bool trailingUp = -outside * _footDifference > .045f;
                float closing = Vector3.Dot(_leftRate - _rightRate, _bodySide);
                // Allow a close in progress if there is space to put the foot
                // down. In double support prefer the outside foot until wide.
                bool close = width > .34f || (width > .24f && trailingUp && closing > .15f);
                int chosen = close ? -outside : outside;
                if (Mathf.Abs(_footDifference) < .065f && chosen != _leadLeg)
                {
                    _leadLeg = chosen;
                    _carry = false;
                }
            }
            if (_passing && Mathf.Abs(span) > .12f && _leadLeg * span > 0f)
            {
                float high = _leadLeg * _footDifference;
                Vector3 rate = _leadLeg < 0 ? _leftRate : _rightRate;
                bool lifting = _carry && rate.y > .18f && Vector3.Dot(rate, _heading) > .15f;
                // A heel already well ahead and coming down is the next
                // support. Avoid asking it for another small lift in place.
                bool landing = _backStep && Mathf.Abs(span) > .26f && high < .10f &&
                    (!lifting || Mathf.Abs(span) > .41f);
                if (landing || high < (_backStep && lifting ? .045f : .065f))
                {
                    _leadLeg = -_leadLeg;
                    _carry = false;
                }
            }
            _legHeight = Mathf.Clamp(_hipHeight - Math.Min(Ankle(_segments[_leftShin].Body).y,
                Ankle(_segments[_rightShin].Body).y), .60f, .98f);
            // Snapshot both controls once, so changing F12 can't switch legs mid-step.
            _strideTime = _configuredDuration;
            float cadence = 3.15f + .56f * _pace;
            if (_period > 0f && float.IsFinite(_period))
                cadence = Mathf.Clamp(_pace / _period, 2.8f, 5.4f);
            else if (_motionSpeed > 2.25f) cadence = Math.Max(4.65f, cadence);
            _initialSpan = span * _leadLeg;
            PlanRecovery(cadence);
            float stepSeconds = _naturalPeriod;
            _stepLength = Mathf.Clamp((1.02f + .10f * _reserve) * _pace * stepSeconds, .12f, .335f) *
                (1f - .28f * Mathf.Abs(_across) - .12f * Math.Max(0f, -_along));
            _stepPeriod = stepSeconds;
            _striding = true;
            if (_lastEffort) _limp = false;
            PlanStumble();
            if (Plugin.Diagnostics.Value)
                Plugin.Events.LogInfo($"Gait start: id={_seed}, stumbleSpeed={_pace:F2}, stumbleDuration={_configuredDuration:F2}, planned={_stepCount}, firstLeg={_leadLeg}, carry={_carry}, initialLead={_initialSpan:F3}, footDelta={_footDifference * _leadLeg:F3}, lastEffort={_lastEffort}, turnGoalDeg={_stumble.Goal * 57.29578f:F1}, buckleLeg={_stumble.Leg}, buckleStep={_stumble.Step+1}");
        }

        private void Step(float age, float dt, float strength)
        {
            if (!_striding) return;
            if (_pelvis != null) _distance = _pathBase + Vector3.Dot(_pelvis.worldCenterOfMass - _origin, _heading);
            if (age >= _strideTime || _rhythm.Settled || _pelvis == null || _pelvis.isKinematic ||
                BrokenChain() ||
                _hipHeight + (_supportFloor - _baseFloor) - _pelvis.worldCenterOfMass.y > .42f || _pelvis.linearVelocity.y < -3.2f ||
                (age > .36f && _distance < .025f && Vector3.Dot(_pelvis.linearVelocity, _heading) < .1f && !TurningOnFoot))
            {
                EndSteps(age, age >= _strideTime ? "time" : "collapse");
                return;
            }
            if (_strideIndex < 0 && !StartStride(0, 0f)) { EndSteps(age, "edge"); return; }
            _stepPhase = Mathf.Clamp(_liftStart + (age - _phaseStart) / _stepPeriod, 0f, 1f);
            var swing = _segments[_swingSide < 0 ? _leftShin : _rightShin].Body;
            var support = _segments[_swingSide < 0 ? _rightShin : _leftShin].Body;
            if (swing.isKinematic || !CheckFooting(support, dt)) { EndSteps(age, "lostFloor"); return; }
            _yieldReason = RecoveryLimit(dt);
            Vector3 foot = Ankle(swing);
            float advance = Vector3.Dot(foot - _swingFrom, _heading);
            float lead = Vector3.Dot(foot - Ankle(support), _heading);
            float path = Mathf.Clamp(advance / _footReach, 0f, 1f);
            float height = foot.y - (_swingFloor + path * (_landingY - _swingFloor));
            _clearance = Math.Max(_clearance, height);
            if (_supported && height > .08f &&
                Mathf.Abs(Ankle(support).y - _supportFloor - _soleHeight) < .045f)
                _singleSupport += dt;
            // A loaded heel can stick at toe-off. Keep flexing briefly rather
            // than running the swing clock while the foot is still planted.
            if (_yieldReason == null && _backStep && _strideIndex > 0 && _supported &&
                _clearance < .035f && _stepPhase >= .20f && _stepPhase < .45f && _unloadTime < .065f)
            {
                _unloadTime += dt;
                _phaseStart += dt;
                _stepPhase = .20f;
            }
            if (_yieldReason == null && BuckleStance(strength, age))
            {
                EndSteps(age, "buckle");
                return;
            }
            if (_yieldReason == null && LosingStep(advance, height))
            {
                _cutStep = true;
                EndSteps(age, "unfinished");
                WatchRaisedFoot(age, foot);
                return;
            }
            if (_stepPhase >= .87f)
            {
                bool floorFound = Surface(foot, out float floor, out _);
                float gapY = Mathf.Abs(foot.y - floor - _soleHeight);
                bool down = floorFound && gapY < ContactGap;
                float width = Vector3.Dot(foot - Ankle(support), _bodySide) * _swingSide;
                bool widthOK = WidthOK(width);
                bool setDown = _backStep && _strideIndex == 0 && _initialSpan > .24f &&
                    _carry && lead > .16f && _clearance >= .065f;
                bool planted = down && (setDown || (advance > .038f && (_shuffle ? widthOK : lead >= _leadTarget)));
                float lateBy = age - _phaseStart - (1f - _liftStart) * _stepPeriod;
                bool late = lateBy > .065f && (gapY < .055f || lateBy > .10f);
                if (planted || (late && (_yieldReason == null || (floorFound && gapY < .055f))))
                {
                    // A missed target can still bear weight. A foot in the air
                    // cannot. Keep the stance foot loaded until touchdown.
                    if (!floorFound || gapY >= .055f) { EndSteps(age, "obstacle"); return; }
                    string result = Placement(advance, lead, width);
                    RecordStep(result, foot, advance, lead, width, gapY);
                    if (advance > .038f) _plants++;
                    bool lifted = _clearance >= .065f && advance >= .10f;
                    if (_shuffle)
                    {
                        bool valid = lifted && widthOK;
                        if (valid && _lastSideLand)
                        {
                            if (_opening) _closeOpenPairs++;
                            else _sidePairs++;
                        }
                        if (valid) _sideSteps++;
                        _lastSideLand = valid;
                    }
                    else if (lifted && lead >= .09f)
                    {
                        _clearSteps++;
                        if (_lastClear == -_swingSide) _stepPairs++;
                        if (_strideIndex == 0) _firstClear = true;
                        if (_strideIndex == 1 && _firstClear) _firstPair = true;
                        _lastClear = _swingSide;
                    }
                    else _lastClear = 0;
                    if (_yieldReason != null) { EndSteps(age, "yield"); return; }
                    string release = FinishTransfer(age, lead, advance, lifted, setDown);
                    if (release != null) { EndSteps(age, release); return; }
                    _supportFloor = floor;
                    UnloadFoot();
                    if (!StartStride(_strideIndex + 1, age)) { EndSteps(age, "edge"); return; }
                    _transfers++;
                    _stepPhase = 0f;
                    advance = 0f;
                    lead = Vector3.Dot(_swingFrom - _stancePoint, _heading);
                    var previous = swing;
                    swing = support;
                    support = previous;
                    if (!CheckFooting(support, 0f) || !_supported) { EndSteps(age, "lostFloor"); return; }
                }
            }
            if (_yieldReason != null)
            {
                EndSteps(age, "yield");
                WatchRaisedFoot(age, foot);
                return;
            }
            TrailFoot();
            YieldHips(dt, strength);
            SteerStumble(age, dt, strength);
            Vector3 tangent = PivotVelocity();
            float strideRate = 1f / _stepPeriod;
            float pace = Math.Min(1.16f * _pace * _stepRate, _stepLength * strideRate) * (1f - .18f * Math.Max(0f, _pace - 1f));
            float stepDown = Mathf.Clamp((_supportFloor + _soleHeight - _landingY - .075f) * 10f, 0f, 1f);
            pace *= 1f - .15f * stepDown;
            pace *= 1f - .25f * Math.Max(0f, _grade) - .10f * Mathf.Abs(_crossSlope);
            if (_weakLeg == -_swingSide) pace *= .89f;
            float reach = Vector3.Dot(_pelvis.worldCenterOfMass - _stancePoint, _heading);
            // In a wide backward stance the pelvis starts behind the loaded
            // heel in travel space. Move over that heel before exchanging legs.
            if (_backStep && reach < -.05f && _supported)
                pace += Math.Min(.42f, (-.05f - reach) * 2.8f) * Math.Min(1f, _pace);
            if (_supported && _strideIndex > 0 && _backStep)
            {
                // Catch the new support point before driving past it.
                float transfer = Mathf.Clamp(1f - 2f * _stepPhase, 0f, 1f);
                pace += transfer * Mathf.Clamp(-2.2f * (reach + .07f), -.30f, .34f);
            }
            // Keep the current stride direction as the torso pitches. Avoid
            // braking a runner down to a walk, or towing a slow body forward.
            float coast = Math.Min(_motionSpeed, _shuffle ? 2.65f : 2.54f) *
                (1f - (_shuffle ? .36f : .22f) * Progress);
            // Preserve a little more travel while a planted foot can support
            // the next transfer. Never turn a stationary death into a step.
            if (_supported && !_shuffle)
                coast += Math.Min(.24f, coast * (_stepRate - 1f)) * _control;
            // Lateral travel is limited by the width of the open stance.
            // Let the inside foot unload before moving the pelvis past it.
            float carrySpeed = _shuffle ? Math.Min(.90f, .72f * coast) : .98f * coast;
            pace = Mathf.Clamp(pace, carrySpeed, coast + .18f);
            pace *= Mathf.Clamp((.46f - reach) * 5f, .15f, 1f);
            // The stance anchor, not a fixed world point, defines the arc.
            pace += Vector3.Dot(tangent, _heading) - .24f * _pivotLoad * pace;
            float response = TransferDrive(advance, lead) * (.22f + .78f * _control) * (1f - .8f * _buckle);
            float speed = Vector3.Dot(_pelvis.linearVelocity, _heading);
            float brakeRate = 5f + 15f * Mathf.Clamp((_motionSpeed - 1.65f) * .8f, 0f, 1f);
            if (_running) brakeRate += 9f * Mathf.Clamp(_motionSpeed - 2.45f, 0f, 1f);
            float drive = 10f * _pace;
            if (age > .12f && TravelSpeed() < .12f) drive = 0f;
            float dv = Mathf.Clamp(pace - speed, -brakeRate * dt, drive * dt) * Math.Min(1f, strength);
            // Catch a sideways stumble before the pelvis drags the planted leg.
            float curveSpeed = _arc * Math.Min(1f, pace) * 3f + Vector3.Dot(tangent, _lateral);
            float sideways = Mathf.Clamp(curveSpeed - .85f * _lateralError - Vector3.Dot(_pelvis.linearVelocity, _lateral), -9f * dt, 9f * dt);
            _pelvis.AddForce((_heading * dv + _lateral * (sideways * Math.Min(1f, strength))) * response, ForceMode.VelocityChange);
            // Only a loaded stance foot can support the trunk.
            float damping = Math.Min(1f, strength);
            float supportWeight = _supported ? damping * _control * (1f - _buckle) : 0f;
            BrakeDescent(_pelvis, supportWeight, dt, pace * _grade - .47f * stepDown);
            // Counter a sideways topple during the transfer and put a little
            // more weight over the supporting leg. Release on loss of balance.
            _hipBank.Axes(_pelvis, out _, out Vector3 axis, out _);
            float sideTilt = Vector3.Dot(axis, _lateral);
            float shift = -.09f * _crossSlope - .22f * _lateralError - .045f * _swingSide * _along * (4f * _stepPhase * (1f - _stepPhase));
            float rollRate = Vector3.Dot(_pelvis.angularVelocity, _heading);
            float correction = Mathf.Clamp((sideTilt - shift) * 7f - rollRate, -48f * dt, 48f * dt);
            _pelvis.AddTorque(_heading * (correction * supportWeight * .48f), ForceMode.VelocityChange);
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                if (link.Part != Region.Spine || link.Detached || link.Body.isKinematic) continue;
                BrakeDescent(link.Body, supportWeight, dt, pace * _grade - .47f * stepDown);
                Vector3 velocity = link.Body.linearVelocity;
                if (_pivot > 0f && _turnStarted && _supported)
                {
                    // Translation control must not cancel the chest's tangential
                    // motion around the planted leg during an active turn.
                    float rate = Mathf.Clamp(_pelvis.angularVelocity.y, -5f, 5f);
                    Vector3 orbit = Vector3.Cross(Vector3.up, link.Body.worldCenterOfMass - _pelvis.worldCenterOfMass);
                    velocity -= orbit * (rate * .72f * _pivot);
                }
                float trunkDrive = Mathf.Clamp(pace * 1.08f - Vector3.Dot(velocity, _heading), -.8f * brakeRate * dt, drive * dt);
                float across = Mathf.Clamp(curveSpeed - Vector3.Dot(velocity, _lateral), -8f * dt, 8f * dt);
                link.Body.AddForce((_heading * trunkDrive + _lateral * across) * (damping * response), ForceMode.VelocityChange);
            }
            if (_running && _along > .72f) PitchOverStance(damping, dt);
            GuideFoot(support, false, strideRate, damping * (1f - _buckle), dt);
            GuideFoot(swing, true, strideRate, damping * (.83f + .17f * _control), dt);
        }

        // The chest moves past the hips before the feet give up. A horizontal
        // force couple changes pitch without adding linear momentum or lift.
        private void PitchOverStance(float weight, float dt)
        {
            if (!_supported || _torso.isKinematic) return;
            Vector3 pitchDirection = _forwardFall ? _facingAtHit : _heading;
            Vector3 axis = _torso.worldCenterOfMass - _pelvis.worldCenterOfMass;
            float along = Vector3.Dot(axis, pitchDirection);
            float rate = Vector3.Dot(_torso.linearVelocity - _pelvis.linearVelocity, pitchDirection);
            float lean = Mathf.Clamp((Progress - .08f) * 1.55f, 0f, 1f);
            float goal = axis.magnitude * lean * (.28f + .20f * _yield + .12f * Math.Max(0f, _along));
            float accel = Mathf.Clamp((goal - along) * 75f - rate * 6f, 0f, 8f);
            float reduced = _torso.mass * _pelvis.mass / (_torso.mass + _pelvis.mass);
            Vector3 impulse = pitchDirection * (reduced * weight * accel * Math.Min(dt, .022f));
            _torso.AddForce(impulse, ForceMode.Impulse);
            _pelvis.AddForce(-impulse, ForceMode.Impulse);
        }

        private bool StartStride(int index, float age)
        {
            _strideIndex = index;
            _swingStart = age;
            _singleSupport = 0f;
            _phaseStart = age;
            _unloadTime = 0f;
            _swingSide = (index & 1) == 0 ? _leadLeg : -_leadLeg;
            _ikValid = false;
            _swingFrom = Ankle(_segments[_swingSide < 0 ? _leftShin : _rightShin].Body);
            _stancePoint = Ankle(_segments[_swingSide < 0 ? _rightShin : _leftShin].Body);
            _buckle = 0f;
            PreparePivot(index, age);
            CurveStride(index);
            // Estimate the trunk's projected load relative to the supporting
            // ankle, then aim the other ankle beyond it, within leg reach.
            Vector3 center = _pelvis.worldCenterOfMass * .62f + _torso.worldCenterOfMass * .38f;
            Vector3 drift = _pelvis.linearVelocity * .62f + _torso.linearVelocity * .38f;
            float offset = Vector3.Dot(center - _stancePoint, _heading);
            float speed = Vector3.Dot(drift, _heading);
            float urgency = Mathf.Clamp(offset + .14f * speed - .12f * _grade, -.15f, .36f);
            _stepPeriod = _naturalPeriod * Mathf.Clamp(1.05f - .26f * urgency - .06f * _imbalance - (_weakLeg == -_swingSide ? .08f : 0f), .85f, 1.1f);
            // A running heel still needs time to cross the stance ankle.
            // Accelerate the exchange as the shoulders pitch past the hips.
            if (_running && !_backStep)
                _stepPeriod = Math.Max(_stepPeriod, .213f - .009f * index);
            float catchStep = Mathf.Clamp(.86f * _stepLength + .36f * urgency, .12f, .355f);
            float width = .20f * _swingSide * _across;
            float span = Vector3.Dot(_stancePoint - _swingFrom, _heading);
            _wideStep = span > .36f;
            _swingFloor = Surface(_swingFrom, out float ground, out _) ?
                ground + _soleHeight : _supportFloor + _soleHeight;
            _reachAcross = 0f;
            if (_passing)
                catchStep = Math.Max(.20f, catchStep + .04f * Math.Max(0f, -_along));
            _footReach = Mathf.Clamp(span + catchStep + width, .09f, .66f);
            if (_shuffle)
            {
                _opening = _swingSide * _across > 0f;
                // Close promptly so the pelvis does not drag the trailing shoe.
                if (!_opening) _stepPeriod = Mathf.Clamp(_stepPeriod, .19f, index > 0 ? .218f : .235f);
                else if (index > 0) _stepPeriod = Math.Min(_stepPeriod, .245f);
                _widthAtLift = Vector3.Dot(_swingFrom - _stancePoint, _bodySide) * _swingSide;
                // Pick a width in character space, then project the displacement
                // onto both travel axes. A diagonal step also moves fore/aft.
                float desired = _opening ? Mathf.Clamp(.235f + _stepLength, .36f, .49f) : .17f;
                float outward = (desired - _widthAtLift) * _swingSide;
                float fore = Mathf.Clamp(_stepLength * 1.4f * _along, -.22f, .22f);
                _footReach = Mathf.Clamp(outward * _across + fore * _along, .06f, .46f);
                _reachAcross = Mathf.Clamp(outward * _along - fore * _across, -.18f, .18f);
            }
            else if (_backStep)
            {
                // Keep the landing reachable from the projected pelvis. This
                // avoids leaving the second leg locked behind an overlong step.
                if (index > 0 && !_automatic)
                    _stepPeriod = Math.Min(_stepPeriod, Mathf.Clamp(.30f - .04f * speed, .225f, .29f));
                float predicted = Vector3.Dot(_pelvis.worldCenterOfMass - _stancePoint, _heading)
                    + _stepPeriod * Mathf.Clamp(.6f * speed + .4f * _pace, .55f, 1.30f);
                float goal = Mathf.Clamp(catchStep + width, .17f, Mathf.Clamp(predicted + .15f, .18f, .33f));
                // The old fixed reach could leave the trailing ankle level
                // with a very wide leading heel. Allow time to pass that heel,
                // bounded by the projected hip and attainable ankle speed.
                if (span > .43f)
                {
                    _stepPeriod = Math.Max(_stepPeriod, Math.Min(.33f, (span + .14f) / 2.75f));
                    goal = Math.Min(goal, Mathf.Clamp(predicted + .17f, .12f, .24f));
                }
                _footReach = Mathf.Clamp(span + goal, .13f, span > .43f ? .84f : .68f);
            }
            else if (_motionSpeed > 1.65f)
            {
                // Reach in front of the projected load before the old foot
                // runs out of clearance. Avoid a full stride on the spot.
                float lead = Mathf.Clamp(offset + .18f * speed + .075f, .25f, .47f);
                _footReach = Mathf.Clamp(span + lead, .15f, .78f);
            }
            // Shorten the swing after planning its reach. A wide stance needs
            // more time to cross. Keep at least the original contact checks.
            if (_stepRate > 1f)
            {
                float rate = _wideStep || _shuffle ? 1f + .5f * (_stepRate - 1f) : _stepRate;
                float floorPeriod = Math.Max(.15f, 8f * Time.fixedDeltaTime);
                _stepPeriod = Math.Min(_stepPeriod, Math.Max(floorPeriod, _stepPeriod / rate));
            }
            _liftStart = 0f;
            if (index == 0 && _carry)
            {
                var rate = _swingSide < 0 ? _leftRate : _rightRate;
                float high = Mathf.Clamp(_footDifference * _swingSide * 5f, 0f, 1f);
                _liftStart = Mathf.Clamp(high * .42f + (rate.y < -.2f ? .22f : 0f), 0f, .58f);
                if (_passing)
                {
                    // A raised but trailing foot still needs the full distance.
                    _liftStart = Math.Min(_liftStart, Mathf.Clamp(.52f - .78f * span, 0f, .52f));
                    if (_backStep && span < -.24f && high > .3f)
                    {
                        // This ankle is already beyond the hip. Bring it down
                        // instead of kicking it farther back before the exchange.
                        _liftStart = Math.Max(_liftStart, rate.y < 0f ? .65f : .54f);
                        _footReach = .06f;
                    }
                }
                else if (_shuffle)
                {
                    _liftStart = Math.Min(.32f, _liftStart);
                    // In a narrow stance, finish an inherited close promptly.
                    // Leave room for the outside leg instead of lifting twice.
                    if (!_opening && _widthAtLift < .24f && high > .30f)
                        _liftStart = Math.Max(_liftStart, .46f);
                }
                else _footReach *= 1f - .60f * _liftStart;
            }
            if (_arc != 0f)
            {
                // Bias the next landing into the bend. Shorten the inside
                // step, keeping the inherited heel and the existing reach cap.
                float inner = _swingSide * _along * _arc;
                if (!_shuffle && inner > 0f)
                    _footReach *= 1f - (1.65f + .70f * _pivot) * inner;
                float offsetAcross = _reachAcross + _arc;
                if (!_shuffle && Mathf.Abs(_along) > .70f)
                {
                    // Constrain the curved destination in body space before
                    // testing the floor. Keep the swing clear of the pivot.
                    float baseWidth = _swingSide * Vector3.Dot(
                        _swingFrom + _heading * _footReach - _stancePoint, _bodySide);
                    float w = baseWidth + offsetAcross * _along * _swingSide;
                    offsetAcross += (Mathf.Clamp(w, .10f, .40f) - w) / (_along * _swingSide);
                }
                _reachAcross = Mathf.Clamp(offsetAcross, -.18f, .18f);
            }
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (Surface(_swingFrom + _heading * _footReach + _lateral * _reachAcross, out float landing, out _) &&
                    Mathf.Abs(landing - _supportFloor) < .315f)
                {
                    _landingY = landing + _soleHeight;
                    _clearance = 0f;
                    _leadTarget = _passing ? Math.Min(.115f, _footReach - span - .035f) : -1f;
                    return true;
                }
                _footReach *= .62f;
                _reachAcross *= .62f;
            }
            return false;
        }

        private void GuideFoot(Rigidbody shin, bool moving, float rate, float weight, float dt)
        {
            if (shin.isKinematic) return;
            Vector3 foot = Ankle(shin);
            Vector3 velocity = shin.linearVelocity + Vector3.Cross(shin.angularVelocity, foot - shin.worldCenterOfMass);
            float along = Vector3.Dot(_stancePoint - foot, _heading);
            float targetSpeed = Mathf.Clamp(18f * along, -.5f, .5f);
            float vertical = 0f;
            float crossSpeed = 0f;
            if (moving)
            {
                float t = _stepPhase;
                float rise = (_running && !_backStep ? .208f : .185f) + .008f * _pace + .20f * Math.Max(0f, _landingY - _stancePoint.y);
                bool openingAfterClose = _shuffle && _opening && _strideIndex > 0;
                bool closingAfterOpen = _shuffle && !_opening && _strideIndex > 0;
                if (openingAfterClose) rise += .018f;
                if (closingAfterOpen) rise += .024f;
                if (t < .42f)
                {
                    // With a nearly straight leg, upward foot force just loads
                    // the hip. Flex the knee in the anatomical forward direction
                    // and apply the opposite impulse at the heel.
                    Vector3 facing = KneeForward;
                    float bent = Vector3.Dot(shin.position - foot, facing);
                    float load = Mathf.Clamp((.145f - bent) * 9f, 0f, 1f);
                    float pulse = load * Mathf.Clamp((.42f - t) * 5f, 0f, 1f);
                    Vector3 knee = facing * (pulse * (_backStep ? 65f : openingAfterClose ? 33f : closingAfterOpen ? 31f : _shuffle ? 18f : 30f) *
                        shin.mass * weight * Math.Min(dt, .022f));
                    shin.AddForceAtPosition(knee, shin.position, ForceMode.Impulse);
                    shin.AddForceAtPosition(-knee, foot, ForceMode.Impulse);
                }
                if (_supported && _strideIndex > 0 && t < .4f && _backStep)
                {
                    // Lift the newly unloaded thigh as well as the ankle. A
                    // force at the heel alone can push a straight leg into the hip.
                    Rigidbody thigh = _segments[_segments[_swingSide < 0 ? _leftShin : _rightShin].Upstream].Body;
                    float need = Mathf.Clamp((.11f - _clearance) * 10f, 0f, 1f);
                    Vector3 forward = KneeForward;
                    float assist = _unloadTime > 0f ? 38f : 0f;
                    Vector3 lift = (Vector3.up * 12f + forward * assist) *
                        (need * (1f - 2.5f * t) * thigh.mass * weight * Math.Min(dt, .022f));
                    thigh.AddForceAtPosition(lift, shin.position, ForceMode.Impulse);
                    _pelvis.AddForce(-lift, ForceMode.Impulse);
                }
                float length = _footReach;
                float u = (t - _liftStart) / (1f - _liftStart);
                float moveTime = _shuffle ? .82f : (_wideStep || _backStep ? .80f : .76f);
                SwingProfile(ref rise, ref length, ref moveTime);
                float phase = Mathf.Clamp(u / moveTime, 0f, 1f);
                float progress = phase * phase * (3f - 2f * phase);
                float remaining = Vector3.Dot(_swingFrom - foot, _heading) + length * progress;
                float swingRate = 6f * phase * (1f - phase) * rate / (moveTime * (1f - _liftStart));
                float speedLimit = (_running && !_backStep ? 5.45f : 4.8f) * _stepRate;
                targetSpeed = Mathf.Clamp(length * swingRate + (_passing ? 23f : 15f) * remaining, -.35f, speedLimit);
                if (_backStep && t > .45f)
                {
                    float behind = Vector3.Dot(foot - _pelvis.worldCenterOfMass, _heading);
                    float hipSpeed = Vector3.Dot(_pelvis.linearVelocity, _heading);
                    targetSpeed = Math.Min(targetSpeed, Math.Max(-.4f, hipSpeed + 18f * (.22f - behind)));
                }
                if (_shuffle || _arc != 0f)
                {
                    crossSpeed = _reachAcross * swingRate + 18f *
                        (Vector3.Dot(_swingFrom - foot, _lateral) + _reachAcross * progress);
                }
                float floor = _swingFloor + (_landingY - _swingFloor) * progress;
                floor -= Mathf.Clamp(_legHeight - .15f - (_pelvis.worldCenterOfMass.y - floor), 0f, .025f);
                // Finish the horizontal transfer before loading the heel. Give
                // the foot time to descend while the other foot still grips.
                float liftPhase = Math.Min(1f, t * 1.09f);
                float height = floor + rise * 4f * liftPhase * (1f - liftPhase);
                float slopeRate = Mathf.Clamp((_landingY - _soleHeight - _supportFloor) * 6f * u * (1f-u) * rate, -1.35f, 1.1f);
                float vy = (liftPhase < 1f ? rise * (4f - 8f * liftPhase) * rate : 0f) + 18f * (height - foot.y) + slopeRate;
                if (t > .70f)
                    vy -= Mathf.Clamp((t - .70f) * 6f, 0f, 1f) *
                        Mathf.Clamp((foot.y - _landingY) * 12f + .38f, 0f, 1.2f);
                Vector3 target = _swingFrom + _heading * (length * progress) + _lateral *
                    (_shuffle || _arc != 0f ? _reachAcross * progress : Mathf.Clamp(Vector3.Dot(_pelvis.worldCenterOfMass - _swingFrom, _lateral) + .11f * _swingSide * _along, -.13f, .13f));
                target += Vector3.up * (height - target.y);
                GuideKnee(shin, target, weight * _control, dt);
                if (_carry && _strideIndex == 0 && !(_backStep && _initialSpan > .24f))
                {
                    Vector3 initial = _recentVelocity + (_swingSide < 0 ? _leftRate : _rightRate);
                    float blend = .72f * Mathf.Clamp(1f - (t - _liftStart) * _stepPeriod * 9f, 0f, 1f);
                    vy += (Mathf.Clamp(initial.y, -1.6f, 2.6f) - vy) * blend;
                    targetSpeed += (Mathf.Clamp(Vector3.Dot(initial, _heading), 0f, 4f) - targetSpeed) * blend;
                }
                vertical = Mathf.Clamp(39f * (vy - velocity.y), -65f * _stepRate, (103f + 16f * Mathf.Abs(_across)) * _stepRate);
            }
            else
            {
                // Ease a high foot down onto the support plane. No pins or
                // position writes, so collisions can still break the step.
                float high = foot.y - Math.Min(_stancePoint.y, _pelvis.worldCenterOfMass.y - _legHeight + .04f);
                vertical = Mathf.Clamp(-34f * velocity.y - 300f * Math.Max(0f, high), -50f, 0f);
            }
            float gain = moving && _shuffle && !_opening ? 36f : 47f;
            float response = moving ? _stepRate : 1f;
            float accel = Mathf.Clamp(gain * (targetSpeed - Vector3.Dot(velocity, _heading)), -76f * response, 86f * response);
            float sideError = moving ? Vector3.Dot(_pelvis.worldCenterOfMass - foot, _lateral) + .28f * _lateralError + .11f * _swingSide * _along :
                Vector3.Dot(_stancePoint - foot, _lateral);
            float sweepLimit = moving && _supported && _arc != 0f ? 1.2f + .40f * _pivot : 1.2f;
            float across = Mathf.Clamp(30f * (Mathf.Clamp(moving && (_shuffle || _arc != 0f) ? crossSpeed : 12f * sideError, -sweepLimit, sweepLimit) -
                Vector3.Dot(velocity, _lateral)), -36f, 36f);
            if (moving && (_shuffle || _backStep || _arc != 0f))
            {
                float width = Vector3.Dot(foot - _stancePoint, _bodySide) * _swingSide;
                float closing = -Vector3.Dot(velocity, _bodySide) * _swingSide;
                float separate = _shuffle ? Mathf.Clamp((.165f - width + .055f * closing) * 600f, 0f, 45f) :
                    Mathf.Clamp(((_backStep ? .18f : .085f) - width + .07f * closing) * 700f, 0f, 54f);
                accel += separate * _across * _swingSide;
                across += separate * _along * _swingSide;
            }
            if (!moving)
            {
                // Finite friction, no locks. Retain the ability to slide down a slope.
                float load = _supported ? .10f : .45f;
                accel *= load;
                across *= load;
            }
            float scale = shin.mass * Math.Min(dt, .022f) * weight;
            shin.AddForceAtPosition((_heading * accel + _lateral * across + Vector3.up * vertical) * scale, foot, ForceMode.Impulse);
            if (vertical > 0f) _pelvis.AddForce(Vector3.up * (-vertical * scale), ForceMode.Impulse);
        }

        private void BrakeDescent(Rigidbody body, float damping, float dt, float climb)
        {
            if (body.isKinematic) return;
            // Offset the next gravity tick while a foot bears weight. Never
            // pull a sunken pelvis back up to its starting height.
            float load = body.linearVelocity.y < -.04f ? Math.Min(.155f, 8.5f * dt) * (1f - .4f * Progress) : 0f;
            float brake = Mathf.Clamp(Mathf.Clamp(climb, -.64f, .52f) - body.linearVelocity.y - .04f + load, 0f, 26f * dt) * damping;
            if (brake > 0f) body.AddForce(Vector3.up * brake, ForceMode.VelocityChange);
        }

        private Pose StepPose(Region part, int side, float age, Pose pose)
        {
            float t = age / _strideTime;
            float blend = Mathf.Clamp((1f - t) * 10f, 0f, 1f);
            float bend;
            if (part == Region.Spine) bend = .27f + .12f * _imbalance + .10f * _grade + .19f * Math.Max(0f, _along) + .08f * t - .22f * Math.Max(0f, -_along);
            else
            {
                float u = _stepPhase;
                float arc = 4f * u * (1f - u);
                bool swing = side == _swingSide;
                float stride = _stepLength * 1.28f * _along;
                if (_shuffle)
                {
                    float fold = Math.Max(0f, 4f * u * (1f - 1.16f * u));
                    if (part == Region.Hip)
                        bend = swing ? .13f + .54f * fold + stride * (2f * u - 1f) : .11f;
                    else
                        bend = swing ? .19f + 1.18f * fold : .18f;
                }
                else if (swing && _along < -.72f)
                {
                    // Backstep: draw the heel under the thigh first, then extend
                    // the hip behind the pelvis. The knee always flexes forward.
                    float pull = Mathf.Clamp((u - .12f) * 1.48f, 0f, 1f);
                    float fold = Math.Max(0f, 4f * u * (1f - 1.21f * u));
                    bend = part == Region.Hip ? .12f + stride * (2f * pull - 1f) + .40f * fold :
                        .17f + 1.50f * fold;
                }
                else if (part == Region.Hip)
                    bend = swing ? .10f + stride * (2f * u - 1f) + .66f * arc : .10f + stride * (1f - 2f * u);
                else
                    bend = swing ? .16f + 1.21f * arc * (1.3f - .75f * u) : .16f;
            }
            if (_ikValid && side == _swingSide && (part == Region.Hip || part == Region.Knee))
            {
                float target = part == Region.Knee ? _ikKnee : _ikHip;
                bend += (target - bend) * (_backStep ? .48f : _shuffle ? .18f : .38f);
            }
            if (side == _weakLeg && _weakLeg != 0 && part == Region.Knee) bend += .18f;
            return new Pose(pose.Bend + (bend - pose.Bend) * blend,
                pose.Turn * (part == Region.Spine ? 1f : 1f - blend), pose.Lean * (part == Region.Spine ? 1f : 1f - blend) +
                (part == Region.Hip ? _across * (side == _swingSide ? 1f : -1f) * (.44f * _stepPhase - .12f) * blend : 0f));
        }

        private void Tip(float age, float dt, float strength)
        {
            age -= _strideTime;
            if (!_forwardFall && !_striding) return;
            if ((_forwardFall && !_striding) || _limp || !_directed || _collapseDone || _rhythm.Settled || age > .78f ||
                _segments[_chestIndex].Detached || _torso.isKinematic || _pelvis == null) return;
            _chestBank.Axes(_torso, out Vector3 right, out Vector3 up, out Vector3 front);
            Vector3 pitchDirection = _forwardFall ? _facingAtHit : _heading;
            Vector3 pitchAxis = _forwardFall ? _fallAxis : _lateral;
            float tilt = Vector3.Dot(up, pitchDirection);
            if (up.y < .30f || tilt > .93f) { _collapseDone = true; return; }
            float gain = Math.Min(1f, strength) * Mathf.Clamp((.78f - age) * 4f, 0f, 1f)
                * Mathf.Clamp((.93f - tilt) * 2.6f, 0f, 1f);
            float pitch = Vector3.Dot(_torso.angularVelocity, pitchAxis);
            float lean = .20f + .19f * Math.Max(0f, _along);
            // Brake an early pitch until the trailing leg can leave the floor.
            if (_striding) lean += .17f * Mathf.Clamp((Progress - .46f) * 2f, 0f, 1f);
            float desired = _striding ? Mathf.Clamp((lean - tilt) * 6f, -.8f, 2.45f) :
                Mathf.Clamp(1.6f + .86f * _motionSpeed - 3f * Math.Min(0f, tilt), 1.6f, 4.2f);
            if (!_striding) desired *= _tempo;
            float dv = Mathf.Clamp(desired - pitch, _striding ? -32f * dt : 0f, 85f * dt) * gain;
            _torso.AddTorque(pitchAxis * dv, ForceMode.VelocityChange);
            if (_striding) return;
            if (!_pelvis.isKinematic)
            {
                float rate = Vector3.Dot(_pelvis.angularVelocity, pitchAxis);
                _pelvis.AddTorque(pitchAxis * (gain * Mathf.Clamp(.95f - rate, 0f, 45f * dt)), ForceMode.VelocityChange);
            }
        }

        private bool Reaches(int side, float age) => (_hands == 2 || _hands == side) &&
            age < _reachEnd && _anchor != null && (_anchorIndex < 0 || !_segments[_anchorIndex].Detached);

        private ArmStyle Arm(int side) => side < 0 ? _leftArm : _rightArm;

        private void Hands(float age, float dt, float strength)
        {
            if (_chestIndex < 0 || _torso == null || _segments[_chestIndex].Detached || _torso.isKinematic) return;
            Vector3 center = _torso.worldCenterOfMass;
            _chestBank.Axes(_torso, out Vector3 right, out Vector3 up, out Vector3 front);
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                if (link.Part != Region.Elbow || link.Detached || link.Body.isKinematic) continue;
                int side = link.Side;
                Rigidbody arm = link.Body;
                bool reach = Reaches(side, age);
                Vector3 goal;
                float weight;
                Vector3 lever = Vector3.zero;
                if (!reach && _flinch > 0f)
                {
                    bool near = side == HeadSide;
                    goal = center + right * (side * (near ? .25f : .52f)) +
                        front * (near ? .13f : .29f) - up * (near ? .22f : .05f);
                    weight = .87f * _flinch;
                }
                else if (!reach && (_tuck > .12f || (_striding && _imbalance > .25f)))
                {
                    bool protect = side == _hurtArm;
                    float spread = protect ? .16f : _striding ? .46f : .28f;
                    goal = center + right * (side * spread) + front * (protect ? .12f : .27f)
                        - up * (protect ? .13f : .07f);
                    weight = Mathf.Clamp(.22f + .54f * _tuck + .25f * _imbalance, 0f, .88f);
                }
                else if (reach)
                {
                    Vector3 wound = _anchor.worldCenterOfMass + _anchor.rotation * _localHit;
                    Vector3 wrist = (arm.worldCenterOfMass - arm.position) * .78f;
                    if (wrist.sqrMagnitude > .0256f) wrist = wrist.normalized * .16f;
                    lever = wrist * .45f;
                    goal = wound - wrist + front * .055f + right * (side * .035f);
                    weight = Mathf.Clamp((age * _tempo - .07f) * 5f, 0f, 1f) *
                             Mathf.Clamp((_reachEnd - age) * _tempo * 2.2f, 0f, 1f);
                }
                else
                {
                    float lift = _rhythm.HandReach;
                    switch (Arm(side))
                    {
                        case ArmStyle.Out:
                            goal = center + right * (side * .52f) - up * .18f + front * .07f;
                            break;
                        case ArmStyle.Low:
                            goal = center + right * (side * .21f) - up * .36f + front * .13f;
                            break;
                        case ArmStyle.Brace:
                            goal = center + right * (side * .34f) - up * .12f + front * .32f;
                            break;
                        case ArmStyle.Reach:
                            goal = center + right * (side * .38f) + up * (.25f * lift - .13f) +
                                front * (.14f + .29f * lift);
                            break;
                        default: continue;
                    }
                    weight = .62f * _rhythm.Effort;
                }
                if (_bullet && !_rhythm.Settled)
                {
                    if (_limp) continue;
                    if (!reach && _flinch <= 0f) weight *= side == _softSide ? .22f + .5f * _reserve : .70f + .30f * _reserve;
                }
                if (weight <= .001f) continue;
                Vector3 error = goal - arm.worldCenterOfMass;
                Vector3 speed = arm.linearVelocity - _torso.linearVelocity;
                if ((_striding && _turnStarted && _supported) || _carryTurn > 0f)
                {
                    // Follow a turning target instead of braking the arm's orbit.
                    float yaw = Mathf.Clamp(_torso.angularVelocity.y, -6f, 6f);
                    speed -= Vector3.Cross(Vector3.up * yaw, arm.worldCenterOfMass - center);
                }
                if (reach) speed += Vector3.Cross(arm.angularVelocity, lever);
                // Increase the target speed while retaining the arm force cap.
                Vector3 accel = error * ((reach ? 345f : 118f) * _tempo) - speed * (reach ? 26f : 18f);
                float cap = reach ? 94f : 43f;
                if (accel.sqrMagnitude > cap * cap) accel = accel.normalized * cap;
                float armDrive = Math.Min(strength, 1f) + .21f * Math.Max(0f, strength - 1f);
                if (!reach) armDrive *= 1f + _rhythm.Ground * (.25f * (strength - 2f));
                Vector3 push = accel * (arm.mass * Math.Min(.03f, dt) * weight * armDrive);
                if (reach) arm.AddForceAtPosition(push, arm.worldCenterOfMass + lever, ForceMode.Impulse);
                else arm.AddForce(push, ForceMode.Impulse);
                _torso.AddForce(-push, ForceMode.Impulse);
            }
        }
    }
}
