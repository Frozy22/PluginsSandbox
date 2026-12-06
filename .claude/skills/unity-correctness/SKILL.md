---
name: unity-correctness
description: >
  Correctness traps for PluginsSandbox C# code: Unity fake-null and deferred Destroy, Awake /
  OnEnable / Start order, static cleanup with [AutoStaticsCleanup] and domain reload, Editor code
  (SerializedObject, Undo, SetDirty, UI Toolkit binding, InitializeOnLoad), serialization and
  compatibility of plugin data, asmdef and optional package defines, UniTask cancellation. Use when
  writing or reviewing MonoBehaviour, ScriptableObject, editor tooling or async code, or diagnosing
  MissingReferenceException, lost data, leaks or duplicated handlers.
---

# Unity correctness (PluginsSandbox stack)

Стек: Unity 6.6, UniTask (не `Awaitable`), ZLinq, VContainer (подключён, но плагины от него не
зависят). Формат: правило → почему → как правильно. Версии API при сомнении сверять с
установленными пакетами, а не с памятью.

## Объекты Unity

**Fake-null.** Уничтоженный `UnityEngine.Object` равен `null` только через перегруженный `==`.
`?.`, `??`, `is null`, `is not null` и pattern matching (`obj is T t`) это обходят.
Nullable-аннотации C# (`T?`, `null!`) тоже ничего не знают о fake-null.
```csharp
if (_target != null) _target.Hit();     // верно
_target?.Hit();                          // неверно для UnityEngine.Object
```

**Destroy отложен.** `Destroy(obj)` уничтожает объект в конце текущего кадра; до этого ссылка
жива и `obj != null` всё ещё `true`. Сразу убирать объект из своих коллекций/реестров.
`DestroyImmediate` — только в Editor-коде.

**Порядок инициализации.**
- `Awake` вызывается, если активен *GameObject*, даже при выключенном компоненте.
- Порядок одного и того же колбэка между разными скриптами не определён: в `Awake` —
  только своя инициализация, перекрёстные ссылки — в `Start` или явный порядок
  (`[DefaultExecutionOrder]`).
- Подписки на события: пара `OnEnable`/`OnDisable`, а не `Start`/`OnDestroy`.
- `ScriptableObject.OnEnable` вызывается и при загрузке ассета в Editor, и после domain reload —
  не класть туда тяжёлую работу и побочные эффекты.

**Поиск объектов.** `FindObjectOfType`/`FindFirstObjectByType` устарели; при необходимости
`FindAnyObjectByType`/`FindObjectsByType`, и никогда в покадровом коде.

## Статика и domain reload

- Очистка статического состояния — атрибут `[AutoStaticsCleanup]` на поле/событии/свойстве
  или классе (тип должен быть `partial`). Не писать ручной сброс в
  `RuntimeInitializeOnLoadMethod(SubsystemRegistration)` — в `.editorconfig` отключён `UDR0001`
  именно ради этого правила.
- Статические кеши в Editor-коде (реестры тегов, кеши типов) должны пересобираться после
  domain reload и при изменении/удалении ассетов (`AssetPostprocessor`, `[InitializeOnLoad]`).
- `[InitializeOnLoad]`/`[InitializeOnLoadMethod]` выполняются при каждом reload: только дешёвая
  работа, загрузку ассетов откладывать (`EditorApplication.delayCall`), т. к. AssetDatabase может
  быть ещё не готова.

## Editor-код

- Правка через `SerializedObject`: `serializedObject.Update()` → изменения →
  `ApplyModifiedProperties()`. Это даёт Undo, prefab overrides и multi-object editing.
- Прямая правка объекта: `Undo.RecordObject(obj, "...")` до изменения, затем
  `EditorUtility.SetDirty(obj)` (для ассетов) / `PrefabUtility.RecordPrefabInstancePropertyModifications`.
- `SerializedProperty` инвалидируется при изменении структуры массива — не кешировать между
  кадрами без `Update()`; итерацию копировать (`property.Copy()`).
- UI Toolkit: привязка через `BindProperty`/`Bind`, реакция — `TrackPropertyValue`/
  `RegisterValueChangedCallback`; отписки в `DetachFromPanelEvent`.
- `PropertyDrawer` один на все элементы массива: не хранить в нём состояние конкретного элемента
  в полях без ключа по `propertyPath`.
- Тексты меню, окон, подсказок, ошибок — на английском.

## Сериализация и совместимость плагинов

- Сериализуются public-поля и `[SerializeField]` private-поля поддерживаемых типов; свойства — нет
  (кроме `[field: SerializeField]`). Интерфейсы/абстрактные — только `[SerializeReference]`.
- Переименование поля → `[FormerlySerializedAs("old")]`; перенос/переименование типа под
  `[SerializeReference]` → `[MovedFrom]`. Иначе данные пользователей плагина тихо теряются.
- `ISerializationCallbackReceiver`: в `OnBeforeSerialize`/`OnAfterDeserialize` нельзя вызывать
  Unity API (идёт вне главного потока / во время загрузки).

## Сборки и необязательные пакеты

- Runtime asmdef не ссылается на Editor-сборки; `UnityEditor` в Runtime-коде — только под
  `#if UNITY_EDITOR`.
- Код с необязательным пакетом — под `#if HAS_...`, define задаётся `versionDefines` в asmdef
  (см. `HAS_NETCODE_GO`, `HAS_ZLINQ` в TagsSystem). Модуль должен компилироваться без пакета.

## UniTask

- Fire-and-forget: `async UniTaskVoid Foo()` + `Foo().Forget()`. Не `async void`
  и не `async Task` в игровом коде.
- Всегда передавать токен: в компонентах — `destroyCancellationToken`; в обычных C#-классах —
  токен владельца или собственный `CancellationTokenSource`, отменяемый в `Dispose`.
- Отмена приходит как `OperationCanceledException` — это не ошибка; не логировать её как ошибку.
- `UniTask` можно `await` только один раз. Для повторного ожидания — `.Preserve()`.
- После `UniTask.SwitchToThreadPool()` нельзя трогать Unity API до `UniTask.SwitchToMainThread()`.

## Правила проекта в коде

- ID шейдеров/материалов — `Shader.PropertyToID`, аниматора — `Animator.StringToHash`,
  в `private static readonly int ...Id`.
- Без аллокаций в покадровом коде (LINQ → ZLinq или циклы, без замыканий в `Update`).
- Тексты для пользователя — на английском.
