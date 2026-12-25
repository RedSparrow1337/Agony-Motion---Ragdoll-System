using System;
using System.Runtime.CompilerServices;
using EFT;
using HarmonyLib;
using UnityEngine;

namespace AgonyMotion
{
    // Observe the visible rig only. The game retains ownership of its Animator.
    [HarmonyPatch(typeof(Player), nameof(Player.LateUpdate))]
    internal static class LiveGait
    {
        private sealed class Trace
        {
            internal Transform Hip, Left, Right;
            internal Vector3 L, R, Root, LV, RV, Travel;
            internal float At = -1f, Switch, Period;
            internal int Last;
            internal bool Valid;
        }

        private static readonly ConditionalWeakTable<Player, Trace> Tracks = new ConditionalWeakTable<Player, Trace>();
        private static bool _reported;

        private static Transform Find(Transform parent, string part, int depth)
        {
            if (parent == null || depth < 0) return null;
            if (parent.name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var match = Find(parent.GetChild(i), part, depth - 1);
                if (match != null) return match;
            }
            return null;
        }

        [HarmonyPostfix]
        private static void After(Player __instance)
        {
            if (!Plugin.Active.Value || Plugin.Chance.Value <= 0f || Plugin.Strength.Value <= 0f ||
                __instance == null) return;
            try
            {
                if (!__instance.IsAI || __instance.IsYourPlayer || __instance.HealthController == null ||
                    !__instance.HealthController.IsAlive) return;
                var bones = __instance.PlayerBones;
                var hip = bones?.Pelvis?.Original;
                if (hip == null) return;
                if (!Tracks.TryGetValue(__instance, out Trace t) || t.Hip != hip)
                {
                    if (bones.LeftThigh1?.Original == null || bones.RightThigh1?.Original == null) return;
                    t = new Trace { Hip = hip };
                    t.Left = Find(Find(bones.LeftThigh1.Original, "calf", 4), "foot", 4);
                    t.Right = Find(Find(bones.RightThigh1.Original, "calf", 4), "foot", 4);
                    Tracks.Remove(__instance);
                    Tracks.Add(__instance, t);
                }
                if (t.Left == null || t.Right == null) return;
                float now = Time.time, dt = now - t.At;
                if (dt < .009f && dt >= 0f) return;
                Vector3 l = t.Left.position, r = t.Right.position, root = hip.position;
                Vector3 delta = root - t.Root;
                t.Valid = dt >= .009f && dt <= .12f && delta.sqrMagnitude < 1f;
                if (t.Valid)
                {
                    float a = Mathf.Clamp(dt * 26f, .32f, 1f);
                    t.LV = t.LV * (1f-a) + (l - t.L - delta) * (a / dt);
                    t.RV = t.RV * (1f-a) + (r - t.R - delta) * (a / dt);
                    t.Travel = __instance.Velocity;
                    float height = r.y - l.y;
                    int side = height > .035f ? 1 : height < -.035f ? -1 : 0;
                    if (side != 0 && side != t.Last)
                    {
                        float period = now - t.Switch;
                        t.Period = t.Last != 0 && period > .16f && period < .52f ? period : 0f;
                        t.Switch = now;
                        t.Last = side;
                    }
                    if (now - t.Switch > .55f) t.Period = 0f;
                }
                else
                {
                    t.LV = t.RV = Vector3.zero;
                    t.Period = 0f;
                    t.Last = 0;
                }
                t.L = l; t.R = r; t.Root = root; t.At = now;
            }
            catch (Exception ex)
            {
                Tracks.Remove(__instance);
                if (!_reported) { _reported = true; Plugin.Log.LogError("Leg tracking unavailable: " + ex); }
            }
        }

        internal static void Transfer(Player player, Motion m)
        {
            if (!Tracks.TryGetValue(player, out Trace t)) return;
            Tracks.Remove(player);
            float age = Time.time - t.At;
            if (!t.Valid || age < 0f || age > .12f || t.Left == null || t.Right == null) return;
            m.InheritStep(t.Left.position, t.Right.position, t.LV, t.RV, t.Travel, t.Period);
        }
    }
}
