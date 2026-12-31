// Agony Motion 2.0.0. Optional ground movement diagnostics. See NOTICE.
using UnityEngine;

namespace AgonyMotion
{
    internal sealed partial class Motion
    {
        private struct SpeedSamples
        {
            private float _sum;
            private int _count;
            internal float Mean => _count == 0 ? -1f : _sum / _count;

            internal void Add(Rigidbody body)
            {
                if (body == null || body.isKinematic) return;
                float speed = body.angularVelocity.magnitude;
                if (!float.IsFinite(speed)) return;
                _sum += speed;
                _count++;
            }
        }

        private SpeedSamples _armRate, _legRate, _trunkRate;
        private int _groundSamples;
        private float _nextSample;

        // Include quiet intervals too. These are world-space angular speeds
        // in rad/s, not the target speeds requested by the controller.
        private void SampleGround(float age)
        {
            _nextSample = age + .05f;
            _groundSamples++;
            _trunkRate.Add(_pelvis);
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                if (link.Detached || link.Connection == null || link.Body == null ||
                    link.Parent == null || link.Connection.connectedBody != link.Parent) continue;
                switch (link.Part)
                {
                    case Region.Elbow:
                    case Region.Shoulder: _armRate.Add(link.Body); break;
                    case Region.Hip:
                    case Region.Knee: _legRate.Add(link.Body); break;
                    case Region.Spine: _trunkRate.Add(link.Body); break;
                }
            }
        }
    }
}
