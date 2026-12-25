// Agony Motion, an independent SPT 4.1.6 plugin. See NOTICE and LICENSE.
using System;
using BepInEx;
using BepInEx.Logging;
using EFT;
using EFT.Interactive;
using EFT.Ballistics;
using EFT.AssetsManager;
using HarmonyLib;

namespace AgonyMotion
{
    [BepInPlugin(Id, "Agony Motion", "1.0.0")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        public const string Id = "local.spt.agonymotion";
        internal static ManualLogSource Log;
        private Harmony _patches;

        private void Awake()
        {
            Log = Logger;
            BindSettings();
            _patches = new Harmony(Id);
            try
            {
                _patches.PatchAll(typeof(Plugin).Assembly);
                Log.LogInfo("Agony Motion 1.0.0 ready");
            }
            catch
            {
                _patches.UnpatchSelf();
                throw;
            }
        }

        private void OnDestroy()
        {
            if (_language != null) _language.SettingChanged -= LanguageChanged;
            if (_patches != null) _patches.UnpatchSelf();
        }
    }

    // Only the normal, fresh-bot path. No replacement of OnDead, the hit impulse,
    // a speaker, the original joints or the corpse inventory.
    [HarmonyPatch(typeof(Corpse), nameof(Corpse.TryToCreateRagdoll), new Type[] {typeof(bool)})]
    internal static class NewBody
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void After(Corpse __instance)
        {
            if (!Plugin.Active.Value || Plugin.Strength.Value <= 0f || Plugin.Chance.Value <= 0f ||
                __instance == null || __instance.Ragdoll == null ||
                __instance.Ragdoll._isPhysicsDone ||
                __instance.TryGetComponent(out Motion existing)) return;
            Motion controller = null;
            try
            {
                if (!__instance.TryGetComponent(out Player owner) || !owner.IsAI ||
                    owner.IsYourPlayer) return;
                uint seed = Rhythm.Mix(unchecked((uint)__instance.GetInstanceID() ^
                    (uint)UnityEngine.Time.frameCount * 2654435761u));
                if (!Rhythm.Selected(seed, Plugin.Chance.Value)) return;
                controller = __instance.gameObject.AddComponent<Motion>();
                if (!controller.Begin(__instance, seed, owner.LastDamagedBodyPart)) controller.Finish();
                else LiveGait.Transfer(owner, controller);
            }
            catch (Exception ex)
            {
                if (controller != null) controller.Finish();
                Plugin.Log.LogError("Could not start motion: " + ex);
            }
        }
    }

    // EFT queues its initial impulse after corpse creation, before the next
    // physics step. Read the actual fatal hit, not the most recent effect.
    [HarmonyPatch(typeof(Player), nameof(Player.ApplyCorpseImpulse))]
    internal static class FatalHit
    {
        [HarmonyPostfix]
        private static void After(Player __instance, DamageInfo ___LastDamageInfo, float ____corpseAppliedForce)
        {
            if (Motion.Count == 0 || __instance == null || __instance.LastDamageType != EDamageType.Bullet ||
                ___LastDamageInfo.DamageType != EDamageType.Bullet ||
                !__instance.TryGetComponent(out Motion m) || !m.Holding) return;
            try
            {
                var info = ___LastDamageInfo;
                m.Bullet(info.HitPoint, info.Direction, info.BodyPartColliderType,
                    info.Damage, ____corpseAppliedForce, EFTHardSettings.Instance.HIT_FORCE);
            }
            catch (Exception ex) { Plugin.Log.LogError("Could not read fatal hit: " + ex); }
        }
    }

    // The damage handler may create a corpse synchronously. Snapshot the
    // component before EFT processes the shot, then check it again after.
    // These hooks never suppress ApplyHit or change its result.
    [HarmonyPatch(typeof(BodyPartCollider), nameof(BodyPartCollider.ApplyHit),
        new Type[] {typeof(DamageInfo), typeof(ShotId)})]
    internal static class FollowUp
    {
        private static bool Relevant(DamageInfo info) =>
            Plugin.StopOnShot.Value && info.DamageType == EDamageType.Bullet && info.IsForwardHit;

        private static Motion FindMotion(BodyPartCollider part)
        {
            if (part.Player is Player owner && owner != null && owner.TryGetComponent(out Motion motion))
                return motion;
            return part.GetComponentInParent<Motion>();
        }

        [HarmonyPrefix]
        private static void Before(BodyPartCollider __instance, DamageInfo __0, out Motion __state)
        {
            __state = null;
            if (Motion.Count == 0 || !Relevant(__0) || __instance == null) return;
            __state = FindMotion(__instance);
        }

        [HarmonyPostfix]
        private static void After(BodyPartCollider __instance, DamageInfo __0, ShotId __1, Motion __state)
        {
            if (Motion.Count == 0 || !Relevant(__0)) return;
            if (__state == null)
            {
                if (__instance == null) return;
                var created = FindMotion(__instance);
                if (created != null) created.RememberRound(__1._ammoId);
                return;
            }
            if (!__state.Holding || (Plugin.PlayerOnly.Value && __0.Player?.iPlayer?.IsYourPlayer != true)) return;
            if (!__state.IsLaterRound(__1._ammoId)) return;
            if (Plugin.Diagnostics.Value) Plugin.Log.LogInfo("Motion stopped by follow-up shot");
            __state.StopForShot();
        }
    }

    // Only the rigidbodies registered by a live controller get a sleep veto.
    // Bones can be reparented while the character is being dismantled.
    [HarmonyPatch(typeof(PlayerRigidbodySleepHierarchy), nameof(PlayerRigidbodySleepHierarchy.TryPutToSleep))]
    internal static class Sleep
    {
        [HarmonyPrefix]
        private static bool Before(PlayerRigidbodySleepHierarchy __instance, ref bool __result)
        {
            if (Motion.Count == 0 || __instance == null || __instance.RigidbodySpawner == null ||
                !Motion.KeepAwake(__instance.RigidbodySpawner.Rigidbody)) return true;
            __result = false;
            return false;
        }
    }
}
