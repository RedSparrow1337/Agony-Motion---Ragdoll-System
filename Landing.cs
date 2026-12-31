// Agony Motion 2.0.0 for SPT 5.0. Modified for Unity 6 and IL2CPP. See NOTICE.
using System;
using UnityEngine;

namespace AgonyMotion
{
    internal sealed partial class Motion
    {
        private string _yieldReason;
        private bool _observing;
        private float _releasedAt;
        private const float ObservationWindow = .10f;
        private float ContactGap => _shuffle || _backStep ? .038f : .047f;

        private bool BrokenChain() =>
            _segments[_chestIndex].Detached || _segments[_leftShin].Detached || _segments[_rightShin].Detached ||
            _segments[_segments[_leftShin].Upstream].Detached || _segments[_segments[_rightShin].Upstream].Detached;

        private bool WidthOK(float width) => _opening ? width > .23f && width > _widthAtLift + .06f :
            width >= .09f && width < _widthAtLift - .06f;

        private string Placement(float advance, float lead, float width) =>
            _clearance < .065f ? "lowLift" : advance < .10f ? "short" :
            _shuffle ? (WidthOK(width) ? "land" : "width") : lead >= .09f ? "land" : "behind";

        // Read only. The stance joint has already been removed. Keep the final
        // active sample and all normal counters unchanged, even after touchdown.
        private void WatchRaisedFoot(float age, Vector3 foot)
        {
            if (!Plugin.Diagnostics.Value || _clearance < .065f ||
                !Surface(foot, out float floor, out _) || foot.y - floor - _soleHeight < ContactGap) return;
            _releasedAt = age;
            _observing = true;
        }

        private void ObserveLanding(float age)
        {
            if (!Plugin.Diagnostics.Value) { _observing = false; return; }
            if (BrokenChain() || _rhythm.Settled || _pelvis == null || _pelvis.isKinematic)
            { EndObservation(_rhythm.Settled ? "settled" : "detached"); return; }
            var swing = _segments[_swingSide < 0 ? _leftShin : _rightShin].Body;
            var stance = _segments[_swingSide < 0 ? _rightShin : _leftShin].Body;
            if (swing.isKinematic || stance.isKinematic) { EndObservation("kinematic"); return; }
            Vector3 foot = Ankle(swing);
            if (!Surface(foot, out float floor, out _)) { EndObservation("lostFloor"); return; }
            float height = foot.y - floor - _soleHeight;
            float elapsed = age - _releasedAt;
            if (elapsed <= ObservationWindow + .00001f && Mathf.Abs(height) < ContactGap)
            {
                Vector3 span = foot - Ankle(stance);
                float advance = Vector3.Dot(foot - _swingFrom, _heading);
                float lead = Vector3.Dot(span, _heading);
                float width = Vector3.Dot(span, _bodySide) * _swingSide;
                EndObservation(Placement(advance, lead, width), height, elapsed, advance, lead, width);
            }
            else if (elapsed >= ObservationWindow - .00001f) EndObservation("timeout", height);
        }

        private void EndObservation(string result, float height = -1f, float contact = -1f,
            float advance = 0f, float lead = 0f, float width = 0f)
        {
            _observing = false;
            if (Plugin.Diagnostics.Value)
                Plugin.Events.LogInfo($"Gait observed: id={_seed}, n={_strideIndex+1}, cause={_yieldReason}, result={result}, contact={contact:F3}, height={height:F3}, lift={_clearance:F3}, advance={advance:F3}, lead={lead:F3}, width={_widthAtLift:F3}/{width:F3}");
        }
    }
}
