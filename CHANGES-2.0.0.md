# Agony Motion 2.0.0 — SPT 5.0.0 / 48982

Source revision of supplied 1.5.1. No new rigidbodies or scripted falls.
- Removed vertical velocity correction and fall-speed coupling to rhythm. Fall speed removed from settings, internal state, rhythm signature and diagnostics.
- Natural fall direction is default (Forward fall chance = 0); no CenterDrop or post-step Tip in this mode. Explicit forward bias remains available.
- Removed spine twist/lean suppression, including during StepPose. Adaptive effort ceiling only for active hip/knee stepping. Increased arm drive.
- Measured cadence takes precedence over fallback cadence; minimum manual step window 0.185 s. Removed fixed delay-based eligibility veto; actual posture still matters.
- Ground contraction no longer depends on roll controller readiness. Removed posture/height veto from ground roll after ground phase is established.
- Follow-up shots no longer require 0.3 s spacing, 1.6 s settling or unequal ammo IDs. Birth-frame exclusion, optional grace and player filter remain. Default grace 0.

- Updated bilingual setting descriptions and logical F12 ordering (requires Configuration Manager support). Existing configuration keys otherwise unchanged.

## Limitations
No .NET SDK or game runtime available in this environment. No compilation or execution performed. Existing tests retained but not executed. Actual gait transfer, joint stability, shot identity (same-frame hits are ignored; delayed duplicate callbacks may stop motion), and ground behavior need in-game verification. Original 1.0.0 source was not included, so ground rhythm is retained from 1.5.1 rather than independently restored from 1.0.0. No port to 5.0.1 attempted. Existing config values may override new defaults: set Forward fall chance to 0 and Follow-up grace to 0.95 seconds manually. No DLL included.
