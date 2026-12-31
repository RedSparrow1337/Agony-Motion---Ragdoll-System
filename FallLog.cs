// Agony Motion 2.0.0. Measurements before the ground motion phase. See NOTICE.
using System;
using UnityEngine;

namespace AgonyMotion
{
    internal sealed partial class Motion
    {
        private float _leftFlex = -1f, _rightFlex = -1f;
        private float _kneeStart = -1f, _kneePeak = -1f, _kneeAt = -1f;
        private float _maxLead;

        private void BeginTurnTracking()
        {
            _measureYaw = _stumble.Goal != 0f || _tryTumble || Plugin.Diagnostics.Value;
            if (!_measureYaw) return;
            ReadYaw(_hipBank, _pelvis, ref _lastRight);
            ReadYaw(_chestBank, _torso, ref _lastChestRight);
        }

        private void SampleFall(float age)
        {
            if (!_canFall || _rhythm.Settled || !Plugin.Diagnostics.Value) return;
            if (_striding)
                _maxLead = Math.Max(_maxLead, Mathf.Abs(_chestYaw - _hipYaw) * Mathf.Rad2Deg);
            for (int i = 0; i < _length; i++)
            {
                ref Segment link = ref _segments[i];
                float angle = KneeFlex(i);
                if (angle < 0f) continue;
                if (link.Side < 0) _leftFlex = Math.Max(_leftFlex, angle);
                if (link.Side > 0) _rightFlex = Math.Max(_rightFlex, angle);
                if (link.Side == 0 || link.Side != _stumble.Leg || _peakBuckle <= 0f) continue;
                if (_kneeAt < 0f) { _kneeAt = age; _kneeStart = angle; }
                if ((age - _kneeAt) * _tempo <= .40f) _kneePeak = Math.Max(_kneePeak, angle);
            }
        }
    }
}
