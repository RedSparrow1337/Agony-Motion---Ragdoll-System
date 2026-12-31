// Agony Motion 2.0.0 for SPT 5.0. Modified for Unity 6 and IL2CPP. See NOTICE.
using System;
using System.Collections.Generic;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using EFT;
using HarmonyLib;
using UnityEngine;

namespace AgonyMotion
{
    // Observe the visible rig only. The game retains ownership of its Animator.
    internal sealed class LiveGait : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(Player), nameof(Player.LateUpdate), Type.EmptyTypes);

        private sealed class Trace
        {
            internal Transform Hip, Left, Right;
            internal Vector3 L, R, Root, LV, RV, Travel;
            internal float At = -1f, Switch, Period;
            internal int Last;
            internal bool Valid;
        }

        // Managed wrappers can change between callbacks. Key by the Unity entity.
        private static readonly Dictionary<ulong, Trace> Tracks = new();
        private static readonly List<ulong> Stale = new();
        internal static void Clear() => Tracks.Clear();

        internal static void Prune()
        {
            float now = Time.time;
            foreach (var pair in Tracks)
            {
                float age = now - pair.Value.At;
                if (age < 0f || age > 2f || pair.Value.Hip == null) Stale.Add(pair.Key);
            }
            foreach (ulong key in Stale) Tracks.Remove(key);
            Stale.Clear();
        }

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

        [PatchPostfix]
        private static void After(Player __instance)
        {
            if (!Plugin.Active.Value || Plugin.StumbleChance.Value <= 0f || __instance == null) return;
            ulong id = __instance.GetEntityId().GetRawData();
            try
            {
                if (!__instance.IsAI || __instance.IsYourPlayer || __instance.HealthController == null ||
                    !__instance.HealthController.IsAlive) return;
                var bones = __instance.PlayerBones;
                var hip = bones?.Pelvis?.Original;
                if (hip == null) return;
                if (!Tracks.TryGetValue(id, out Trace t) || t.Hip != hip)
                {
                    if (bones.LeftThigh1?.Original == null || bones.RightThigh1?.Original == null) return;
                    t = new Trace { Hip = hip };
                    t.Left = Find(Find(bones.LeftThigh1.Original, "calf", 4), "foot", 4);
                    t.Right = Find(Find(bones.RightThigh1.Original, "calf", 4), "foot", 4);
                    Tracks[id] = t;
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
                Tracks.Remove(id);
                if (!_reported) { _reported = true; Plugin.Events.LogError("Leg tracking unavailable: " + ex); }
            }
        }

        internal static void Transfer(Player player, Motion m)
        {
            if (!Tracks.Remove(player.GetEntityId().GetRawData(), out Trace t)) return;
            float age = Time.time - t.At;
            if (!t.Valid || age < 0f || age > .12f || t.Left == null || t.Right == null) return;
            m.InheritStep(t.Left.position, t.Right.position, t.LV, t.RV, t.Travel, t.Period);
        }
    }
}
