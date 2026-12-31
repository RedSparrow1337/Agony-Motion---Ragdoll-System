// Agony Motion 2.0.0 for SPT 5.0. Modified for Unity 6 and IL2CPP. See NOTICE.
using System;
using UnityEngine;

namespace AgonyMotion
{
    internal sealed partial class Motion
    {
        private struct MassRecord
        {
            internal Rigidbody Body;
            internal float Original, Applied;
        }
        private MassRecord[] _masses;
        private bool _ikValid;
        private float _ikKnee, _ikHip;
        private int _ikTicks, _recorded = -1;

        private Vector3 _chestAtHit, _fallAxis;
        private bool _forwardFall;
        private Vector3 _facingAtHit;
        private float _forwardSetting;
        private float _appliedImpulse;

        // Only rotate a collapsing trunk. Never create travel or start a step.
        private void FoldForward(float dt, float weight)
        {
            Vector3 axis = _torso.worldCenterOfMass - _pelvis.worldCenterOfMass;
            Vector3 tangent = Vector3.Cross(_fallAxis, axis);
            float span = tangent.magnitude;
            if (span < .15f) return;
            tangent = tangent * (1f / span);
            // Slow the rotation as the chest approaches horizontal. With a
            // slow descent a single strong pitch can otherwise overshoot.
            float tilt = Vector3.Dot(axis, _facingAtHit) / span;
            float target = Mathf.Clamp((axis.y / span - .18f) * 7f, -2f, 4.7f);
            if (tilt < 0f) target = 4.7f;
            if (target > 0f) target *= _tempo;
            float relative = Vector3.Dot(_torso.linearVelocity - _pelvis.linearVelocity, tangent);
            float inertia = 1f / (1f / _torso.mass + 1f / _pelvis.mass);
            Vector3 impulse = tangent * (weight * inertia * Mathf.Clamp(target * span - relative, -40f * dt, 72f * dt));
            _torso.AddForce(impulse, ForceMode.Impulse);
            _pelvis.AddForce(-impulse, ForceMode.Impulse);
            _chestBank.Axes(_torso, out _, out _, out Vector3 front);
            Vector3 alignment = Vector3.Cross(front, -Vector3.up);
            Vector3 delta = alignment * (5f * _tempo) - _torso.angularVelocity;
            delta = Vector3.ProjectOnPlane(delta, front);
            // During the handoff the yaw controller owns world-up rotation.
            // Pitch and roll still align the chest with the floor.
            delta.y *= 1f - _carryTurn;
            float limit = 148f * dt;
            if (delta.sqrMagnitude > limit*limit) delta = delta.normalized * limit;
            _torso.AddTorque(delta * weight, ForceMode.VelocityChange);
            float pelvisRate = Vector3.Dot(_pelvis.angularVelocity, _fallAxis);
            _pelvis.AddTorque(_fallAxis * (Mathf.Clamp(target - pelvisRate, -48f * dt, 108f * dt) * weight),
                ForceMode.VelocityChange);
        }

        private void CenterDrop(float age, float dt, float strength)
        {
            if (_striding || (!_forwardFall && (_limp || _directed)) || !_canFall || _rhythm.Settled ||
                _pelvis == null || _torso == null || _torso.isKinematic || _segments[_chestIndex].Detached) return;
            // Count from actual release, including a late third or fourth step.
            age = Math.Max(0f, age - _strideTime);
            float window = _forwardFall ? 1.48f : .70f;
            if (age > window || (!_forwardFall && age < .07f)) return;
            // Dissipate sway during knee collapse only when the floor is
            // close. The optional forward bias acts only during this phase.
            if (_pelvis.isKinematic) return;
            Vector3 center = _pelvis.worldCenterOfMass;
            if (!Surface(center - Vector3.up * Math.Max(.1f,.78f - (_hipHeight - center.y)),
                out float floor, out _) || center.y - floor > 1.07f) return;
            float weight = Mathf.Clamp((window-age)*6f,0f,1f) * Math.Min(1f, strength);
            if (_forwardFall)
            {
                if (!_directed) AbsorbSway(_pelvis, dt, .20f * weight);
                float blend = 1f - .36f * _carryTurn - .22f * _flinch;
                FoldForward(dt, weight * blend * (.82f + .28f * _yield));
                return;
            }
            weight *= .35f + .4f * _reserve;
            AbsorbSway(_torso, dt, weight);
            AbsorbSway(_pelvis, dt, .65f * weight);
            // Resist rotation away from the original support area, whichever
            // side the trunk starts to drift towards. Do not straighten a
            // bot who was already down.
            Vector3 stand = _torso.worldCenterOfMass - center;
            if (stand.y < .16f || center.y - floor < .11f) return;
            Vector3 drift = _chestAtHit - _torso.worldCenterOfMass;
            Vector3 correction = Vector3.Cross(Vector3.up, drift) * 32f;
            Vector3 rate = Vector3.ProjectOnPlane(_pelvis.angularVelocity, Vector3.up);
            Vector3 moment = correction - rate;
            float maximum = 65f * dt;
            if (moment.sqrMagnitude > maximum*maximum) moment = moment.normalized * maximum;
            _pelvis.AddTorque(moment * weight, ForceMode.VelocityChange);
        }

        private static void AbsorbSway(Rigidbody body, float dt, float weight)
        {
            Vector3 sway = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            Vector3 brake = -sway * Math.Min(1f, 27f * dt);
            float cap = 24f * dt;
            if (brake.sqrMagnitude > cap*cap) brake = brake.normalized * cap;
            body.AddForce(brake * weight, ForceMode.VelocityChange);
        }

        // Change only a complete dynamic skeleton, once, before the queued hit.
        // Retain the ratios inside each group and the sum of all body masses.
        private void LoadTrunk()
        {
            if (_pelvis.isKinematic || _length < 7 || _masses != null) return;
            float trunk = _pelvis.mass, other = 0f;
            int knees = 0;
            for (int i = 0; i < _length; i++)
            {
                ref Segment s = ref _segments[i];
                if (s.Body == null || s.Body.isKinematic || s.Connection == null ||
                    s.Connection.connectedBody != s.Parent || s.Detached) return;
                for (int j = 0; j < i; j++) if (_segments[j].Body == s.Body) return;
                if (s.Part == Region.Knee) knees++;
                if (s.Part == Region.Spine) trunk += s.Body.mass;
                else other += s.Body.mass;
            }
            if (knees != 2 || !(trunk > 0f && other > 0f)) return;
            float total = trunk + other;
            _masses = new MassRecord[_length + 1];
            for (int i = -1; i < _length; i++)
            {
                Rigidbody rb = i < 0 ? _pelvis : _segments[i].Body;
                bool core = i < 0 || _segments[i].Part == Region.Spine;
                float mass = rb.mass * (core ? .55f * total / trunk : .45f * total / other);
                _masses[i+1] = new MassRecord { Body=rb, Original=rb.mass, Applied=mass };
                rb.mass = mass;
            }
            for (int i = 0; i < _length; i++) _segments[i].RefreshInertia();
        }

        private void RestoreMass()
        {
            if (_masses == null) return;
            foreach (var m in _masses)
            {
                if (m.Body != null && Mathf.Abs(m.Body.mass - m.Applied) < .0001f)
                    m.Body.mass = m.Original;
            }
            _masses = null;
            for (int i=0; i<_length; i++) _segments[i].RefreshInertia();
        }

        private void LimitHit(float pushSetting)
        {
            if (!_ragdoll._hasImpulse) return;
            var bone = _ragdoll._impulseRigidbodySpawner?.Rigidbody;
            float mass = bone != null ? Positive(bone.mass) : 0f;
            float size = Positive(_ragdoll._impulseThrust);
            float direction = Positive(_ragdoll._impulseDirection.magnitude);
            _rawImpulse = Positive(size * direction);
            float thrust = direction > .0001f ?
                Dynamics.LocalImpulse(_rawImpulse, mass, _shock, pushSetting) / direction : 0f;
            _appliedImpulse = thrust > 0f ? thrust * direction : 0f;
            _ragdoll._impulseThrust = thrust;
        }

        private Pose LocalReaction(Region part, int side, Pose pose, float age)
        {
            float t = Mathf.Clamp(age / .22f, 0f, 1f);
            float twitch = _shock * 4f * t * (1f - t);
            float bend = 0f, turn = 0f;
            if (side != 0 && side == _hurtArm && (part == Region.Shoulder || part == Region.Elbow))
            {
                bend = .38f * twitch;
                turn = -.29f * side * twitch;
            }
            if (part == Region.Shoulder && _part == EBodyPart.Chest && side * _impactSide > .08f)
                bend -= .28f * twitch;
            if (part == Region.Knee && side == _weakLeg && side != 0) bend += .22f * twitch;
            if (part == Region.Head && _part == EBodyPart.Head) turn = -.27f * _impactSide * twitch;
            // No directional gait from rest. Release both knees and fold
            // about the hip with the feet left in contact with the floor.
            if (_canFall && !_directed && age < .70f)
            {
                float drop = Mathf.Clamp(age * 5.5f, 0f, 1f) * Mathf.Clamp((.70f-age)*4f, 0f, 1f);
                // Allow a knee to descend beneath the hip instead of always
                // forcing both thighs to the chest as soon as the feet unload.
                float bias = Mathf.Clamp(.50f + .50f * side * _impactSide, 0f, 1f);
                if (part == Region.Knee)
                    bend += drop * ((side == _weakLeg ? 1.75f : 1.29f) + .38f * bias - pose.Bend);
                if (part == Region.Hip)
                    bend += drop * ((_forwardFall ? .18f : .16f) + .40f * bias - pose.Bend);
                if (part == Region.Spine) bend += drop * .22f;
            }
            return new Pose(pose.Bend + bend, pose.Turn + turn, pose.Lean);
        }

        // Two-link inverse kinematics. Intersect the hip and ankle spheres
        // in the plane selected by the anatomical forward vector. The knee
        // bends forward even while the ankle travels backwards or sideways.
        private void GuideKnee(Rigidbody shin, Vector3 target, float weight, float dt)
        {
            _ikValid = false;
            int index = _swingSide < 0 ? _leftShin : _rightShin;
            Rigidbody thigh = _segments[_segments[index].Upstream].Body;
            if (thigh == null || thigh.isKinematic || !_supported) return;
            Vector3 hip = thigh.position;
            float upper = (shin.position - hip).magnitude;
            float lower = (_swingSide < 0 ? _leftLever : _rightLever).magnitude;
            Vector3 aim = target - hip;
            if (upper < .20f || upper > .68f || lower < .20f || lower > .68f ||
                aim.sqrMagnitude < .04f) return;
            Vector3 axis = aim.normalized;
            Vector3 forward = KneeForward;
            Vector3 pole = Vector3.ProjectOnPlane(forward, axis);
            if (pole.sqrMagnitude < .04f) return;
            float reach = Mathf.Clamp(aim.magnitude, Mathf.Abs(upper - lower) + .035f, upper + lower - .004f);
            float along = (upper * upper - lower * lower + reach * reach) / (2f * reach);
            float height = Mathf.Sqrt(Math.Max(0f, upper * upper - along * along));
            Vector3 femur = axis * along + pole.normalized * height;
            Vector3 calf = axis * reach - femur;
            _ikKnee = Mathf.Clamp(Mathf.Atan2(Vector3.Cross(femur, calf).magnitude,
                Vector3.Dot(femur, calf)), .10f, 1.93f);
            _ikHip = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(femur, forward), -femur.y), -.52f, 1.52f);
            _ikValid = true;
            _ikTicks++;
            Vector3 error = Vector3.ProjectOnPlane(hip + femur - shin.position, axis);
            float delta = Vector3.Dot(error, pole.normalized);
            float force = Mathf.Clamp((_shuffle ? 48f : 115f) * delta, -18f, 24f);
            Vector3 impulse = pole.normalized * (force * weight * thigh.mass * Math.Min(dt, .022f));
            thigh.AddForceAtPosition(impulse, shin.position, ForceMode.Impulse);
            _pelvis.AddForce(-impulse, ForceMode.Impulse);
        }

        // Let existing momentum carry the body, but do not keep towing a
        // stationary shoe across the ground with the torso drive.
        private float TransferDrive(float advance, float lead)
        {
            if (!_supported) return 0f;
            float progress = Mathf.Clamp(advance / Math.Max(.10f, _footReach), 0f, 1f);
            float lift = Mathf.Clamp(_clearance / .065f, 0f, 1f);
            float phase = Mathf.Clamp((_stepPhase - .15f) * 2f, 0f, 1f);
            float lag = Mathf.Clamp((_stepPhase - progress - .16f) * 3f, 0f, 1f);
            float drive = 1f - phase * Math.Max(1f - lift, lag);
            if (_passing && lead < -.08f && _stepPhase > .72f) drive *= .35f;
            return drive;
        }

        private void RecordStep(string result, Vector3 foot, float advance, float lead, float width, float gap)
        {
            if (!Plugin.Diagnostics.Value || _recorded == _strideIndex) return;
            _recorded = _strideIndex;
            Plugin.Events.LogInfo($"Gait: id={_seed}, n={_strideIndex+1}, leg={_swingSide}, mode={(_shuffle ? (_opening ? "open" : "close") : (_backStep ? "back" : "forward"))}, result={result}, arc={_arc:F3}, yawDeg={_hipYaw * Mathf.Rad2Deg:F1}, chestDeg={_chestYaw * Mathf.Rad2Deg:F1}, phase={_stepPhase:F2}, fromLead={Vector3.Dot(_swingFrom - _stancePoint, _heading):F3}, reach={_footReach:F3}, lift={_clearance:F3}, advance={advance:F3}, lead={lead:F3}, width={_widthAtLift:F3}/{width:F3}, gap={gap:F3}, at={Time.time - _start:F3}, swing={Time.time - _start - _swingStart:F3}, singleSupport={_singleSupport:F3}, drop={HipDrop():F3}, ik={_ikValid}, hip={Vector3.Dot(_pelvis.worldCenterOfMass - foot, _heading):F3}");
        }

        private void RecordInterrupted()
        {
            if (!Plugin.Diagnostics.Value || _strideIndex < 0 || _recorded == _strideIndex ||
                _pelvis == null || _segments == null) return;
            Rigidbody swing = _segments[_swingSide < 0 ? _leftShin : _rightShin].Body;
            Rigidbody support = _segments[_swingSide < 0 ? _rightShin : _leftShin].Body;
            if (swing == null || support == null) return;
            Vector3 foot = Ankle(swing), span = foot - Ankle(support);
            float gap = Surface(foot, out float floor, out _) ? Mathf.Abs(foot.y - floor - _soleHeight) : -1f;
            RecordStep(_shot ? "shot" : _exit, foot, Vector3.Dot(foot - _swingFrom, _heading),
                Vector3.Dot(span, _heading), Vector3.Dot(span, _bodySide) * _swingSide, gap);
        }
    }
}
