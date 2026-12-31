// Agony Motion 2.0.0 for SPT 5.0. Modified for Unity 6 and IL2CPP. See NOTICE.
using System;
using EFT.Interactive;
using UnityEngine;

namespace AgonyMotion
{
    // One short-lived component per affected corpse. No secondary animator.
    internal sealed partial class Motion
    {
        private readonly BodyDriver _host;
        private Transform transform => _host.transform;
        internal Motion(BodyDriver host) => _host = host;

        internal static void StopAll()
        {
            foreach (var owner in new System.Collections.Generic.List<Motion>(Owners.Values))
                owner.Finish();
        }

        // Cache body-space inertia and the anatomical frame once per joint.
        private struct Inertia
        {
            private Quaternion _frame;
            private Vector3 _inv;
            internal Inertia(Rigidbody body)
            {
                _frame = Quaternion.Inverse(body.inertiaTensorRotation);
                var i = body.inertiaTensor;
                _inv = new Vector3(1f / Mathf.Max(.0001f, i.x), 1f / Mathf.Max(.0001f, i.y),
                    1f / Mathf.Max(.0001f, i.z));
            }
            internal float Along(Vector3 localAxis)
            {
                Vector3 a = _frame * localAxis;
                return a.x*a.x*_inv.x + a.y*a.y*_inv.y + a.z*a.z*_inv.z;
            }
        }

        private struct Segment
        {
            internal Rigidbody Body, Parent;
            internal Joint Connection;
            internal int Upstream;
            internal bool Detached;
            private float _oldGap;
            private const float RestGap = .018f;

            // EFT enables joint projection. Narrow its tolerance only while
            // the chain settles, and leave broken or replaced joints alone.
            internal void LimitStretch(bool restore)
            {
                if (Detached || Connection == null || Connection.connectedBody != Parent ||
                    (restore && _oldGap <= RestGap)) return;
                var hinge = Connection as CharacterJoint;
                var configurable = Connection as ConfigurableJoint;
                if (hinge == null && configurable == null) return;
                float current = hinge != null ? hinge.projectionDistance : configurable.projectionDistance;
                if (restore ? current != RestGap : current <= RestGap) return;
                if (!restore) _oldGap = current;
                float value = restore ? _oldGap : RestGap;
                if (hinge != null) hinge.projectionDistance = value;
                else configurable.projectionDistance = value;
            }
            internal Region Part;
            internal float JointRate;
            internal Bank Frame;
            internal int Side;
            private Vector3 _bend, _turn, _lean;
            private float _standing;
            private Quaternion _invRest;
            private Inertia _child, _parent;
            private float _initial, _torque, _scale, _assist, _bendLoad, _turnLoad, _leanLoad;
            private bool _multi;

            internal void RefreshInertia()
            {
                if (Body == null || Parent == null) return;
                _child = new Inertia(Body);
                _parent = new Inertia(Parent);
            }

            internal void SetFrame(Vector3 right, Vector3 up, Vector3 forward, int spines)
            {
                if (Part == Region.Spine) Frame.Bind(Body, right, up, forward);
                var parentInv = Quaternion.Inverse(Parent.rotation);
                _invRest = Quaternion.Inverse(parentInv * Body.rotation);
                _child = new Inertia(Body);
                _parent = new Inertia(Parent);
                // The child's origin is near the joint. Estimate flexion at death
                // so a crouched knee or an elbow holding a rifle is not bent twice.
                var distal = Body.worldCenterOfMass - Body.position;
                var proximal = Body.position - Parent.worldCenterOfMass;
                var axis = right;
                _scale = 1f;
                switch (Part)
                {
                    case Region.Elbow:
                    case Region.Knee:
                        bool arm = Part == Region.Elbow;
                        _torque = arm ? 13f : 42f;
                        _assist = arm ? 0f : 21f;
                        if (arm) axis = -right;
                        if (distal.sqrMagnitude > .0001f && proximal.sqrMagnitude > .0001f)
                        {
                            var a = proximal.normalized;
                            var b = distal.normalized;
                            var normal = Vector3.Cross(a, b);
                            var sine = normal.magnitude;
                            float cos = Vector3.Dot(a, b);
                            if (sine > .16f && (arm || Vector3.Dot(normal,right) > 0f))
                                axis = normal.normalized;
                            _initial = Mathf.Atan2(sine, cos);
                        }
                        else if (arm) _initial = .9f;
                        break;
                    case Region.Hip:
                    case Region.Shoulder:
                        axis = -right;
                        _multi = true;
                        _torque = Part == Region.Hip ? 64f : 24f;
                        _assist = Part == Region.Hip ? 64f : 11f;
                        float z = Vector3.Dot(distal, forward);
                        float down = -Vector3.Dot(distal, up);
                        if (z*z + down*down > .0001f)
                            _initial = Mathf.Clamp(Mathf.Atan2(z, down), -.48f, 1.65f);
                        break;
                    case Region.Head: _multi = true; _torque = 5f; break;
                    case Region.Foot: axis = -right; _torque = 4f; break;
                    default:
                        // Partial balance for initially upright torsos only.
                        _standing = Mathf.Clamp((up.y - .60f) * 3f, 0f, 1f);
                        _scale = 1f / Math.Max(1, spines);
                        _multi = true;
                        _torque = 62f;
                        _assist = 33f;
                        break;
                }
                _bend = parentInv * axis;
                _turn = parentInv * up;
                _lean = parentInv * forward;
            }

            // Scalar twist of the joint relative to the pose at death. Ignore
            // large impact velocities and equivalent quaternion sign changes.
            private float Solve(Vector3 axis, float target, Quaternion delta, Quaternion invRelative,
                Vector3 velocity, float dt, float effort, ref float load)
            {
                float rate = Vector3.Dot(velocity, axis);
                if (Mathf.Abs(rate) > 10f) { load = 0f; return 0f; }
                float proj = axis.x*delta.x + axis.y*delta.y + axis.z*delta.z;
                float angle = 2f * Mathf.Atan2(delta.w < 0f ? -proj : proj, Mathf.Abs(delta.w));
                float mobility = _child.Along(invRelative * axis) + _parent.Along(axis);
                float error = target - angle;
                float drive = Rhythm.Impulse(error, rate, mobility, dt, _torque, JointRate);
                // Effort multiplies the final torque budget and load assistance.
                // Limit feedback gain on an unloaded joint at high intensity
                // to avoid reversing its velocity on alternating physics ticks.
                float gain = effort * Math.Min(.82f, dt * 33f);
                if (gain > 1.32f) drive *= 1.32f / gain;
                if (_assist > 0f) drive += Rhythm.Assist(ref load, error, rate, dt, _assist);
                return drive;
            }

            internal void Drive(Pose pose, float effort, float twist, float balance, float dt)
            {
                if (Body.isKinematic || Parent.isKinematic) return;
                Quaternion root = Parent.rotation;
                Quaternion rootInv = Quaternion.Inverse(root);
                Quaternion relative = rootInv * Body.rotation;
                Quaternion inv = Quaternion.Inverse(relative);
                Quaternion delta = relative * _invRest;
                Vector3 rates = rootInv * (Body.angularVelocity - Parent.angularVelocity);
                if (_standing > 0f && balance > 0f)
                {
                    // Counter pelvis tilt through the spine, releasing before
                    // the sideways slump. No world-space pins or lifting force.
                    Vector3 gravityUp = rootInv * Vector3.up;
                    float weight = _standing * balance * Mathf.Clamp(Vector3.Dot(gravityUp, _turn), 0f, 1f);
                    pose = new Pose(pose.Bend + Mathf.Clamp(Vector3.Dot(gravityUp, _lean), -.36f, .36f) * weight,
                        pose.Turn, pose.Lean - Mathf.Clamp(Vector3.Dot(gravityUp, _bend), -.30f, .30f) * weight);
                }
                Vector3 local = _bend * Solve(_bend, pose.Bend * _scale - _initial, delta, inv, rates, dt, effort, ref _bendLoad);
                if (_multi && twist > 0f)
                {
                    local += _turn * Solve(_turn, pose.Turn * _scale, delta, inv, rates, dt, effort, ref _turnLoad);
                    if (Part != Region.Head)
                        local += _lean * Solve(_lean, pose.Lean * _scale, delta, inv, rates, dt, effort, ref _leanLoad);
                }
                float cap = _torque * Math.Min(.04f, dt);
                float size = local.sqrMagnitude;
                if (!(size > 1e-10f)) return;
                if (size > cap * cap) local *= cap / Mathf.Sqrt(size);
                Vector3 pair = root * local * effort;
                Body.AddTorque(pair, ForceMode.Impulse);
                Parent.AddTorque(-pair, ForceMode.Impulse);
            }
        }

        // Ground contact can absorb the counter-torque of the old opposing
        // joint pairs. Steer the absolute angle of the chest and pelvis as
        // well; only while horizontal, never rotate transforms directly.
        private struct Bank
        {
            private Vector3 _right, _up, _front;
            internal void Bind(Rigidbody body, Vector3 right, Vector3 up, Vector3 front)
            {
                Quaternion inv = Quaternion.Inverse(body.rotation);
                _right = inv * right;
                _up = inv * up;
                _front = inv * front;
            }

            internal void Axes(Rigidbody body, out Vector3 right, out Vector3 up, out Vector3 front)
            {
                Quaternion q = body.rotation;
                right = q * _right;
                up = q * _up;
                front = q * _front;
            }

            internal void Steer(Rigidbody body, float desired, float face, float effort, float dt,
                float rateScale, float forceScale)
            {
                Axes(body, out Vector3 right, out Vector3 up, out Vector3 front);
                float horizontal = Mathf.Clamp((.80f - Mathf.Abs(up.y)) * 3f, 0f, 1f);
                if (horizontal <= 0f || body.isKinematic) return;
                float angle = Mathf.Atan2(right.y * face, front.y * face);
                float velocity = -Vector3.Dot(body.angularVelocity, up);
                float error = desired - angle;
                if (Mathf.Abs(error) > 3.141593f) error += error > 0f ? -6.283185f : 6.283185f;
                if (Mathf.Abs(velocity) >= 8f)
                {
                    // Bleed off excess spin only during an active turn. Leave
                    // a released body and passive impacts to the game.
                    float excess = velocity - Mathf.Clamp(velocity, -7f, 7f);
                    float brake = Mathf.Clamp(excess, -150f * dt, 150f * dt);
                    body.AddTorque(up * (brake * horizontal * Math.Min(1f, effort)), ForceMode.VelocityChange);
                }
                else
                {
                    // Set the velocity target independently from the impulse
                    // available to overcome inertia and ground contact.
                    float rate = Math.Min(7.5f, 5.85f * rateScale);
                    float wanted = Mathf.Clamp(8f * rateScale * error, -rate, rate);
                    float gain = Math.Min(.98f, 68f * dt * forceScale * effort) * horizontal;
                    float cap = Math.Min(7.2f, 320f * dt * forceScale);
                    float dv = Mathf.Clamp((wanted - velocity) * gain, -cap, cap);
                    body.AddTorque(-up * dv, ForceMode.VelocityChange);
                }
            }
        }

        private Bank _chestBank, _hipBank;
        private int _chestIndex = -1;
        private float _face, _sign, _groundStart;
        private bool _driveReady;
        private float _pulse, _pulsePeak;
        private float _backSince = -1f, _sideUntil, _sideStart, _retryAt, _rollSide;
        private int _sideTries, _rollAttempts;

        private void ChooseSide(float faceY, float rightY, float now)
        {
            if (now < _sideUntil || now < _retryAt) return;
            if (faceY < .62f)
            {
                _backSince = -1f;
                _sideTries = 0;
                return;
            }
            if (_backSince < 0f) _backSince = now;
            if (now - _backSince < .14f / _tempo) return;
            // Pick the easier side on every return to the back. When pinned,
            // release for a moment and try the other direction next time.
            _rollSide = _sideTries > 0 ? -_rollSide :
                Mathf.Abs(rightY) > .14f ? (rightY > 0f ? 1f : -1f) : _rhythm.LeadingSide;
            _sideTries++;
            _rollAttempts++;
            _sideStart = now;
            _sideUntil = now + 1.65f / _tempo;
            _retryAt = _sideUntil + .3f / _tempo;
            _backSince = -1f;
            _face = 1f;
            _sign = _rollSide;
            _beat = -1;
        }

        private void DriveGround(float strength, float twist, float dt)
        {
            if (_chestIndex < 0 || _pelvis == null || _torso == null ||
                _segments[_chestIndex].Detached || _torso.isKinematic ||
                _pelvis.isKinematic || _rhythm.Ground <= 0f) return;
            _chestBank.Axes(_torso, out Vector3 right, out Vector3 up, out Vector3 front);
            // Ground phase is already validated by Rhythm.Observe.
            if (!_driveReady)
            {
                _driveReady = true;
                _groundStart = Time.time - _start;
                _face = front.y < 0f ? -1f : 1f;
                _startFace = front.y;
                _sign = Mathf.Abs(right.y) > .28f ? (right.y > 0f ? 1f : -1f) : _rhythm.LeadingSide;
            }
            if (twist <= 0f) { _sideUntil = _retryAt = 0f; _backSince = -1f; return; }
            float now = Time.time;
            ChooseSide(front.y, right.y, now);
            bool turning = now < _sideUntil;
            float boost = Math.Max(0f, twist - 1.5f);
            float forceScale = (.60f + .20f * strength) * (.8f + .2f * Math.Min(twist,1.5f) + .42f * boost);
            // Match the old default and peak torque budgets at Intensity 1 and 3.2.
            float load = Mathf.Clamp((strength - 1f) / 2.2f, 0f, 1f);
            forceScale *= 1.20f * (1f - load) + 1.40f * load;
            // Keep a destination through each contraction instead of always
            // reversing to zero. A turn can carry past vertical to the belly.
            if (!turning && _beat != _rhythm.Beat)
            {
                _beat = _rhythm.Beat;
                // After a strong turn the torso can be face down. Start the
                // next contraction from that side instead of aiming into the floor.
                if (boost > 0f && front.y * _face < -.62f)
                {
                    _face = -_face;
                    if (Mathf.Abs(right.y) > .16f) _sign = right.y > 0f ? 1f : -1f;
                }
                uint r = Rhythm.Mix(unchecked(_seed + 0x392043u * (uint)(_beat + 1)));
                float delta = (r & 255) * (.28f/255f);
                float goal;
                uint choice = r % 5;
                bool onBack = front.y > .55f;
                if (_beat == 0) goal = (choice == 0 ? 1.81f : 1.25f) + delta;
                else if (_beat % 3 == 1)
                    goal = choice < 2 ? .55f : choice == 2 || (choice == 3 && onBack) ? 2.65f : 1.38f;
                else if (_beat % 3 == 2)
                    goal = choice == 0 ? .3f : (choice >= 3 && onBack) ? 2.60f : 1.24f + delta;
                else goal = choice < 2 ? .50f : choice == 2 ? 2.56f : 1.4f;
                float multiplier = (Math.Min(1.13f, twist) + .11f * boost) * (.60f + .30f * strength);
                if (boost > 0f && _beat % 2 == 1)
                    goal *= 1f - .29f * boost;
                _rollGoal = _sign * _face * Math.Min(3.02f, multiplier * goal);
                _hipGoal = _rollGoal * (.85f + delta * .42f);
            }
            float support = Math.Min(1f, 2.15f * _rhythm.Effort) * _rhythm.Ground;
            float ramp = Mathf.Clamp(((Time.time - _start - _groundStart) * _tempo - (_hands != 0 ? .18f : 0f)) * 3f, 0f, 1f);
            float drive = Math.Min(1f, .43f * strength + .20f * Math.Min(strength, 1f)) * support * ramp;
            if (turning)
            {
                float fade = Mathf.Clamp(Math.Min(now - _sideStart, _sideUntil - now) * _tempo * 4f, 0f, 1f);
                float amount = Math.Min(1f, twist) + .14f * boost;
                float release = Mathf.Clamp(((now - _sideStart) * _tempo - .88f) * 2f, 0f, 1f);
                amount -= boost * .27f * release;
                _rollGoal = _rollSide * 1.61f * amount;
                _hipGoal = _rollSide * 1.53f * amount;
                drive = Math.Min(1f, .54f * Math.Min(1f, strength) + .18f * strength) * fade * amount * _rhythm.Ground;
            }
            drive *= 1f - .70f * _coast;
            float accent = _rhythm.LeadingSide * _pulse * (turning ? .50f : 1f);
            float chestTarget = accent == 0f ? _rollGoal : Mathf.Clamp(_rollGoal + .24f * accent,-3.05f,3.05f);
            float hipTarget = _hipGoal - .16f * accent;
            _chestBank.Steer(_torso, chestTarget, _face, drive, dt, _rollRateScale, forceScale);
            _hipBank.Steer(_pelvis, hipTarget, _face, drive, dt, _rollRateScale, forceScale);
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                if (link.Part != Region.Spine || i == _chestIndex || link.Detached) continue;
                link.Frame.Steer(link.Body, (_rollGoal + _hipGoal) * .5f, _face, drive * .94f, dt, _rollRateScale, forceScale);
            }
        }


        internal static int Count { get; private set; }
        private CorpseRagdoll _ragdoll;
        private Corpse _corpse;
        private Rigidbody _pelvis, _torso;
        private float _hipHeight;
        private Vector3 _bodyRight;
        private Segment[] _segments;
        private int _length;
        private float _start, _duration, _expiry, _created;
        private int _birthFrame;
        private string _fatalRound;

        internal void RememberRound(string id)
        {
            if (Time.frameCount == _birthFrame && !string.IsNullOrEmpty(id)) _fatalRound = id;
        }

        // A bullet can hit several body colliders or create multiple
        // fragments. EFT's ammo item ID is common to those impacts.
        private bool _held, _finished;
        // The sleep callback may supply a different wrapper for the same bone.
        // Store IDs so destroyed bones can also be removed without touching Unity.
        private static readonly System.Collections.Generic.Dictionary<ulong, Motion> Owners = new();
        private System.Collections.Generic.List<ulong> _registered;

        internal static bool KeepAwake(Rigidbody part)
        {
            return part != null && Owners.TryGetValue(part.GetEntityId().GetRawData(), out Motion owner) &&
                owner != null && owner.ProtectPhysics;
        }

        private void ForgetBodies()
        {
            if (_registered == null) return;
            foreach (ulong id in _registered)
                if (Owners.TryGetValue(id, out Motion owner) && ReferenceEquals(owner, this))
                    Owners.Remove(id);
            _registered = null;
        }

        private Rhythm _rhythm;
        private Il2CppSystem.Func<bool,float,bool> _previous, _guard;
        private bool Live => _held && _corpse != null &&
            _corpse.Ragdoll?.Pointer == _ragdoll.Pointer && !_ragdoll._isPhysicsDone;
        internal bool Holding => Live && !_shot && Plugin.Active.Value && Plugin.Strength.Value > 0f &&
            Time.time < _expiry;

        // Keep both EFT sleep paths blocked together until the whole chain
        // settles. A single locked limb can anchor a body sliding downhill.
        private bool _shot;
        private float _quiet;
        private bool Settling => Live && Plugin.Active.Value &&
            (_shot || (Time.time >= _expiry && _expiry - _created >= 13.5f));
        internal bool ProtectPhysics => Holding || Settling;

        private static bool Moving(Rigidbody body, bool coarse)
        {
            return body != null && !body.isKinematic &&
                (body.linearVelocity.sqrMagnitude > (coarse ? .04f : .0049f) ||
                 (!coarse && body.angularVelocity.sqrMagnitude > .1225f));
        }

        private void Settle()
        {
            float elapsed = Time.time - _expiry;
            bool coarse = elapsed > 10f;
            bool moving = Moving(_pelvis, coarse) || Moving(_torso, coarse);
            for (int i = 0; !moving && !coarse && i < _length; i++)
                if (!_segments[i].Detached) moving = Moving(_segments[i].Body, false);
            _quiet = moving ? 0f : _quiet + Time.fixedDeltaTime;
            if (elapsed >= .85f && _quiet >= .45f) Finish();
        }

        internal void StopForShot()
        {
            if (!Holding) return;
            _shot = true;
            RestoreMass();
            ReleaseFooting();
            _expiry = Time.time;
            if (_pelvis != null && !_pelvis.isKinematic) _pelvis.WakeUp();
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                if (!link.Detached && link.Body != null && !link.Body.isKinematic)
                {
                    link.LimitStretch(false);
                    link.Body.WakeUp();
                }
            }
        }

        internal bool Begin(Corpse corpse, uint seed, EBodyPart hit)
        {
            _created = Time.time;
            Plan(seed, hit);
            _birthFrame = Time.frameCount;
            _corpse = corpse;
            _ragdoll = corpse.Ragdoll;
            var spawners = _ragdoll._rigidbodySpawners;
            if (spawners == null || spawners.Length == 0 || !_host.isActiveAndEnabled) return false;
            _segments = new Segment[spawners.Length];
            Rigidbody left = null, right = null, head = null;
            int spines = 0;
            foreach (var spawner in spawners)
            {
                if (spawner == null) continue;
                Rigidbody body = spawner.Rigidbody;
                if (body == null) continue;
                string name = body.name;
                if (Has(name, "pelvis")) { _pelvis = body; continue; }
                if (!Identify(name, out Region part, out int side)) continue;
                if (part == Region.Head) head = body;
                if (part == Region.Spine) _torso = body;
                if (part == Region.Hip && side < 0) left = body;
                if (part == Region.Hip && side > 0) right = body;
                Joint joint = body.GetComponent<Joint>();
                if (joint == null || joint.connectedBody == null || joint.connectedBody == body) continue;
                if (part == Region.Spine) spines++;
                _segments[_length++] = new Segment {
                    Body = body, Connection = joint, Parent = joint.connectedBody, Side = side, Part = part,
                    JointRate = 1f + .5f * (_tempo - 1f)
                };
            }
            if (_length == 0) return false;
            if (_pelvis != null)
            {
                float best = -1f;
                for (int i = 0; i < _length; i++)
                {
                    if (_segments[i].Part != Region.Spine) continue;
                    float dist = (_segments[i].Body.worldCenterOfMass - _pelvis.worldCenterOfMass).sqrMagnitude;
                    if (dist <= best) continue;
                    best = dist;
                    _chestIndex = i;
                    _torso = _segments[i].Body;
                }
            }
            if (_torso == null) _torso = head;
            // Each branch points back toward the pelvis. If the upper arm
            // separates, the elbow below it must stop moving as well.
            for (int i = 0; i < _length; i++)
            {
                _segments[i].Upstream = -1;
                for (int j = 0; j < _length; j++)
                    if (_segments[i].Parent == _segments[j].Body)
                    {
                        _segments[i].Upstream = j;
                        break;
                    }
            }
            Vector3 up = head != null && _pelvis != null
                ? head.worldCenterOfMass - _pelvis.worldCenterOfMass : transform.up;
            up = up.sqrMagnitude > 0.001f ? up.normalized : transform.up;
            Vector3 lateral = left != null && right != null
                ? right.position - left.position : transform.right;
            lateral = Vector3.ProjectOnPlane(lateral, up);
            if (lateral.sqrMagnitude < 0.0001f) lateral = Vector3.ProjectOnPlane(transform.right, up);
            if (lateral.sqrMagnitude < 0.0001f) lateral = Vector3.Cross(up, transform.forward);
            if (lateral.sqrMagnitude < 0.0001f) return false;
            lateral.Normalize();
            Vector3 forward = Vector3.Cross(lateral, up).normalized;
            for (int i = 0; i < _length; i++) _segments[i].SetFrame(lateral, up, forward, spines);
            _start = Time.time + Plugin.Delay.Value;
            _duration = Plugin.Duration.Value;
            _expiry = _start + _duration;
            if (_pelvis != null)
            {
                if (_chestIndex >= 0)
                {
                    _chestBank.Bind(_torso, lateral, up, forward);
                    _hipBank.Bind(_pelvis, lateral, up, forward);
                }
                _hipHeight = _pelvis.worldCenterOfMass.y;
                _bodyRight = Quaternion.Inverse(_pelvis.rotation) * lateral;
            }
            _rhythm = new Rhythm(seed, hit);
            _previous = _ragdoll._checkCorpseIsStill;
            _guard = new Func<bool, float, bool>(CheckStill);
            _ragdoll._checkCorpseIsStill = _guard;
            _held = true;
            Count++;
            _registered = new System.Collections.Generic.List<ulong>(spawners.Length);
            for (int i = 0; i < spawners.Length; i++)
            {
                if (spawners[i] == null) continue;
                var rb = spawners[i].Rigidbody;
                if (rb == null) continue;
                ulong id = rb.GetEntityId().GetRawData();
                _registered.Add(id);
                Owners[id] = this;
            }
            if (Plugin.Diagnostics.Value)
                Plugin.Events.LogInfo($"Motion started: {_length} joints, {Count} active bodies, {hit}, {_rhythm.Style}, " +
                    $"id={_seed}, tempo={_tempo:F2}, intensity={Plugin.Strength.Value:F2}, " +
                    $"twist={Plugin.Twist.Value:F2}, duration={_duration:F2}, timeScale={Time.timeScale:F2}, fixedDt={Time.fixedDeltaTime:F4}");
            return true;
        }

        private static bool Has(string name, string token) =>
            name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool Identify(string name, out Region part, out int side)
        {
            side = Has(name,"HumanL") || Has(name,"left") || Has(name,"_L_") ? -1 :
                Has(name,"HumanR") || Has(name,"right") || Has(name,"_R_") ? 1 : 0;
            if (Has(name,"forearm") || Has(name,"lowerarm")) part = Region.Elbow;
            else if (Has(name,"upperarm") || Has(name,"shoulder")) part = Region.Shoulder;
            else if (Has(name,"thigh") || Has(name,"upleg")) part = Region.Hip;
            else if (Has(name,"calf") || Has(name,"shin") || Has(name,"lowerleg")) part = Region.Knee;
            else if (Has(name,"foot")) part = Region.Foot;
            else if (Has(name,"head") || Has(name,"neck")) { side = 0; part = Region.Head; }
            else if (Has(name,"spine") || Has(name,"chest")) { side = 0; part = Region.Spine; }
            else { part = Region.Spine; return false; }
            return true;
        }

        private bool CheckStill(bool sleeping, float elapsed)
        {
            if (ProtectPhysics) return false;
            return _previous != null ? _previous.Invoke(sleeping, elapsed) : sleeping;
        }

        private void PropagateDetachment()
        {
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                int parent = link.Upstream;
                for (int depth = 0; parent >= 0 && depth < _length; depth++)
                {
                    if (_segments[parent].Detached) { link.Detached = true; break; }
                    parent = _segments[parent].Upstream;
                }
            }
        }

        internal void Tick()
        {
            if (!Holding) { RestoreMass(); if (Settling) Settle(); else Finish(); return; }
            float now = Time.time;
            if (now < _start) return;
            float dt = Time.fixedDeltaTime;
            float rollStrength = Plugin.Twist.Value;
            float twist = Math.Min(1.5f, rollStrength);
            float age = now - _start;
            if (!_rhythm.Settled)
            {
                // Approximate touchdown from posture and vertical motion. This
                // uses a floor probe only for the forward fall near touchdown.
                float upright = 1f, drop = 0f, speed = 0f, tilt = 0f;
                if (_pelvis != null)
                {
                    Vector3 hip = _pelvis.worldCenterOfMass;
                    drop = _hipHeight - hip.y + (_striding ? _supportFloor - _baseFloor : 0f);
                    speed = _pelvis.linearVelocity.y;
                    tilt = (_pelvis.rotation * _bodyRight).y;
                    if (_torso != null)
                    {
                        Vector3 axis = _torso.worldCenterOfMass - hip;
                        if (axis.sqrMagnitude > .01f) upright = axis.normalized.y;
                    }
                }
                // A forward lean over a loaded leg can look horizontal while
                // the chest is still in the air. Let the fall finish before
                // the ground gestures start, especially at high Body twist.
                bool checkGround = _forwardFall && _torso != null && age - _strideTime < 1.48f;
                if (!checkGround || (!_striding && (upright < .46f || drop > .48f || age >= 1.48f) &&
                    Surface(_torso.worldCenterOfMass, out float floor, out _) &&
                    _torso.worldCenterOfMass.y - floor <= .31f))
                    _rhythm.Observe(age, upright, drop, speed, tilt);
            }
            float strength = Plugin.Strength.Value;
            if (_rhythm.Settled) RestoreMass();
            _rhythm.Advance(age, _duration, _strideTime, _tempo);
            if (_rhythm.Settled && Plugin.Diagnostics.Value && age >= _nextSample) SampleGround(age);
            float effort = strength * _rhythm.Effort;
            if (!_tumbling && now >= _sideUntil && !_striding && !_observing && !(effort > .001f) && !(_hands != 0 && age < _reachEnd && strength > 0f)) return;
            bool lostJoint = false;
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                if (!link.Detached && (link.Connection == null || link.Body == null ||
                    link.Parent == null || link.Connection.connectedBody != link.Parent))
                {
                    link.Detached = true;
                    lostJoint = true;
                }
            }
            // Detachment is permanent. Recheck descendants only on a new break.
            if (lostJoint) PropagateDetachment();
            if (_observing) ObserveLanding(age);
            MeasureTurn(age);
            Step(age, dt, strength);
            ApplyImpact(age, strength);
            Tumble(age, dt, strength);
            ContinueTurn(age, dt, strength);
            _flinch = _headResponse && _canFall && !_rhythm.Settled && !_segments[_chestIndex].Detached
                ? StumblePlan.Flinch(age * _tempo) : 0f;
            AssistFold(age);
            ContactBlend(age);
            _pulse = _tumbling || !_rhythm.Settled || _chestIndex < 0 || _segments[_chestIndex].Detached ?
                0f : _rhythm.Contraction * Math.Min(1f,effort) * Math.Min(1f,twist) *
                Plugin.GroundContractions.Value * (1f - _coast);
            _pulsePeak = Math.Max(_pulsePeak,_pulse);
            SampleFall(age);
            Balance(age, dt);
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                if (link.Detached) continue;
                Pose pose = _rhythm.Target(link.Part, link.Side, twist);
                // Give the absolute roll controller room to turn the torso.
                // At high strength, opposing spinal servos can cause jitter.
                float power = effort;
                if (link.Part == Region.Spine && strength > 1f && _rhythm.Ground > 0f)
                    power *= 1f - .16f * (strength - 1f) * _rhythm.Ground;
                if (_rhythm.Ground > 0f)
                {
                    float scale = 1f + (.27f * (strength - 2f)) * _rhythm.Ground;
                    float limit = link.Part == Region.Knee ? 2.25f : link.Part == Region.Hip ? 1.94f :
                        link.Part == Region.Elbow ? 2.02f : link.Part == Region.Shoulder ? 1.64f : .91f;
                    pose = new Pose(Math.Min(limit, pose.Bend * scale), pose.Turn * scale, pose.Lean * scale);
                }
                // Limit only active leg support; upper body and released legs remain free.
                if (_striding && (link.Part == Region.Hip || link.Part == Region.Knee))
                    power = Math.Min(power, 1.1f + .65f * Math.Max(0f, strength - 1f));
                if (_chestIndex >= 0 && (link.Part == Region.Elbow || link.Part == Region.Shoulder))
                {
                    bool reaching = Reaches(link.Side, age);
                    bool reacted = _bullet && age * _tempo < .22f && (link.Side == _hurtArm ||
                        (_part == EBodyPart.Chest && link.Side * _impactSide > .08f));
                    if (!reaching && _flinch <= 0f && Arm(link.Side) == ArmStyle.Loose && _tuck <= .12f && !reacted &&
                        !(link.Part == Region.Shoulder && _pulse > 0f)) continue;
                    float bend = link.Part == Region.Elbow ?
                        (reaching ? 1.35f : Arm(link.Side) == ArmStyle.Brace ? .78f : .38f) :
                        (reaching ? .64f : Arm(link.Side) == ArmStyle.Low ? .12f : .34f);
                    float free = reaching ? 0f : _rhythm.Ground;
                    pose = new Pose(bend + free * (pose.Bend - bend), pose.Turn * free, pose.Lean * free);
                    power *= reaching ? .55f : .65f;
                }
                if (_directed && link.Part == Region.Spine && !_rhythm.Settled)
                    pose = new Pose(pose.Bend + .12f * Math.Max(0f, _along), pose.Turn,
                        pose.Lean - .12f * _across);
                if (_striding && (link.Part == Region.Hip || link.Part == Region.Knee || link.Part == Region.Spine))
                    pose = StepPose(link.Part, link.Side, age, pose);
                if (_bullet && !_rhythm.Settled)
                {
                    pose = LocalReaction(link.Part, link.Side, pose, age * _tempo);
                    pose = YieldPose(link.Part, link.Side, pose, age, ref power);
                }
                if (_forwardFall && !_striding && !_rhythm.Settled && link.Part == Region.Spine)
                    pose = new Pose(Math.Max(pose.Bend, .76f), pose.Turn, pose.Lean);
                if (_bullet && !_rhythm.Settled && age < _reactionTime && !_striding)
                {
                    float x = age / _reactionTime;
                    float pulse = 4f * x * (1f - x) * _shock;
                    if (link.Part == Region.Spine)
                        pose = new Pose(pose.Bend + .29f * pulse, pose.Turn + .32f * pulse * _impactSide,
                            pose.Lean - .18f * pulse * _impactSide);
                    else if (link.Part == Region.Head)
                        pose = new Pose(pose.Bend + .16f * pulse, pose.Turn - .24f * pulse * _impactSide);
                }
                if (_bullet && !_rhythm.Settled && (_shoulderLead != 0f || _buckle > 0f))
                    pose = StumblePose(link.Part, link.Side, pose, age);
                if (_flinch > 0f) pose = HeadResponse(link.Part, link.Side, pose);
                if (now < _sideUntil && twist > 0f && (link.Part == Region.Hip || link.Part == Region.Knee))
                {
                    float tuck = Mathf.Clamp(Math.Min(now - _sideStart, _sideUntil - now) * _tempo * 3f, 0f, 1f) * Math.Min(1f, twist);
                    bool upper = link.Side == _rollSide;
                    float flex = link.Part == Region.Hip ? (upper ? 1.48f : .45f) : (upper ? 1.91f : .92f);
                    flex *= Mathf.Clamp(.70f + .15f * strength, .65f, 1.16f);
                    pose = new Pose(pose.Bend + (flex - pose.Bend) * tuck, pose.Turn * (1f - tuck),
                        pose.Lean * (1f - tuck) - (upper ? .28f * _rollSide * tuck : 0f));
                    power = Math.Max(power, Math.Min(1f, strength) * tuck);
                }
                TransitionPower(link.Part, link.Side, age, ref power);
                pose = Protect(link.Part, link.Side, pose);
                if (_foldRoll > 0f)
                {
                    pose = TuckRoll(link.Part, link.Side, pose);
                    if (link.Part == Region.Hip || link.Part == Region.Knee)
                        power = Math.Max(power, Math.Min(1f,strength)*_foldRoll);
                }
                if (_pulse > 0f)
                {
                    bool reaching = link.Part == Region.Shoulder && Reaches(link.Side,age);
                    pose = _rhythm.Emphasize(link.Part, link.Side, pose, reaching ? _pulse*.28f : _pulse);
                    if (link.Part == Region.Spine || (link.Part == Region.Shoulder && !reaching))
                        power *= 1f + .16f * _pulse;
                }
                link.Drive(pose, power, twist, (_directed || _forwardFall) ? 0f : _rhythm.Balance, dt);
            }
            if (!_tumbling)
            {
                if (_pitchSide == 0 || _maxPitch < .65f)
                {
                    Tip(age, dt, strength);
                    if (_forwardFall) CenterDrop(age, dt, strength);
                }
                DriveGround(strength, rollStrength, dt);
            }
            Hands(age, dt, _striding ? Math.Min(1f, strength) : strength);
        }

        private void Release()
        {
            ReleaseFooting();
            RestoreMass();
            ForgetBodies();
            if (_held)
            {
                _held = false;
                Count--;
                if (_shot)
                    for (int i = 0; i < _length; i++) _segments[i].LimitStretch(true);
                if (_ragdoll != null && _ragdoll._checkCorpseIsStill?.Pointer == _guard.Pointer)
                    _ragdoll._checkCorpseIsStill = _previous;
                if (Plugin.Diagnostics.Value)
                    Plugin.Events.LogInfo($"Motion ended: id={_seed}, part={_part}, source={_directionSource}, " +
                        $"hipSpeed={_hipSpeedAtHit:F3}, sampledSpeed={_recentVelocity.magnitude:F3}, speed={_motionSpeed:F2}, " +
                        $"along={_along:F2}, across={_across:F2}, impulse={_appliedImpulse:F3}, " +
                        $"forwardSetting={_forwardSetting:F1}, forwardFall={_forwardFall}, front={_startFace:F2}, " +
                        $"starts={_strideIndex+1}, clearSteps={_clearSteps}, sideSteps={_sideSteps}, " +
                        $"pairs={_stepPairs}, firstPair={_firstPair}, sidePairs={_sidePairs}, closeOpenPairs={_closeOpenPairs}, " +
                        $"plants={_plants}, ikTicks={_ikTicks}, rolls={_rollAttempts}, transfers={_transfers}, stop={_exit}, cause={_yieldReason ?? _exit}, " +
                        $"stumble={_strideTime:F2}s, travel={_distance:F2}m, maxSlip={_peakSlip:F3}m, " +
                        $"hipYawDeg={_stepHipYaw * Mathf.Rad2Deg:F1}, pathDeg={_pathYaw * 57.29578f:F1}, bucklePeak={_peakBuckle:F2}, " +
                        $"turnFinalGoalDeg={_stumble.Goal * Mathf.Rad2Deg:F1}, chestStepDeg={_stepChestYaw * Mathf.Rad2Deg:F1}, maxSplitDeg={_maxLead:F1}, " +
                        $"hipFallDeg={_hipYaw * Mathf.Rad2Deg:F1}, chestFallDeg={_chestYaw * Mathf.Rad2Deg:F1}, carrySec={_carrySeconds:F3}, headResponse={_headResponse}, " +
                        $"chestLeadDeg={_peakAhead * Mathf.Rad2Deg:F1}, finalLeg={_stumble.Leg}, finalStep={(_stumble.Leg == 0 ? 0 : _stumble.Step+1)}, kneeSwitched={_kneeSwitched}, " +
                        $"supportFlexDeg={_supportFlex:F1}, otherFlexDeg={_otherFlex:F1}, kneeAt={_kneeAt:F3}, kneeStartDeg={_kneeStart:F1}, kneePeakDeg={_kneePeak:F1}, leftFlexDeg={_leftFlex:F1}, rightFlexDeg={_rightFlex:F1}, " +
                        $"deepPlan={_deep}, plannedFinal={_stepCount}, pivotLoad={_peakPivotLoad:F2}, swingLag={_peakLag:F2}, cutStep={_cutStep}, " +
                        $"supportBias={_supportBias:F1}, foldAssist={_peakAssist:F2}, coastPeak={_maxCoast:F2}, lateLeg={_lateLeg}, " +
                        $"pushSetting={_pushSetting:F2}, rawImpulse={_rawImpulse:F3}, chestKickMps={_kickApplied:F3}, sinkPeak={_sinkPeak:F2}, contractionPeak={_pulsePeak:F2}, " +
                        $"lateSupport={_lateSupport}, tumbleSelected={_tryTumble}, tumbleEnd={_rollEnd}, pitchSide={_pitchSide}, pitchDeg={_maxPitch*Mathf.Rad2Deg:F1}, hipOverChestM={_inversion:F3}, " +
                        $"tempo={_tempo:F2}, groundAt={_rhythm.GroundAt:F3}, groundSamples={_groundSamples}, " +
                        $"armRadSec={_armRate.Mean:F2}, legRadSec={_legRate.Mean:F2}, trunkRadSec={_trunkRate.Mean:F2}, followUp={_shot}");
            }
            _fatalRound = null;
            _previous = _guard = null;
            _segments = null;
            _length = 0;
            _anchor = _pelvis = _torso = null;
            _corpse = null;
            _ragdoll = null;
        }

        internal void Finish()
        {
            if (_finished) return;
            _finished = true;
            Release();
            if (_host != null)
            {
                _host.Controller = null;
                UnityEngine.Object.Destroy(_host);
            }
        }

    }
}
