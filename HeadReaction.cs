// Agony Motion 2.0.0. Short asymmetric response for upright head hits. See NOTICE.
using System;
using UnityEngine;

namespace AgonyMotion
{
    internal sealed partial class Motion
    {
        private bool _headResponse;
        private float _flinch;
        private int HeadSide => _stumble.Goal == 0f ? _softSide : Math.Sign(_stumble.Goal);

        private Pose HeadResponse(Region part, int side, Pose pose)
        {
            // Lead with one shoulder. Let the head lag without a hard neck impulse.
            // Legs in an active stride stay exclusively under the gait controller.
            int direction = HeadSide;
            float pulse = _flinch;
            bool near = side == direction;
            switch (part)
            {
                case Region.Spine:
                    float turn = _turnStarted ? .09f : .45f;
                    return new Pose(pose.Bend + (_striding ? .08f : .16f) * pulse,
                        Mathf.Clamp(pose.Turn + turn * direction * pulse, -.84f, .84f),
                        pose.Lean - .28f * direction * pulse);
                case Region.Head:
                    return new Pose(pose.Bend + .14f * pulse,
                        Mathf.Clamp(pose.Turn - .18f * direction * pulse, -.48f, .48f));
                case Region.Shoulder:
                    return new Pose(pose.Bend + (near ? -.12f : .25f) * pulse, pose.Turn,
                        pose.Lean + side * (near ? .19f : .40f) * pulse);
                case Region.Elbow:
                    return new Pose(pose.Bend + (near ? .42f : .13f) * pulse, pose.Turn, pose.Lean);
                case Region.Knee when !_directed:
                    float target = near ? 1.55f : .36f;
                    return new Pose(pose.Bend + (target - pose.Bend) * pulse, pose.Turn, pose.Lean);
                case Region.Hip when !_directed:
                    return new Pose(pose.Bend + (near ? .40f : .09f) * pulse,
                        pose.Turn, pose.Lean - direction * .11f * pulse);
                default: return pose;
            }
        }
    }
}
