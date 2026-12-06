---
name: plan-unity-task
description: >
  Breaks an agreed PluginsSandbox change into small ordered steps, each with acceptance criteria
  checked through Unity CLI, and lists every asmdef, scene, prefab, asset and .meta that will
  change. Use after a spec is agreed, when the user asks for a plan or task breakdown, or before
  any change touching several FrozenBox modules, serialized data or package dependencies.
---

# Plan a Unity task

## 1. Разведка (только чтение)

- `git status` — какие незакоммиченные изменения пользователя уже есть в затрагиваемых файлах.
- Найти затрагиваемый код через Rider MCP (`search_symbol`, `search_in_files_by_text`) или поиск.
- Выписать файлы, которые изменятся: asmdef, сцены, префабы, ScriptableObject-ассеты,
  `Resources/*`, `ProjectSettings/*`, `Packages/manifest.json` и `Packages/packages-lock.json`,
  а также `.meta` новых и перемещаемых файлов.
- Определить, меняется ли публичный API или формат сериализации (→ `doubt-check`).

## 2. Шаги

Каждый шаг — тонкий вертикальный срез, после которого проект компилируется и шаг можно
проверить отдельно. Для каждого шага указать:

- **Что меняется** — файлы и ассеты.
- **Критерий приёмки**, проверяемый в Unity, например:
  - компиляция без ошибок и релевантная консоль чистая (через Unity CLI / `unity-validator`);
  - EditMode/PlayMode-тесты (см. `unity-tests`);
  - сценарий в Editor: инспектор рисуется, Undo работает, данные переживают domain reload;
  - компиляция без необязательного пакета, если затронут код под `#if HAS_...`.
- **Зависимости** — какие шаги должны идти раньше.

Сначала шаги без изменения сцен/ассетов (код, тесты), затем шаги с ассетами.
Рискованные или труднообратимые решения пометить для навыка `doubt-check`.

## 3. Согласование и выполнение

- Показать план и дождаться подтверждения, если он меняет архитектуру, публичный API,
  формат данных или пакеты.
- Выполнять по шагу: изменить → проверить критерий → перейти дальше. Не копить
  непроверенные шаги.
- Коммитить только по прямой просьбе пользователя; новые ассеты — вместе с `.meta`.
- В итоге: изменённые файлы, выполненные проверки и то, что не проверено (явно).

## Red flags

- Шаг «переписать систему целиком» без промежуточной проверки.
- Переименование сериализуемого поля или типа без `[FormerlySerializedAs]`/`[MovedFrom]`.
- Критерий приёмки, который нельзя проверить в Unity (только «код выглядит правильно»).
