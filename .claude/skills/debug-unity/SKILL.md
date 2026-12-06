---
name: debug-unity
description: >
  Systematic debugging for PluginsSandbox bugs: reproduce, localize, reduce, fix, guard. Covers
  FrozenBox editor tooling (custom inspectors, property drawers, UI Toolkit, SerializedProperty,
  Undo, domain reload) and runtime code of the plugins, checked with Unity CLI. Use when something
  is broken, throws, draws wrong, loses data after reload, or the user reports a bug or a console error.
---

# Debug

Не чинить по догадке. Каждый шаг заканчивается фактом из Unity, а не предположением.

## 1. Воспроизвести

- Получить точные шаги, ожидаемое и фактическое поведение, текст ошибки и стек.
- Прочитать консоль Editor через Unity CLI (не очищать её без необходимости).
- Определить, где проявляется:

  | Условие | Проявляется? |
  |---|---|
  | Сразу после правки / после перекомпиляции (domain reload) | |
  | После перезапуска Editor | |
  | В Play Mode / только в Edit Mode | |
  | Undo/Redo, multi-object editing, prefab mode / prefab instance | |
  | В сборке (код под `#if UNITY_EDITOR`, отсутствующие Editor-зависимости) | |
  | Без необязательных пакетов (`HAS_NETCODE_GO`, `HAS_ZLINQ` и т. п.) | |

## 2. Локализовать

Типичные причины по симптому:

- **Данные теряются после reload или перезапуска** — поле не сериализуется (нет
  `[SerializeField]`, тип не `[Serializable]`, свойство вместо поля, интерфейс без
  `[SerializeReference]`); изменение не помечено `EditorUtility.SetDirty`/`serializedObject.ApplyModifiedProperties`;
  кеш в статике не пересобирается после domain reload.
- **Инспектор не обновляется / показывает старое** — нет `serializedObject.Update()`; UI Toolkit
  без `Bind`/`TrackPropertyValue`; кеш `SerializedProperty` пережил изменение массива.
- **Undo не работает или ломает данные** — правка объекта напрямую без `Undo.RecordObject`
  или мимо `SerializedObject`.
- **Ошибка только в сборке** — Runtime-код использует `UnityEditor` вне `#if UNITY_EDITOR`;
  asmdef Editor-сборки не ограничен платформой Editor.
- **Не компилируется без пакета** — код использует тип пакета без `#if HAS_...` и `versionDefines`.
- **`MissingReferenceException`, fake-null** — `?.`/`??` с `UnityEngine.Object`, обращение к
  уничтоженному объекту (см. `unity-correctness`).

Проверку гипотез делать логами или через Rider-диагностику; временные логи потом удалить.

## 3. Сузить

Найти минимальный сценарий и минимальный участок кода. Отделить свою ошибку от поведения
Unity/пакета: при сомнении сверяться с документацией установленной версии, а не с памятью.

## 4. Исправить

- Исправлять причину, а не симптом (не прятать ошибку `if (x == null) return;`).
- Сверить исправление с `unity-correctness`.

## 5. Закрепить

- Повторить всю матрицу из шага 1, а не только исходный сценарий.
- Добавить EditMode-тест, если логику можно проверить без ручных действий (`unity-tests`).
- В ответе: причина, исправление, что проверено в Editor, что не проверено.
