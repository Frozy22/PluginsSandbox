---
name: unity-tests
description: >
  How to add and run tests in PluginsSandbox: Unity Test Framework EditMode/PlayMode assemblies
  next to FrozenBox modules, optional standalone .NET checks in a hidden Tests~ folder, testing
  editor code and serialization, UniTask in tests, and what still needs a manual check in the
  Editor. Use when the user asks for tests, TDD or regression checks, or a plan step needs
  automated verification.
---

# Tests in PluginsSandbox

Тестов Unity Test Framework (`com.unity.test-framework` 1.9.0) в проекте пока нет. Все модули
`Assets/Plugins/FrozenBox/*` имеют свои asmdef, поэтому тестовые сборки могут ссылаться на них
напрямую.

## Выбор вида проверки

| Что проверяем | Чем |
|---|---|
| Логика модуля (теги, маски, словари, сериализация данных) | UTF EditMode |
| Editor-код: drawers, `SerializedProperty`-расширения, кеши, настройки | UTF EditMode (Editor-сборка тестов) |
| Жизненный цикл, сцены, корутины/UniTask во времени | UTF PlayMode |
| Чистая логика без Unity API, когда нужна скорость без Editor | .NET-проект в `Tests~` |
| Отрисовка инспектора, UX, Undo руками | Ручная проверка в Editor (явно назвать в отчёте) |

Ни одна автоматическая проверка не заменяет компиляцию в Unity. В отчёте называть вид проверки
прямо («EditMode», «.NET-адаптеры»), не выдавая её за проверку в Editor (правило `AGENTS.md`).

## UTF: EditMode/PlayMode

**Создание сборки.** Создавать через Editor (Assets > Create > Testing > Test Assembly Folder)
по навыку `unity:unity-cli`, а не писать asmdef руками; затем добавить в `references`
тестируемые сборки (например `FrozenBox.TagsSystem`, для Editor-тестов — и `FrozenBox.TagsSystem.Editor`).
Рядом с модулем: `Assets/Plugins/FrozenBox/<Module>/Tests/EditMode/` и `.../Tests/PlayMode/`.
Новые файлы коммитятся вместе с `.meta` (только по просьбе пользователя).

**Ограничение `Assembly-CSharp`.** Сборка с asmdef не может ссылаться на `Assembly-CSharp`,
поэтому код из `Assets/Scripts` (без asmdef) из тестов не виден.

**Правила тестов.**
- `[Test]` по умолчанию; `[UnityTest]` только когда нужно ждать кадры.
- Каждый тест независим: всё созданное (`ScriptableObject.CreateInstance`, GameObject, временные
  ассеты) уничтожать/удалять в `TearDown`. Временные ассеты создавать в отдельной папке и удалять
  через `AssetDatabase.DeleteAsset`.
- Ждать условие (`WaitUntil`), а не фиксированное время.
- Неожиданный `Debug.LogError` проваливает тест; ожидаемые — через `LogAssert.Expect`.
- Сериализацию проверять round-trip: `JsonUtility`/`EditorJsonUtility` или
  `SerializedObject` → изменить → `ApplyModifiedProperties` → прочитать заново.
- UniTask в тестах:
  ```csharp
  [UnityTest]
  public IEnumerator Loads() => UniTask.ToCoroutine(async () =>
  {
      await sut.LoadAsync(CancellationToken.None);
      Assert.IsTrue(sut.IsLoaded);
  });
  ```

**Запуск.** Через Unity CLI в открытом Editor по навыку `unity:unity-cli`
(с `--project-path 'D:\_UNITY\_PROJECTS\PluginsSandbox'` и `--caller plugin --skill unity-cli`),
разбирая результат в JSON, или агентом `unity-validator`. Не запускать второй экземпляр Unity
в batchmode для того же проекта, пока Editor открыт.

## .NET-проверка в `Tests~` (по необходимости)

Папки с `~` в конце Unity не импортирует.
- `*.csproj` (`OutputType=Exe`) подключает production-исходники через
  `<Compile Include="../Runtime/X.cs" Link="X.cs" />` — код не копируется.
- `Adapters.cs` — минимальные заглушки `UnityEngine`-типов; в заголовке явно писать, что
  адаптеры *не* эмулируют.
- `Program.cs` — проверки с понятными сообщениями, ненулевой код выхода при провале.
- Запуск: `dotnet run --project <path>\Tests~\<Name>.csproj`.
- В git только исходники; `bin/`, `obj/`, `.dotnet/` не коммитить. Внимание: `.gitignore`
  игнорирует `*.csproj` — рукописный проект в `Tests~` добавлять через `git add -f` осознанно
  (или добавить исключение `!**/Tests~/*.csproj` в `.gitignore` по согласию пользователя).

## TDD-цикл

1. Тест, падающий по понятной причине.
2. Минимальное изменение, чтобы прошёл.
3. Рефакторинг при зелёных тестах.
4. Компиляция и консоль в Unity; ручная проверка Editor UX, если менялся UI.
