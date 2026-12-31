// Agony Motion 2.0.0 for SPT 5.0. Modified for Unity 6 and IL2CPP. See NOTICE.
using System;
using System.ComponentModel;
using BepInEx.Unity.IL2CPP;
using BepInEx.Configuration;

namespace AgonyMotion
{
    public sealed partial class Plugin
    {
        internal const float StandardTempo = 1.20f, MaxTempo = 1.40f;
        public enum Language { Русский, English }

        private ConfigEntry<Language> _language;
        internal static ConfigEntry<bool> Active, Diagnostics, StopOnShot, PlayerOnly, HeadReaction;
        internal static ConfigEntry<float> Delay, Duration, Strength, Chance, Twist, ReachChance, BothChance, ForwardChance, ShotGrace, Impact;
        internal static ConfigEntry<float> TurnChance, TurnStrength, CollapseChance, GroundContractions, TumbleChance;
        internal static ConfigEntry<float> StumbleChance, StumbleSpeed, StumbleDuration, Tempo;

        private void BindSettings()
        {
            _language = Config.Bind("Interface", "Language / Язык", Language.Русский,
                "Язык описаний настроек в F12. / Language of setting descriptions in F12.");
            Active = Toggle("Motion", "Enabled", true,
                "Включить движения погибших ботов. На персонажа игрока мод не действует.",
                "Enable post-death movement for AI bots. The player character is unaffected.");
            Chance = Number("Chance", 100f, 0f, 100f,
                "Процент погибших ботов, для которых включаются движения и настройки физики мода.",
                "Percentage of bot deaths that use the mod's movement and physics settings.");
            Delay = Number("Reaction delay", 0f, 0f, 2f,
                "Задержка до начала движений в секундах. Шаги не блокируются фиксированным порогом задержки, но требуют сохранённой опоры.",
                "Seconds before active movement begins. No fixed delay threshold disables steps, but footing must remain available.");
            Duration = Number("Motion time", 8f, 2f, 60f,
                "Общая длительность в секундах, включая шаги, падение и паузы. Применяется при следующей гибели бота.",
                "Total effect duration in seconds, including steps, falling and pauses. Applies to the next bot that dies.");
            Tempo = Number("Motion tempo", StandardTempo, 1f, MaxTempo,
                "Темп реакции, шагов и движений на земле. Выше 1,20 наземный ритм ускоряется сильнее. Не изменяет гравитацию напрямую. Действует со следующей гибели.",
                "Cadence of reactions, steps and ground movements. Ground cadence rises faster above 1.20. Does not directly alter gravity. Applies to subsequent deaths.");
            Strength = Number("Intensity", 1f, 0f, 3.2f,
                "Общая сила и размах движений. Усилие ног при шагах и потеря мышечного тонуса ограничиваются контроллером опоры; максимальное значение не гарантирует максимальное усилие каждого сустава. Ноль отключает эффект.",
                "Overall movement force and range. Leg support and muscle release impose local effort limits; maximum intensity does not guarantee maximum force at every joint. Zero disables the effect.");
            Twist = Number("Body twist", 1f, 0f, 3f,
                "Сила скручивания плеч, таза и корпуса. До 1,5 усиливает сгибание; выше 1,5 усиливает наземные перекаты. При движении скручивание и боковой наклон больше не подавляются прежними коэффициентами. Ноль отключает активные перекаты и развороты на ногах.",
                "Shoulder, hip and torso twist. Up to 1.5 also increases bend; higher values emphasize ground rolls. Moving bodies no longer use the previous twist and lean suppression factors. Zero disables active rolls and standing turns.");
            HeadReaction = Toggle("Motion", "Headshot reaction", true,
                "Короткая реакция плеч и рук при попадании в голову. С места одно колено подгибается раньше другого. Выключи для прежней реакции на попадание в голову.",
                "Short shoulder and arm response to head hits. From rest, one knee folds first. Disable to restore the previous head hit response.");
            Impact = Number("Bullet push", 0f, 0f, 1f,
                "Импульс при смертельном попадании от 0 до 1. На максимуме удар заметнее передаётся корпусу. Ноль отключает толчок, сохраняя обычную реакцию на ранение и шаги.",
                "Fatal hit impulse from 0 to 1. High values transfer more of the impact to the trunk. Zero disables the push while preserving wound reactions and steps.");
            ReachChance = Number("Wound reach chance", 55f, 0f, 100f,
                "Шанс в процентах потянуться рукой к месту смертельного попадания. Исключены голова, шея и спина.",
                "Percentage chance of reaching for the fatal wound. Excludes hits to the head, neck and back.");
            BothChance = Number("Both hands chance", 25f, 0f, 100f,
                "Шанс в процентах задействовать обе руки, если бот тянется к ране на туловище.",
                "Percentage chance of using both hands when reaching for a torso wound.");
            ForwardChance = Number("Forward fall chance", 0f, 0f, 100f,
                "Шанс активного наклона вперёд. 0 — естественное направление без принудительного наклона; 100 — выбор наклона всегда, но итоговая поза зависит от инерции, опоры и столкновений.",
                "Chance of active forward bias. Zero uses natural direction without forced forward tilt; 100 always selects the bias, but momentum, support and collisions determine the final pose.");
            StumbleChance = Number("Stumble chance", 100f, 0f, 100f,
                "Вероятность попытки шага в направлении движения. 0 отключает шаги. При потере опоры бот может упасть сразу.",
                "Chance of attempting steps along the previous direction of travel. Set to 0 to disable steps. A bot can fall immediately if it loses support.");
            StumbleSpeed = Number("Stumble speed", 1f, .4f, 2f,
                "Множитель измеренного темпа шагов перед смертью, если он доступен; иначе используется расчётный темп. Также влияет на длину шага и усилие движения. Опора ограничивает результат.",
                "Scales measured pre-death cadence when available; otherwise a fallback cadence is used. Also affects stride length and drive. Footing limits the result.");
            StumbleDuration = Number("Stumble duration (s)", 0f, 0f, 1.2f,
                "Окно попыток шагов в секундах. 0 — автоматически 0,72–0,86 с; ненулевые значения ниже 0,185 с ограничиваются этим минимумом. Потеря опоры может прервать шаг раньше.",
                "Stepping window in seconds. Zero selects 0.72–0.86 seconds automatically; nonzero values below 0.185 seconds use that minimum. Loss of footing can end steps earlier.");
            TurnChance = Number("Body rotation chance", 40f, 0f, 100f,
                "Шанс разворота во время шагов в процентах. Плечи начинают поворот, таз следует за ними. Нужны опора и включённый Body twist. Ноль оставляет прежнее направление.",
                "Chance of turning during a stumble. Shoulders lead, then the hips follow. Requires footing and Body twist above zero. Set to 0 for straight steps.");
            TurnStrength = Number("Body rotation strength", 1f, 0f, 2f,
                "Размах разворота на ногах. 1 — обычный, 2 задаёт широкие развороты даже при отходе назад, 0 отключает развороты. Фактический угол зависит от скорости, опоры и времени до падения.",
                "Turn range while stepping. 1 is normal, 2 enables broad turns even when retreating, 0 disables turns. Speed, support and time before collapse limit actual rotation.");
            CollapseChance = Number("Leg collapse chance", 30f, 0f, 100f,
                "Шанс подламывания одного опорного колена при шаге. При развороте колено подламывается позже. При смене опоры учитываются сгиб обеих ног и положение корпуса относительно стоп. Если опора потеряна раньше, эффект пропускается. Ноль оставляет прежнюю работу ног.",
                "Chance of one supporting knee buckling. Delayed during turns. Support selection considers knee angles and foot placement relative to the trunk. Skipped if footing is lost before the selected step. Set to 0 to keep the previous knee behaviour.");
            TumbleChance = Number("Tumble chance", 30f, 0f, 100f,
                "Шанс попытки переката через плечи при достаточной инерции. В выбранных случаях допускается перекат назад даже при Forward fall chance 100. Ноль отключает новые перекаты.",
                "Chance to tuck into a tumble when momentum allows. Selected falls may roll backwards even at Forward fall chance 100. Zero disables this extra motion.");
            GroundContractions = Number("Ground contractions", 1f, 0f, 2f,
                "Дополнительные сокращения корпуса, таза и плеч после перехода в наземную фазу. Требуется Body twist выше нуля; эффект не зависит от готовности контроллера переката, но исключается при активном кувырке или отсутствии грудного сегмента. Ноль убирает усиление, не базовые движения.",
                "Extra torso, pelvis and shoulder contractions after the ground phase begins. Requires Body twist above zero; roll-controller readiness is not required, but active tumbling or a missing chest segment prevents the accent. Zero removes the accent, not base movements.");
            StopOnShot = Toggle("Motion", "Stop on follow-up shot", true,
                "Остановить активные движения при отдельном подходящем повторном пулевом попадании. Учитываются фильтр стрелка и Follow-up grace; кадр смерти исключается. Остаточная инерция сохраняется.",
                "Stop active movement on a separate eligible follow-up bullet hit. Shooter filter and Follow-up grace apply; the death frame is excluded. Residual momentum remains.");
            PlayerOnly = Toggle("Motion", "Player shots only", true,
                "Только ваши выстрелы останавливают движения. Выключите, чтобы учитывать также выстрелы ботов.",
                "Only your shots stop movement. Turn off to include shots fired by bots.");
            ShotGrace = Number("Follow-up grace (s)", 0.95f, 0f, 3f,
                "Время с момента создания реакции на смерть, в течение которого повторные попадания игнорируются. Ноль убирает дополнительную задержку; попадания в кадре смерти исключаются.",
                "Time since the death response was created during which follow-up hits are ignored. Zero removes the extra delay; hits in the death frame are excluded.");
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

        private sealed class ConfigurationManagerAttributes
        {
            public int? Order;
        }

        private int _settingOrder = 100;

        private ConfigDescription Describe(string ru, string en, AcceptableValueBase range = null)
        {
            var tooltip = new Tooltip(_language, ru, en);
            return new ConfigDescription(tooltip.Description, range, tooltip, new ConfigurationManagerAttributes { Order = _settingOrder-- });
        }

        private ConfigEntry<bool> Toggle(string section, string name, bool value, string ru, string en)
            => Config.Bind(section, name, value, Describe(ru, en));

        private ConfigEntry<float> Number(string name, float value, float min, float max, string ru, string en)
            => Config.Bind("Motion", name, value, Describe(ru, en, new AcceptableValueRange<float>(min, max)));

        private void LanguageChanged(object sender, EventArgs args)
        {
            if (_updates != null) _updates.RefreshPending = true;
        }
    }

    public sealed class SettingsUpdate : UnityEngine.MonoBehaviour
    {
        public SettingsUpdate(IntPtr ptr) : base(ptr) { }
        internal bool RefreshPending;

        private void Update()
        {
            if ((UnityEngine.Time.frameCount & 255) == 0) LiveGait.Prune();
            if (!RefreshPending) return;
            RefreshPending = false;
            // Rebuild outside the Configuration Manager's current IMGUI event.
            const string managerId = "com.bepis.bepinex.configurationmanager";
            if (!IL2CPPChainloader.Instance.Plugins.TryGetValue(managerId, out var info)) return;
            var manager = info.Instance;
            if (manager == null) return;
            try
            {
                var type = manager.GetType();
                if (type.GetProperty("DisplayingWindow")?.GetValue(manager) is true)
                    type.GetMethod("BuildSettingList", Type.EmptyTypes)?.Invoke(manager, null);
            }
            catch (Exception ex)
            {
                Plugin.Events.LogWarning("Reopen F12 to refresh Agony Motion tooltips. " + ex.GetBaseException().Message);
            }
        }
    }
}
