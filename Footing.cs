using System;
using UnityEngine;

namespace AgonyMotion
{
    internal sealed partial class Motion
    {
        private bool _tracked, _carry, _supported;
        private Vector3 _leftFoot, _rightFoot, _leftRate, _rightRate, _recentVelocity;
        private Vector3 _leftLever, _rightLever;
        private float _footDifference, _period, _liftStart, _landingY, _soleHeight, _peakSlip;
        private static readonly RaycastHit[] GroundHits = new RaycastHit[16];

        internal void InheritStep(Vector3 l, Vector3 r, Vector3 lv, Vector3 rv, Vector3 travel, float period)
        {
            if (_pelvis == null || (l - _pelvis.position).sqrMagnitude > 1.8f ||
                (r - _pelvis.position).sqrMagnitude > 1.8f || (l - r).sqrMagnitude < .001f ||
                lv.sqrMagnitude > 144f || rv.sqrMagnitude > 144f) return;
            _tracked = true;
            _leftFoot = l; _rightFoot = r; _leftRate = lv; _rightRate = rv;
            _period = period;
            _recentVelocity = Vector3.ProjectOnPlane(travel, Vector3.up);
        }

        private static Vector3 Lever(Rigidbody shin, Vector3 foot, bool observed)
        {
            Vector3 offset = foot - shin.position;
            if (!observed || offset.sqrMagnitude < .065f || offset.sqrMagnitude > .36f)
            {
                offset = (shin.worldCenterOfMass - shin.position) * 2f;
                if (offset.sqrMagnitude > .01f)
                    offset = offset.normalized * Mathf.Clamp(offset.magnitude, .35f, .47f);
            }
            return Quaternion.Inverse(shin.rotation) * offset;
        }

        private Vector3 Ankle(Rigidbody shin)
        {
            return shin.position + shin.rotation * (shin == _segments[_leftShin].Body ? _leftLever : _rightLever);
        }

        // Probe from above the ankle, even if the shoe clips a stair edge.
        private bool Surface(Vector3 point, out float floor, out Vector3 normal)
        {
            floor = 0f;
            normal = Vector3.up;
            int n = Physics.RaycastNonAlloc(point + Vector3.up * .32f, -Vector3.up, GroundHits,
                .97f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = 1f;
            for (int i = 0; i < n; i++)
            {
                var h = GroundHits[i];
                if (h.normal.y < .63f || h.distance >= nearest || h.rigidbody != null ||
                    h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
                floor = h.point.y;
                normal = h.normal;
                nearest = h.distance;
            }
            return nearest < 1f;
        }

        private float _grade, _crossSlope, _baseFloor, _supportFloor, _flight, _imbalance;
        private float _lateralError, _tuck, _shock;
        private int _weakLeg, _hurtArm, _transfers;
        private string _exit = "ineligible";

        private void ReadSlope(Vector3 normal)
        {
            _grade = Mathf.Clamp(-Vector3.Dot(_heading, normal) / normal.y, -.85f, .85f);
            _crossSlope = Mathf.Clamp(-Vector3.Dot(_lateral, normal) / normal.y, -.85f, .85f);
        }

        private bool BeginFooting(Rigidbody left, Rigidbody right)
        {
            _leftLever = Lever(left, _leftFoot, _tracked);
            _rightLever = Lever(right, _rightFoot, _tracked);
            _exit = "rig";
            if (_leftLever.sqrMagnitude < .04f || _rightLever.sqrMagnitude < .04f) return false;
            Vector3 l = Ankle(left), r = Ankle(right);
            bool onL = Surface(l, out float floorL, out Vector3 nl);
            bool onR = Surface(r, out float floorR, out Vector3 nr);
            _exit = "noGround";
            if (!onL && !onR)
            {
                Vector3 center = _pelvis.worldCenterOfMass - Vector3.up * .78f;
                if (!Surface(center, out floorL, out nl)) return false;
                nr = nl;
                floorR = floorL;
                onL = onR = true;
            }
            float hl = onL ? l.y - floorL : 1f, hr = onR ? r.y - floorR : 1f;
            float low = Math.Min(hl, hr);
            if (low > .32f || low < -.26f) return false;
            _baseFloor = _supportFloor = hl <= hr ? floorL : floorR;
            _soleHeight = Mathf.Clamp(low, .015f, low > .17f ? .065f : .125f);
            ReadSlope(hl <= hr ? nl : nr);
            float difference = hr - hl;
            _footDifference = onL && onR ? difference : r.y - l.y;
            float speed = Vector3.Dot(_rightRate - _leftRate, _heading);
            _carry = _tracked && _motionSpeed > .12f &&
                (Mathf.Abs(speed) > .35f || Mathf.Abs(difference) > .035f || _period > 0f);
            if (Mathf.Abs(difference) > .045f) _leadLeg = difference > 0f ? 1 : -1;
            else if (_carry && Mathf.Abs(speed) > .35f) _leadLeg = speed > 0f ? 1 : -1;
            else if (_weakLeg != 0 && Mathf.Abs(_across) < .6f) _leadLeg = _weakLeg;
            _exit = "active";
            return true;
        }

        // A damped horizontal drive models shoe friction. All six degrees of
        // freedom stay unlocked. The force limit lets the foot yield under load.
        private ConfigurableJoint _sole;
        private void LoadFoot(Rigidbody shin, Vector3 foot)
        {
            if (_sole == null)
            {
                var go = new GameObject("Agony Motion - friction");
                go.transform.position = foot;
                var pin = go.AddComponent<Rigidbody>();
                pin.isKinematic = true;
                pin.useGravity = false;
                _sole = go.AddComponent<ConfigurableJoint>();
                _sole.autoConfigureConnectedAnchor = false;
                _sole.xMotion = _sole.yMotion = _sole.zMotion = ConfigurableJointMotion.Free;
                _sole.angularXMotion = _sole.angularYMotion = _sole.angularZMotion = ConfigurableJointMotion.Free;
            }
            _sole.connectedBody = shin;
            _sole.anchor = _sole.transform.InverseTransformPoint(foot);
            _sole.connectedAnchor = shin == _segments[_leftShin].Body ? _leftLever : _rightLever;
            float grip = (_weakLeg == -_swingSide ? .72f : 1f) / (1f + .5f * Mathf.Abs(_grade));
            var resistance = new JointDrive { positionSpring = 14000f, positionDamper = 1100f,
                maximumForce = Mathf.Clamp(shin.mass * 148f, 240f, 780f) * grip };
            _sole.xDrive = _sole.zDrive = resistance;
            _supported = true;
        }

        private void UnloadFoot()
        {
            if (_supported && _sole != null)
            {
                _sole.xDrive = _sole.zDrive = new JointDrive();
                _sole.connectedBody = null;
            }
            _supported = false;
        }

        private void ReleaseFooting()
        {
            if (_observing) EndObservation(_shot ? "shot" : "cancelled");
            if (_striding && _exit == "active") _exit = _shot ? "shot" : "release";
            if (_striding) RecordInterrupted();
            UnloadFoot();
            if (_sole != null)
            {
                var go = _sole.gameObject;
                _sole = null;
                if (Application.isPlaying) UnityEngine.Object.Destroy(go);
                else UnityEngine.Object.DestroyImmediate(go);
            }
            _striding = false;
        }

        private void EndSteps(float age, string reason)
        {
            _exit = reason;
            ReleaseFooting();
            _strideTime = Math.Min(age, _strideTime);
        }

        private bool CheckFooting(Rigidbody shin, float dt)
        {
            if (shin.isKinematic) return false;
            Vector3 foot = Ankle(shin);
            bool found = Surface(foot, out float floor, out Vector3 normal);
            float height = foot.y - floor - _soleHeight;
            if (!found || height > .22f || height < -.21f)
            {
                UnloadFoot();
                _flight += dt;
                return _flight <= .14f;
            }
            _flight = 0f;
            _supportFloor = floor;
            ReadSlope(normal);
            if (height > .15f) UnloadFoot();
            if (!_supported && height < .11f)
            {
                _stancePoint = foot;
                LoadFoot(shin, foot);
            }
            if (_supported)
            {
                Vector3 drift = Vector3.ProjectOnPlane(foot - _stancePoint, Vector3.up);
                float slip = drift.magnitude;
                _peakSlip = Math.Max(_peakSlip, slip);
                // Let a loaded ankle yield rather than pulling the shin backwards.
                if (slip > .085f) UnloadFoot();
            }
            return true;
        }

        private void Balance(float age, float dt)
        {
            if (!_canFall || _torso == null || _pelvis == null ||
                _segments[_chestIndex].Detached || _rhythm.Settled)
            { _tuck = 0f; return; }
            Vector3 trunk = _torso.worldCenterOfMass - _pelvis.worldCenterOfMass;
            float lean = 1f - trunk.normalized.y;
            float down = Math.Max(0f, -_pelvis.velocity.y);
            if (_striding)
            {
                Vector3 v = _pelvis.velocity * .62f + _torso.velocity * .38f;
                Vector3 load = _pelvis.worldCenterOfMass + trunk * .38f + v * .14f - _stancePoint;
                float side = Vector3.Dot(load, _lateral) - _crossSlope * .10f;
                float reach = Vector3.Dot(load, _heading) - _grade * .10f;
                // At speed the trunk must pass the stance ankle. Only discount
                // the part already covered by the opposite foot in flight.
                if (_passing && _motionSpeed > 1.15f && _supported)
                {
                    Vector3 foot = Ankle(_segments[_swingSide < 0 ? _leftShin : _rightShin].Body);
                    float cover = Vector3.Dot(foot - _stancePoint, _heading);
                    float exchange = Mathf.Clamp((_stepPhase - .28f) * 1.8f, 0f, 1f);
                    reach -= exchange * Mathf.Clamp(cover, 0f, .46f);
                }
                _lateralError += (Mathf.Clamp(side, -.32f, .32f) - _lateralError) * Math.Min(1f, 16f * dt);
                _imbalance = Mathf.Clamp((reach - .26f) * 2f + Mathf.Abs(side) +
                    lean + .12f * down + (_weakLeg == -_swingSide ? .16f : 0f), 0f, 1f);
                _tuck = .15f * _imbalance * Mathf.Clamp(age * 5f, 0f, 1f);
            }
            else
            {
                float onset = Mathf.Clamp((age - _strideTime) * 6f, 0f, 1f);
                _tuck = onset * Mathf.Clamp(.075f + .42f * _shock + .9f * lean +
                    .16f * down + .22f * _imbalance + (_part == EBodyPart.Stomach ? .24f : 0f), 0f, 1f);
            }
        }

        private Pose Protect(Region part, int side, Pose pose)
        {
            if (_tuck <= 0f) return pose;
            float flex = 0f;
            switch (part)
            {
                case Region.Hip: flex = side == _weakLeg ? .63f : .37f; break;
                case Region.Knee: flex = side == _weakLeg ? .79f : .48f; break;
                case Region.Spine: flex = _part == EBodyPart.Stomach ? .49f : .27f; break;
                case Region.Head: flex = .20f; break;
                case Region.Elbow: flex = side == _hurtArm ? .63f : .35f; break;
                default: return pose;
            }
            return new Pose(Math.Min(part == Region.Knee ? 2.24f : 1.94f, pose.Bend + flex * _tuck),
                pose.Turn, pose.Lean);
        }
    }
}
