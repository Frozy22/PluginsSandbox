# Сканирование

Пакетное обнаружение целей: попадание опорной точки цели в объёмы сканера (Burst Job)
и, при необходимости, лучи до точек видимости (`RaycastCommand`). Скрытность и выбор
цели AI строятся поверх модуля в коде игры (в IsleSurvival — `Assets/Scripts/Stealth`).

## Сборки

- `FrozenBox.Scanning` (`Runtime/`), namespace `FrozenBox.Scanning`. Ссылки: `FrozenBox.Trackers`,
  `FrozenBox.PhysicsTools`, `FrozenBox.TagsSystem`, `FrozenBox.Utils`, SerializeReferenceDropdown,
  Burst, Collections (обязательные). Netcode for GameObjects необязателен (`HAS_NETCODE_GO`, см. «Сеть»).
- `FrozenBox.Scanning.Editor` (`Editor/`) — проверка модуля и `ScanValidationFixture` для проверок игры.
- Типы перенесены из `Assembly-CSharp` IsleSurvival: у сериализуемых типов и у `Scanner` стоит
  `[MovedFrom]` со старой сборкой. Аргументы generic-типов (`BlackboardVariable<Scanner>` в Behavior
  Graph) через `[MovedFrom]` не разрешаются — такие строки в ассетах нужно переписать на сборку
  `FrozenBox.Scanning`.

## Компоненты

- **`ScanCategory`** (`Create > FrozenBox > Scanning > Category`): `Tag` (`TagReference`, в коде `TagHandle`) —
  идентичность категории, без валидного тега сканер не работает. `Interval` — период в
  игровом времени (0 — каждый кадр), сканеры одной категории разнесены по кадрам; при
  `Time.timeScale = 0` сканирование стоит. `Require Raycasts`, `Obstacles`, `Hit Triggers` —
  проверка лучами и её фильтры.
- **`Scanner`** — категория, маска слоёв целей, `Origin Tracker`, необязательный
  `Ray Origin Tracker` (иначе Origin) и один или несколько `Shapes`. Трекеры —
  `ITrackerWrapper` через `[SerializeReference, SerializeReferenceDropdown]`; без Origin
  используется трансформ сканера. На объекте может быть несколько сканеров.
- **`ScanTarget`** — `Categories` (`FlagsReference`, в коде `FlagsHandle`): категории, которыми цель обнаруживается;
  тег из другого `TagsSource` не совпадает даже при том же имени. `Anchor Tracker` —
  опорная точка (иначе трансформ). `Trackers` + `Required Visible Trackers` — точки и
  порог для категорий с лучами; если точек меньше порога, такая категория цель не видит
  (предупреждение в консоли). `Modifiers` — цепочка множителей дальности (ниже).
  `SetTrackers(IEnumerable<ITracker>)` задаёт дополнительный runtime-список точек.
- Результаты: `VisibleTargets`, `IsVisible(target)`, события `TargetEntered`,
  `TargetExited`, `ScanCompleted` (и при пустом результате). Обновляются на тике сканера.
  Отключение, удаление и потеря сетевой доступности цели убирают её из результатов.
- `ScanSystem` создаётся автоматически и живёт между сценами (можно разместить вручную,
  корень уходит в DontDestroyOnLoad; при уничтожении создаётся замена).
- `ScanSystem.ScanNow(category)` / `scanner.ScanNow()` — немедленный пересчёт со свежими
  множителями, работает и на паузе; вызовы из событий сканирования игнорируются.
- Для логики поверх сканера (сенсоры, узлы AI): `Scanner.CanScan` (разрешение и валидные трекеры),
  `TryGetOrigin`, `Shapes`, `EnvironmentRangeMultiplier`; `ScanTarget.Available` (сканируема и якорь
  валиден), `TryGetAnchor`, `TryGetRangeMultiplier(category | tag, out multiplier)` — цепочка
  модификаторов, `false` — канал выключен.
- Множитель окружения: компонент с `IScanRangeModifierSource` на объекте NetworkManager
  (в IsleSurvival — `WeatherState`). Заспавненный сканер берёт `ScannerMultiplier(category)` один раз
  на батч и умножает на него свои формы. Без источника и без Netcode множитель 1.

## Шейпы

`SphereScanShape`, `CapsuleScanShape` (`PhysicsTools.CapsuleShape`), `BoxScanShape`
(поворот трекера), `ConeScanShape` (дальность и полный угол 0–180° вдоль +Z трекера).

- Формы объединяются через OR; цель попадает в результат один раз.
- Проверяется положение опорной точки, а не пересечение коллайдера или sweep.
- Позицию и поворот задают трекеры: у формы свой Origin Tracker или Origin сканера.
  Невалидный трекер формы пропускает форму; невалидный трекер сканера останавливает
  сканирование и очищает результат. Offset/EulerAngles в формах нет — смещения задаются
  трекером (например `NetworkTrackerWithLocalOffset`). Размеры — в мировых единицах.
- Новая форма: `ScanShape.Snapshot` + вариант в `ScanShapeSnapshot.Contains`;
  в Job нельзя обращаться к `UnityEngine.Object`.

## Модификаторы целей

`ScanTarget > Modifiers` — массив `IScanTargetModifier[]` (`SerializeReferenceDropdown`).

- Цепочка начинается с 1 и идёт по убыванию `Priority`, при равенстве — порядок массива.
- `TryGetRangeModifier` возвращает `false`, если модификатор не относится к категории
  (результат игнорируется); при `true` множитель перемножается, `canBreakSequence`
  завершает цепочку. Ноль, отрицательное, нечисловое значение или переполнение
  выключают канал. Источник, который должен выключить канал при недоступности,
  возвращает `true` с множителем 0.
- `ScanTargetModifier` — база для одной категории (`Category`, `Priority`, `Can Break Sequence`).
- Цепочка читается на основном потоке перед Job, не чаще раза в Interval категории на цель
  (`ScanNow` берёт свежее значение). Множитель масштабирует форму относительно её origin;
  угол конуса не меняется.

## Обработка

В `LateUpdate` сканеры, чей слот наступил, группируются по категориям. Для категории
строится пространственная сетка целей с уровнями по множителю дальности, Job проверяет
только кандидатов из сетки, затем один `RaycastCommand.ScheduleBatch` категории.
Оба этапа завершаются до публикации результатов в том же кадре.

- Коллайдеры под `Scanner.EntityRoot` и `ScanTarget.ColliderRoot` лучи не блокируют
  (по умолчанию — ближайший родительский NetworkObject, иначе трансформ компонента;
  для нескольких сканеров на дочерних объектах задайте общий Entity Root).
- Мультихит-буфер растёт сам. Используется PhysicsScene сканера. Начало луча внутри
  сплошного коллайдера — обычное ограничение PhysX: держите трекер вне стен.
- Native-буферы переиспользуются и освобождаются при отключении системы.

## Сеть

`Scanner > Authority` определяет, где сканер работает при запущенной сети:

- `Server` (по умолчанию) — `NetworkManager.IsServer` (host/DAHost);
- `Owner` — владелец родительского NetworkObject;
- `Authority` — `NetworkObject.HasAuthority` (в DA — владелец), режим для ботов в DA;
- `EveryPeer` — любой пир.

Без запущенной сети сканер работает локально. Для `Server`/`Owner`/`Authority` при сети
нужен родительский NetworkObject (без него сканер не работает), цели с NetworkObject
учитываются только после spawn. Результаты не реплицируются и RPC не отправляются:
логика использует их на своей стороне.

Без пакета Netcode for GameObjects `Authority` игнорируется: сканер работает, пока включён и
настроен, цели доступны, пока включены, `EntityRoot`/`ColliderRoot` по умолчанию — свой трансформ,
множителя окружения нет.

## Отладка и проверка

- Gizmos выделенного `Scanner`: Show Scan Shapes, Show Visible Targets, Show Trackers,
  Show Raycasts (лучи последнего скана; собираются только при включённом переключателе
  и только в Editor). Цвет — `ScanCategory > Debug Color`. У `ScanTarget` — Show Trackers
  (`Tracker Color`). Отрисовка не вызывает физику и не запускает скан.
- `Tools > FrozenBox > Validate Scanning` — настоящие Jobs и PhysX в preview-сцене:
  препятствия, порог трекеров, категории и слои, объединение форм, рост буфера,
  собственные коллайдеры, флаги категорий, модификаторы, сетка, события. Сеть и host/client
  не проверяются.
- `ScanValidationFixture` (Editor) — та же preview-сцена для проверок игры: система, сканер и цель
  категории `Sight`, синхронный `Scan()`, `Set` приватных полей с преобразованием тегов. В IsleSurvival
  на нём построена `Tools > FrozenBox > Validate Scanning Graph Nodes` (узлы Behavior Graph).
