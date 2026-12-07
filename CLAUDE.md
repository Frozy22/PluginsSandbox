# CLAUDE.md

Основные правила проекта — в `AGENTS.md`; они обязательны и имеют приоритет.
Этот файл только дополняет их тем, что специфично для Claude Code.

@AGENTS.md

## Окружение

- Unity `6000.7.0b11`, URP. Пакеты: UniTask, ZLinq, VContainer, NuGetForUnity, Input System,
  Netcode for GameObjects, Multiplayer Play Mode, R3, SerializeReferenceDropdown,
  UGizmo (встроенный, из Perforce), Test Framework 1.9.0. NuGet (`Assets/packages.config`): ZLinq, R3, ObservableCollections.
- Пакет `com.unity.pipeline` нужен для Unity CLI — не удалять.
- Unity CLI: `C:\Users\frozy\AppData\Local\Unity\bin\unity.exe`.
- Rider MCP: встроенный MCP-сервер Rider, `http://127.0.0.1:64342/stream`
  (сервер `rider`, локальная конфигурация Claude Code для этого проекта).
  Инструменты появляются только в сессии, начатой при запущенном Rider.
- Git: remote `origin` = `https://github.com/Frozy22/PluginsSandbox.git`, ветка `main`.

## Unity CLI в Claude Code

- Перед работой с навыками плагина загружать соответствующий навык через Skill
  (`unity:unity-cli` и тематические `unity:*`). Исключение — агент `unity-validator`:
  его стандартная процедура описана в самом агенте.
- Всегда передавать `--project-path 'D:\_UNITY\_PROJECTS\PluginsSandbox'`
  и `--caller plugin --skill <имя навыка>` в `unity command`. Путь брать в кавычки.
- Для разбора вывода использовать `--format json` и не смешивать stderr со stdout
  (`2>$null` вместо `2>&1`).
- Быстрая проверка подключения:
  `unity status --project-path <path> --format json` → `state: "ready"`,
  затем `unity command editor status ...`.

## Rider MCP

- Если инструментов Rider нет в сессии, проверить, что Rider запущен и порт 64342
  слушается; при смене порта обновить адрес сервера `rider` в конфигурации
  Claude Code. Сообщать об этом по правилам раздела о потере подключения в `AGENTS.md`.

## Структура кода

- Плагины: `Assets/Plugins/FrozenBox/<Module>/{Runtime,Editor}/`, тестовый код песочницы —
  `Assets/Scripts/`. Тесты модуля — `Assets/Plugins/FrozenBox/<Module>/Tests/EditMode/`.
- Документация модуля, если есть, лежит рядом с кодом: `Assets/Plugins/FrozenBox/<Module>/README.md`.
  Читать её, когда задача зависит от поведения или публичного API модуля; сначала заголовки,
  затем нужные разделы.
- README описывает контракт: API, инварианты, жизненный цикл, ловушки, способ проверки. Не
  записывать в него значения из Inspector/ассетов, историю изменений и журналы проверок —
  они устаревают. При изменении контракта обновлять README в том же коммите.
- `.editorconfig` отключает `UDR0001`: статика очищается через
  `[AutoStaticsCleanup]` (Unity 6.5+), а не ручным сбросом в
  `RuntimeInitializeOnLoadMethod`.

## Хуки Claude Code

- `.claude/settings.json` подключает хуки из `.claude/hooks/` (описание — `.claude/hooks/README.md`):
  подтверждение опасных команд git и правки YAML-ассетов, запрет добавлять сгенерированные файлы,
  проверка кавычек PowerShell 5.1, подсказки по C#, сводка при старте, проверка `.meta` у новых
  ассетов в конце хода, выключение ПК по просьбе пользователя.
- Отказ или вопрос от хука — сигнал исправить вызов, а не обходить проверку другим инструментом.

## Делегирование агентам

- Широкий поиск по коду (много файлов и вариантов имён) — через встроенный агент `Explore`.
- Компиляция, консоль, EditMode-тесты и Editor-валидации — через агента `unity-validator`
  (`.claude/agents/`).
- Ревью изменений — встроенной командой `/code-review` (работает с git diff).
- Архитектурные решения и работа по обратной связи пользователя — в основном чате.
