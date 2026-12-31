# Agony Motion 2.0.0 · SPT 5.0.0 · 48982

## Русский

Клиентский мод для одиночной игры. После смерти движущийся бот может по инерции сделать несколько быстрых шагов, потерять равновесие и упасть. На земле возможны повороты корпуса, движение ног и попытка потянуться к ране. Движения зависят от скорости, положения тела и опоры. Мод не меняет поведение живых ботов, урон и баллистику.

Исходники для SPT 5.0.0, клиент 48982. Работа в рейде пока не проверена. После запуска игры в `BepInEx\LogOutput.log` должна появиться строка `Agony Motion 2.0.0 ready (SPT 5.0, 5 patches)`. Она подтверждает регистрацию обработчиков.

### Установка и обновление

1. Закрой игру. Распакуй папку `BepInEx` из установочного архива в корень SPT. При обновлении замени прежнюю DLL.
2. Убедись, что осталась одна копия `BepInEx\plugins\AgonyMotion\AgonyMotion.dll`.
3. Открой **F12 → Agony Motion → Interface → Language / Язык**. Выбери **Русский** или **English**. Наведи курсор на название параметра, чтобы прочитать описание. Если подсказка осталась прежней, закрой и снова открой F12.

Русский выбран по умолчанию. Переключатель меняет язык описаний. Названия настроек остаются на английском. Для переноса настроек из SPT 4.1.6 скопируй только файл конфига мода в новую установку. Прежние значения читаются из `BepInEx\config\local.spt.agonymotion.cfg`. Удалять конфиг при обновлении не нужно.

### Изменения в 2.0.0

- Естественная гравитация, свободнее скручивание корпуса, адаптивное ограничение усилия ног, усиленные приводы рук.
- Приоритет измеренного темпа шагов; задержка больше не блокирует шаги по фиксированному порогу.
- Наземные акценты не требуют готовности контроллера переката. Упрощена обработка добивания.
- Удалён Fall speed. Для старого конфига установи Forward fall chance в 0 и Follow-up grace в 0.95 для новых значений по умолчанию.

### Удар, сокращения корпуса и перекаты

- **Bullet push** (0–1) управляет локальным импульсом и коротким толчком грудной клетки вдоль направления пули. При 0 остаются реакция на ранение и инерция шагов. При 1 толчок максимальный. Учитываются масса кости и направление выстрела. Дополнительный толчок действует только при гибели из вертикального положения и задержке меньше 0,1 с.
- **Ground contractions** (0–2, по умолчанию 1) усиливает сокращения корпуса, таза и плеч в пределах прежнего ритма на земле. Для сравнения с прежними сокращениями поставь 0. Нужен **Body twist** выше нуля.
- **Tumble chance** (0–100%, по умолчанию 30%) даёт шанс переката через плечи вперёд или назад при падении после шагов. Важны реальная скорость, ориентация корпуса и опора. Направление определяется при отпускании опоры. Перекат назад возможен и при **Forward fall chance** 100%. Для прежнего поведения поставь **Tumble chance** на 0. Нужны шаги и **Body twist** выше нуля. Даже при 100% попытка может прерваться из-за столкновения или потери импульса. Переворот на полный круг не гарантирован.

### Настройки разворота и реакции на попадание в голову

В **F12 → Agony Motion → Motion** есть четыре связанные настройки. Изменения плана движения применяются со следующей гибели бота. Оставь прежний файл конфигурации.

- **Body rotation chance** (40%) задаёт шанс разворота при шаге. Для разворотов нужны движение перед попаданием, опора, включённые шаги и **Body twist** выше нуля.
- **Body rotation strength** (1, диапазон 0–2) меняет целевой угол. При 2 и **Body twist** от 1 для движения вперёд и назад со скоростью от 0,5 м/с цель составляет примерно 90–180°. Боковые шаги и медленное движение дают меньший размах. Фактический угол зависит от инерции, опоры и столкновений. Поворот может продолжиться в начале падения.
- **Leg collapse chance** (30%) задаёт независимый шанс подламывания опорной ноги. Если одновременно выбран разворот и запланированы четыре шага, подламывание приходится на третий или четвёртый. При ранней потере опоры бот может упасть раньше.
- **Headshot reaction** (включено) добавляет короткое движение плеч и рук и отключает резкое ослабление мышц при попадании в голову у стоящего или идущего бота. С места колени сгибаются неодинаково, шаги не создаются. Низкая поза может исключить эту реакцию. Для сравнения с прежней реакцией выключи параметр.

Для проверки совместной работы поставь **Body rotation chance** и **Leg collapse chance** на 100%, **Body rotation strength** на 2, **Body twist** от 1 и **Reaction delay** на 0. Для проверки одного разворота поставь **Leg collapse chance** на 0%. Для проверки реакции с места сравни стоящих ботов с включённым и выключенным **Headshot reaction**.

### Настройка

- **Intensity** задаёт силу и размах движений. Для слабых, но частых движений снизь Intensity при высоком Motion tempo. Ноль отключает эффект.
- **Motion tempo** задаёт темп реакции и шагов (без прямого изменения гравитации), а также частоту движений на земле. Значение от 1,00 до 1,40 применяется со следующей гибели бота. Выше 1,20 частота движений на земле растёт быстрее.
- **Body twist** регулирует скручивание корпуса и перекаты. **Motion time** задаёт общую длительность эффекта.
-  Опора, столкновения и поза влияют на видимое движение.
- **Stumble chance** задаёт вероятность попытки шага при движении. При 0% шаги выключены. С места бот не разбегается. При задержке шаги возможны, если сохранилась опора.
- **Stumble speed** масштабирует измеренный темп, при его отсутствии используется расчётный. Начни с 1. **Stumble duration (s)** при 0 даёт автоматическое окно 0,72–0,86 с. Ненулевое окно ограничено минимумом 0,185 с. Обычно бот делает до четырёх попыток. При глубоком развороте возможна пятая.
- **Forward fall chance** задаёт вероятность наклона лицом вперёд. При развороте наклон следует за поворотом таза. Даже при 100% столкновения и перекаты могут изменить итоговую позу.
-  **Stop on follow-up shot** останавливает движения после отдельного повторного попадания.
- **Diagnostics → Log events** включает подробности в `BepInEx\LogOutput.log`. Для обычной игры оставь выключенным.

Используй только один мод, управляющий физикой тел. При совместной установке с Blood and Gore отключи его **Own ragdoll physics**. Для удаления Agony Motion закрой игру и удали папку `BepInEx\plugins\AgonyMotion`.

## English

Client-side mod for single-player SPT. After death, a moving bot can take several quick steps, lose balance and fall. Ground movements include rolling, drawing up the legs and reaching toward a wound. The response depends on momentum, posture and footing. Living bot behaviour, damage and ballistics are unchanged.

For SPT 5.0.0, client build 48982. In-raid behaviour has not been verified. Look for `Agony Motion 2.0.0 ready (SPT 5.0, 5 patches)` in `BepInEx\LogOutput.log` after startup to confirm hook registration.

### Install or update

1. Close the game. Extract the `BepInEx` folder from the installation archive into the SPT root. Replace the previous DLL when updating.
2. Keep a single copy of `BepInEx\plugins\AgonyMotion\AgonyMotion.dll`.
3. Open **F12 → Agony Motion → Interface → Language / Язык**. Select **English** or **Русский**. Hover over a setting name to read its description. If the previous tooltip stays visible, close and reopen F12.

The default description language is Russian. Setting names stay in English. When migrating from 4.1.6, copy just the mod config to `BepInEx\config\local.spt.agonymotion.cfg`. Keep that file when updating.

### Changes in 2.0.0

- Natural gravity, freer torso twist, adaptive leg effort limit and stronger arm drives.
- Measured cadence takes priority; reaction delay no longer imposes a fixed stepping veto.
- Ground accents no longer require roll-controller readiness. Follow-up hit handling is simplified.
- Fall speed removed. For existing configs set Forward fall chance to zero and Follow-up grace to 0.95 seconds to match new defaults.

### Impact, ground contractions and tumbling

- **Bullet push** (0–1) scales the localized hit and one brief chest impulse along the bullet direction. At zero, wound gestures and inherited momentum continue. The extra chest impulse requires an upright fatal hit with less than 0.1 seconds of delay.
- **Ground contractions** (0–2, default 1) accents torso, pelvis and shoulder contractions on the existing ground rhythm. Zero removes the added emphasis. Requires **Body twist** above zero.
- **Tumble chance** (0–100%, default 30%) selects a possible forward or backward tumble at the end of steps. Actual velocity, posture and footing determine eligibility and direction. Backward rolls can override **Forward fall chance** at 100%. Set **Tumble chance** to zero to disable the new pitch response. Requires stepping and **Body twist** above zero. Collisions and loss of momentum can interrupt the attempt. A full revolution is not guaranteed.

### Turning and head hit settings

Use **F12 → Agony Motion → Motion**. Changes to movement plans apply to subsequent bot deaths. Keep the existing configuration file.

- **Body rotation chance** (40%) selects a turn during supported steps. Requires initial movement, enabled steps and **Body twist** above zero.
- **Body rotation strength** (1, range 0–2) controls the target angle. At 2 with **Body twist** of at least 1, forward and backward travel at 0.5 m/s or more targets about 90–180 degrees. Shuffling and slower movement reduce the range. Momentum, contact and obstacles determine the actual angle. Turning can continue during early descent.
- **Leg collapse chance** (30%) independently selects a supporting knee to buckle. A four-step turn schedules this on step three or four. Loss of footing can end the fall earlier.
- **Headshot reaction** (on) adds a short shoulder and arm response and prevents early loss of joint effort for upright head hits. From rest, one knee bends first without creating steps. A low posture or delay of 0.1 s or more skips this response. Disable to compare with the previous response.

To test both effects, use 100% for both chances, **Body rotation strength** 2, **Body twist** at least 1 and **Reaction delay** 0. For turns alone set **Leg collapse chance** to 0%. Compare stationary bots with **Headshot reaction** enabled and disabled.

### Settings

- **Intensity** sets movement force and range. For gentle, frequent movements, lower Intensity and keep Motion tempo high. Zero disables the effect.
- **Motion tempo** sets the speed of the initial reaction and steps (without directly changing gravity), and the frequency of ground movements. The range is 1.00 to 1.40. Changes apply at the next bot death. Ground cadence rises faster above 1.20.
- **Body twist** adjusts torso rotation and rolls. **Motion time** sets total duration.
-  Contact, obstacles and posture affect the resulting movement.
- **Stumble chance** controls the chance to attempt a step while moving. Set to 0% to disable steps. Bots at rest do not start running. Steps remain possible after a delay if footing remains.
- **Stumble speed** scales measured cadence or uses a fallback when unavailable. Start with 1. **Stumble duration (s)** at 0 sets an automatic window of 0.72–0.86 seconds. Nonzero windows have a 0.185-second minimum. A bot can usually attempt four steps, with a possible fifth in deep turns.
- **Forward fall chance** controls the chance of tipping face first. Forward tilt follows the turning hips. Even at 100%, collisions and rolls can change the final pose.
-  **Stop on follow-up shot** stops movement after a separate follow-up hit.
- **Diagnostics → Log events** writes details to `BepInEx\LogOutput.log`. Leave it off during normal play.

Use one ragdoll controller at a time. If using Blood and Gore, turn off its **Own ragdoll physics** option. To uninstall, close the game and remove `BepInEx\plugins\AgonyMotion`.

## License

Apache License 2.0. See `LICENSE` and `NOTICE` for terms and attribution.
