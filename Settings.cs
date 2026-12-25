using System;
using System.Collections;
using System.ComponentModel;
using BepInEx.Bootstrap;
using BepInEx.Configuration;

namespace AgonyMotion
{
    public sealed partial class Plugin
    {
        public enum Language { Русский, English }

        private ConfigEntry<Language> _language;
        internal static ConfigEntry<bool> Active, Diagnostics, StopOnShot, PlayerOnly;
        internal static ConfigEntry<float> Delay, Duration, Strength, Chance, Twist, ReachChance, BothChance, ForwardChance, ShotGrace, Impact;
        internal static ConfigEntry<float> StumbleChance, StumbleSpeed, StumbleDuration, FallSpeed;

        private void BindSettings()
        {
            _language = Config.Bind("Interface", "Language / Язык", Language.Русский,
                "Язык описаний настроек в F12. / Language of setting descriptions in F12.");
            Active = Toggle("Motion", "Enabled", true,
                "Включить движения погибших ботов. На персонажа игрока мод не действует.",
                "Enable post-death movement for AI bots. The player character is unaffected.");
            Delay = Number("Reaction delay", 0f, 0f, 2f,
                "Задержка до первого движения в секундах. Для шагов оставьте 0. При задержке от 0,1 с шаги пропускаются.",
                "Seconds before movement begins. Leave at 0 for stumbling steps. Delays of 0.1 seconds or more skip steps.");
            Duration = Number("Motion time", 8f, 2f, 60f,
                "Общая длительность в секундах, включая шаги, падение и паузы. Применяется при следующей гибели бота.",
                "Total effect duration in seconds, including steps, falling and pauses. Applies to the next bot that dies.");
            Strength = Number("Intensity", 1f, 0f, 3.2f,
                "Темп, размах и усилие движений на земле. 1 — спокойные, 2 — активные, 3 — резкие и частые. Не задаёт скорость шагов, падения или силу пули. Ноль отключает эффект.",
                "Pace, range and strength of movements on the ground. 1 is calm, 2 is active and 3 is forceful. Set to 0 to disable the effect.");
            Twist = Number("Body twist", 1f, 0f, 3f,
                "Сила поворота плеч и таза. До 1,5 усиливает также изгиб корпуса, от 1,5 до 3 добавляет усилие и размах переката на земле. Ноль отключает активные перекаты.",
                "Shoulder and hip rotation. Up to 1.5 also increases torso bend. Higher values increase rolling effort and range on the ground. Set to 0 to disable active rolls.");
            Chance = Number("Chance", 100f, 0f, 100f,
                "Процент погибших ботов, для которых включаются движения и настройки физики мода.",
                "Percentage of bot deaths that use the mod's movement and physics settings.");
            StopOnShot = Toggle("Motion", "Stop on follow-up shot", true,
                "Остановить активные движения после отдельного попадания в тело. Обычная физика продолжает работать.",
                "Stop active movement when a separate shot hits the body. Normal physics continues.");
            PlayerOnly = Toggle("Motion", "Player shots only", true,
                "Только ваши выстрелы останавливают движения. Выключите, чтобы учитывать также выстрелы ботов.",
                "Only your shots stop movement. Turn off to include shots fired by bots.");
            ShotGrace = Number("Follow-up grace (s)", .95f, .25f, 3f,
                "Сколько секунд с начала эффекта игнорировать повторные попадания. Продолжение непрерывной очереди тоже игнорируется.",
                "Seconds after the effect starts during which additional hits are ignored. Hits from a continuous burst are also ignored.");
            ReachChance = Number("Wound reach chance", 55f, 0f, 100f,
                "Шанс в процентах потянуться рукой к месту смертельного попадания. Исключены голова, шея и спина.",
                "Percentage chance of reaching for the fatal wound. Excludes hits to the head, neck and back.");
            BothChance = Number("Both hands chance", 25f, 0f, 100f,
                "Шанс в процентах задействовать обе руки, если бот тянется к ране на туловище.",
                "Percentage chance of using both hands when reaching for a torso wound.");
            ForwardChance = Number("Forward fall chance", 100f, 0f, 100f,
                "Вероятность наклона корпуса лицом вперёд после смерти, с места и в движении. При 100 мод направляет падение вперёд даже при отходе назад. При 0 действует обычная инерция. Шаги продолжаются по ходу движения. Столкновения и перевороты могут изменить итоговую позу.",
                "Chance of pitching forward from a standstill or while moving. At 100% the torso tips forward even when backing up. At 0% momentum determines the fall. Feet follow the original motion. Collisions and rolls can change the final pose.");
            StumbleChance = Number("Stumble chance", 100f, 0f, 100f,
                "Вероятность попытки шага в направлении движения. 0 отключает шаги. При потере опоры бот может упасть сразу.",
                "Chance of attempting steps along the previous direction of travel. Set to 0 to disable steps. A bot can fall immediately if it loses support.");
            StumbleSpeed = Number("Stumble speed", 1f, .4f, 2f,
                "Темп быстрых шагов после смерти. При 1 расчётное время переноса около 0,21 с, при 2 около 0,19 с. Реальный темп зависит от опоры и движения ног.",
                "Pace of stumbling after death. At 1, a step is planned for roughly 0.21 seconds. At 2, about 0.19 seconds. Actual timing depends on footing and leg movement.");
            StumbleDuration = Number("Stumble duration (s)", 0f, 0f, 1.2f,
                "Максимальное время попыток удержаться на ногах в секундах. 0 — автоматическое окно 0,72–0,86 с. После смерти движущегося бота возможны до четырёх попыток, пока сохраняются инерция и опора. Падение может начаться в середине шага, даже при 1,2 с.",
                "Maximum time for steps in seconds. 0 selects 0.72 to 0.86 seconds automatically. A moving bot can attempt up to four steps and may fall earlier if support or momentum is lost.");
            FallSpeed = Number("Fall speed", 1f, .4f, 2f,
                "Скорость падения после шагов или сразу при их отсутствии. Ниже 1 — медленнее, выше 1 — быстрее. На пробежку и движения на земле не влияет.",
                "Falling speed after steps or immediately if no steps occur. Below 1 slows the fall, above 1 speeds it up. Does not affect steps or movement on the ground.");
            Impact = Number("Bullet push", 0f, 0f, 1f,
                "Сила короткого импульса в месте смертельного попадания. 0 отключает импульс, 1 даёт максимум с ограничением по массе кости. Действует и для дробовиков. Направление шагов задаёт движение бота.",
                "Brief force at the fatal bullet impact, including shotgun pellets. 0 disables the impulse. 1 applies the maximum allowed by bone mass. The bot's movement determines step direction.");
            Diagnostics = Toggle("Diagnostics", "Log events", false,
                "Записывать начало и конец движения, постановку ног и параметры падения в журнал BepInEx. Для обычной игры оставьте выключенным.",
                "Write motion events, foot placements and fall information to the BepInEx log. Leave off for normal play.");
            _language.SettingChanged += LanguageChanged;
        }

        // Configuration Manager reads DescriptionAttribute when creating its UI.
        // Leave section names, keys, ranges and stored values intact.
        private sealed class Tooltip : DescriptionAttribute
        {
            private readonly ConfigEntry<Language> _language;
            private readonly string _ru, _en;

            internal Tooltip(ConfigEntry<Language> language, string ru, string en)
            {
                _language = language;
                _ru = ru;
                _en = en;
            }

            public override string Description => _language.Value == Language.English ? _en : _ru;
        }

        private ConfigDescription Describe(string ru, string en, AcceptableValueBase range = null)
        {
            var tooltip = new Tooltip(_language, ru, en);
            return new ConfigDescription(tooltip.Description, range, tooltip);
        }

        private ConfigEntry<bool> Toggle(string section, string name, bool value, string ru, string en)
            => Config.Bind(section, name, value, Describe(ru, en));

        private ConfigEntry<float> Number(string name, float value, float min, float max, string ru, string en)
            => Config.Bind("Motion", name, value, Describe(ru, en, new AcceptableValueRange<float>(min, max)));

        private void LanguageChanged(object sender, EventArgs args)
        {
            if (isActiveAndEnabled) StartCoroutine(RefreshDescriptions());
        }

        private IEnumerator RefreshDescriptions()
        {
            // Defer until IMGUI has finished drawing the old list. The public
            // refresh API is optional. Reopening F12 also rebuilds the list.
            yield return null;
            const string managerId = "com.bepis.bepinex.configurationmanager";
            if (!Chainloader.PluginInfos.TryGetValue(managerId, out var info)) yield break;
            var manager = info.Instance;
            if (manager == null) yield break;
            try
            {
                var type = manager.GetType();
                if (type.GetProperty("DisplayingWindow")?.GetValue(manager) is true)
                    type.GetMethod("BuildSettingList", Type.EmptyTypes)?.Invoke(manager, null);
            }
            catch (Exception ex)
            {
                Log.LogWarning("Reopen F12 to refresh Agony Motion tooltips. " + ex.GetBaseException().Message);
            }
        }
    }
}
