# Agony Motion 1.0.0 · SPT 4.1.6

## Русский

Клиентский мод для одиночной игры. После смерти движущийся бот может по инерции сделать несколько быстрых шагов, потерять равновесие и упасть. На земле возможны повороты корпуса, движение ног и попытка потянуться к ране. Движения зависят от скорости, положения тела и опоры. Мод не меняет поведение живых ботов, урон и баллистику.

### Установка и обновление

1. Закрой игру. Распакуй папку `BepInEx` из установочного архива в корень SPT. При обновлении замени прежнюю DLL.
2. Убедись, что осталась одна копия `BepInEx\plugins\AgonyMotion\AgonyMotion.dll`.
3. Открой **F12 → Agony Motion → Interface → Language / Язык**. Выбери **Русский** или **English**. Наведи курсор на название параметра, чтобы прочитать описание. Если подсказка осталась прежней, закрой и снова открой F12.

Русский выбран по умолчанию. Переключатель меняет язык описаний. Названия настроек остаются на английском. Версия 1.0.0 продолжает тестовую сборку 2.4.4. Прежние значения читаются из `BepInEx\config\local.spt.agonymotion.cfg`. Удалять конфиг при обновлении не нужно.

### Настройка

- **Stumble chance** задаёт вероятность попытки шага при движении. При 0% шаги выключены. С места бот не разбегается. Для шагов оставь **Reaction delay** равной 0.
- **Stumble speed** управляет темпом. Начни с 1. **Stumble duration (s)** при 0 даёт автоматическое окно 0,72–0,86 с. Бот может сделать до четырёх попыток и упасть раньше, если потеряет опору.
- **Forward fall chance** задаёт вероятность наклона лицом вперёд. Ноги продолжают движение по инерции. Даже при 100% столкновения и перекаты могут изменить итоговую позу.
- **Fall speed** меняет скорость падения после шагов. **Intensity** и **Body twist** регулируют активность и повороты на земле. **Stop on follow-up shot** останавливает движения после отдельного повторного попадания.
- **Diagnostics → Log events** включает подробности в `BepInEx\LogOutput.log`. Для обычной игры оставь выключенным.

Используй только один мод, управляющий физикой тел. При совместной установке с Blood and Gore отключи его **Own ragdoll physics**. Для удаления Agony Motion закрой игру и удали папку `BepInEx\plugins\AgonyMotion`.

## English

Client-side mod for single-player SPT. After death, a moving bot can take several quick steps, lose balance and fall. Ground movements include rolling, drawing up the legs and reaching toward a wound. The response depends on momentum, posture and footing. Living bot behaviour, damage and ballistics are unchanged.

### Install or update

1. Close the game. Extract the `BepInEx` folder from the installation archive into the SPT root. Replace the previous DLL when updating.
2. Keep a single copy of `BepInEx\plugins\AgonyMotion\AgonyMotion.dll`.
3. Open **F12 → Agony Motion → Interface → Language / Язык**. Select **English** or **Русский**. Hover over a setting name to read its description. If the previous tooltip stays visible, close and reopen F12.

The default description language is Russian. Setting names stay in English. Release 1.0.0 follows development build 2.4.4 and keeps existing values in `BepInEx\config\local.spt.agonymotion.cfg`. Keep that file when updating.

### Settings

- **Stumble chance** controls the chance to attempt a step while moving. Set to 0% to disable steps. Bots at rest do not start running. Keep **Reaction delay** at 0 to allow steps.
- **Stumble speed** controls cadence. Start with 1. **Stumble duration (s)** at 0 sets an automatic window of 0.72–0.86 seconds. A bot can attempt up to four steps and may fall earlier if it loses footing.
- **Forward fall chance** controls the chance of tipping face first. The feet follow the original motion. Even at 100%, collisions and rolls can change the final pose.
- **Fall speed** controls the descent after steps. **Intensity** and **Body twist** adjust movement and turning on the ground. **Stop on follow-up shot** stops movement after a separate follow-up hit.
- **Diagnostics → Log events** writes details to `BepInEx\LogOutput.log`. Leave it off during normal play.

Use one ragdoll controller at a time. If using Blood and Gore, turn off its **Own ragdoll physics** option. To uninstall, close the game and remove `BepInEx\plugins\AgonyMotion`.

## License

Apache License 2.0. See `LICENSE` and `NOTICE` for terms and attribution.
