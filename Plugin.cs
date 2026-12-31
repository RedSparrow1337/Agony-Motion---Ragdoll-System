// Agony Motion 2.0.0 for SPT 5.0. See NOTICE and LICENSE.
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using EFT;
using EFT.Interactive;
using EFT.Ballistics;
using EFT.AssetsManager;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace AgonyMotion
{
    [BepInPlugin(Id, "Agony Motion", "2.0.0")]
    [BepInDependency("com.sptushonka.core")]
    public sealed partial class Plugin : BasePlugin
    {
        public const string Id = "local.spt.agonymotion";
        internal static ManualLogSource Events;
        private PatchManager _patches;
        private SettingsUpdate _updates;

        public override void Load()
        {
            Events = Log;
            BindSettings();
            ClassInjector.RegisterTypeInIl2Cpp<BodyDriver>();
            _updates = AddComponent<SettingsUpdate>();
            var hooks = new ModulePatch[] { new LiveGait(), new FatalHit(), new FollowUp(), new Sleep(), new NewBody() };
            _patches = new PatchManager(this, false);
            try
            {
                foreach (var hook in hooks) _patches.AddPatch(hook);
                _patches.EnablePatches();
                foreach (var hook in hooks)
                    if (!hook.IsActive) throw new InvalidOperationException("Inactive patch " + hook.GetType().Name);
                Log.LogInfo("Agony Motion 2.0.0 ready (SPT 5.0, 5 patches)");
            }
            catch
            {
                Unload();
                throw;
            }
        }

        public override bool Unload()
        {
            if (_language != null) _language.SettingChanged -= LanguageChanged;
            _patches?.DisablePatches();
            _patches = null;
            if (_updates != null) UnityEngine.Object.Destroy(_updates);
            LiveGait.Clear();
            Motion.StopAll();
            return true;
        }
    }

    // Only Unity event methods cross the IL2CPP boundary. Motion itself owns
    // ordinary managed state, including the joint arrays and gait plan.
    public sealed class BodyDriver : MonoBehaviour
    {
        public BodyDriver(IntPtr ptr) : base(ptr) { }
        internal Motion Controller;
        private void FixedUpdate()
        {
            try { Controller?.Tick(); }
            catch (Exception ex)
            {
                Plugin.Events.LogError("Body update failed: " + ex);
                Controller?.Finish();
            }
        }
        private void OnDisable() => Controller?.Finish();
        private void OnDestroy() => Controller?.Finish();
    }

    // Only the normal, fresh-bot path. No replacement of OnDead, the hit impulse,
    // a speaker, the original joints or the corpse inventory.
    internal sealed class NewBody : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(Corpse), nameof(Corpse.TryToCreateRagdoll), new[] { typeof(bool) });

        [PatchPostfix, HarmonyPriority(Priority.Last)]
        private static void After(Corpse __instance)
        {
            if (!Plugin.Active.Value || Plugin.Strength.Value <= 0f || Plugin.Chance.Value <= 0f ||
                __instance == null || __instance.Ragdoll == null ||
                __instance.Ragdoll._isPhysicsDone ||
                __instance.GetComponent<BodyDriver>() != null) return;
            Motion controller = null;
            try
            {
                var owner = __instance.GetComponent<Player>();
                if (owner == null || !owner.IsAI || owner.IsYourPlayer) return;
                uint seed = Rhythm.Mix(unchecked((uint)__instance.GetEntityId().GetHashCode() ^
                    (uint)UnityEngine.Time.frameCount * 2654435761u));
                if (!Rhythm.Selected(seed, Plugin.Chance.Value)) return;
                var host = __instance.gameObject.AddComponent<BodyDriver>();
                controller = new Motion(host);
                host.Controller = controller;
                if (!controller.Begin(__instance, seed, owner.LastDamagedBodyPart)) controller.Finish();
                else LiveGait.Transfer(owner, controller);
            }
            catch (Exception ex)
            {
                if (controller != null) controller.Finish();
                Plugin.Events.LogError("Could not start motion: " + ex);
            }
        }
    }

    // EFT queues its initial impulse after corpse creation, before the next
    // physics step. Read the actual fatal hit, not the most recent effect.
    internal sealed class FatalHit : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(Player), nameof(Player.ApplyCorpseImpulse), Type.EmptyTypes);

        [PatchPostfix]
        private static void After(Player __instance)
        {
            if (Motion.Count == 0 || __instance == null || __instance.LastDamageType != EDamageType.Bullet ||
                __instance.GetComponent<BodyDriver>()?.Controller is not Motion m || !m.Holding) return;
            try
            {
                var info = __instance.LastDamageInfo;
                if (info == null || info.DamageType != EDamageType.Bullet) return;
                m.Bullet(info.HitPoint, info.Direction, info.BodyPartColliderType,
                    info.Damage, __instance._corpseAppliedForce, EFTHardSettings.Instance.HIT_FORCE);
            }
            catch (Exception ex) { Plugin.Events.LogError("Could not read fatal hit: " + ex); }
        }
    }

    // The damage handler may create a corpse synchronously. Snapshot the
    // component before EFT processes the shot, then check it again after.
    // These hooks never suppress ApplyHit or change its result.
    internal sealed class FollowUp : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(BodyPartCollider), nameof(BodyPartCollider.ApplyHit), new[] { typeof(DamageInfo), typeof(ShotId) });

        private static bool Relevant(DamageInfo info) =>
            Plugin.StopOnShot.Value && info != null && info.DamageType == EDamageType.Bullet && info.IsForwardHit;

        private static Motion FindMotion(BodyPartCollider part)
        {
            if (part.Player is Player owner && owner != null && owner.GetComponent<BodyDriver>()?.Controller is Motion motion)
                return motion;
            return part.GetComponentInParent<BodyDriver>()?.Controller;
        }

        [PatchPrefix]
        private static void Before(BodyPartCollider __instance, DamageInfo __0, out Motion __state)
        {
            __state = null;
            if (Motion.Count == 0 || !Relevant(__0) || __instance == null) return;
            __state = FindMotion(__instance);
        }

        [PatchPostfix]
        private static void After(BodyPartCollider __instance, DamageInfo __0, ShotId __1, Motion __state)
        {
            if (Motion.Count == 0 || !Relevant(__0)) return;
            if (__state == null)
            {
                if (__instance == null) return;
                var created = FindMotion(__instance);
                if (created != null) created.RememberRound(__1?._ammoId);
                return;
            }
            if (!__state.Holding || (Plugin.PlayerOnly.Value && __0.Player?.iPlayer?.IsYourPlayer != true)) return;
            if (!__state.IsLaterRound(__1?._ammoId)) return;
            if (Plugin.Diagnostics.Value) Plugin.Events.LogInfo("Motion stopped by follow-up shot");
            __state.StopForShot();
        }
    }

    // Only the rigidbodies registered by a live controller get a sleep veto.
    // Bones can be reparented while the character is being dismantled.
    internal sealed class Sleep : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(PlayerRigidbodySleepHierarchy), nameof(PlayerRigidbodySleepHierarchy.TryPutToSleep), Type.EmptyTypes);

        [PatchPrefix]
        private static bool Before(PlayerRigidbodySleepHierarchy __instance, ref bool __result)
        {
            if (Motion.Count == 0 || __instance == null || __instance.RigidbodySpawner == null ||
                !Motion.KeepAwake(__instance.RigidbodySpawner.Rigidbody)) return true;
            __result = false;
            return false;
        }
    }
}
