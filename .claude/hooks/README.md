# Хуки Claude Code для PluginsSandbox

Хуки подключены в `.claude/settings.json`. Их запускает сам Claude Code, а не модель, поэтому они
срабатывают всегда. Логика лежит в `guard.mjs` (Node.js), разбор команд PowerShell — в
`ps-quote-check.ps1`, выключение ПК — в `shutdown.ps1`.

Требования: `node` в PATH, Git Bash (команды хуков используют `$CLAUDE_PROJECT_DIR`), Windows
PowerShell 5.1, `git`.

## Принципы

- **Ничего не ломать.** Ошибка, тайм-аут или отсутствие инструмента внутри хука пропускают действие.
- **Запрет (`deny`) — только там, где действие гарантированно неверно:** вызов всё равно упадёт или
  нарушит правило без исключений. Модель получает причину и способ исправить.
- **Подтверждение (`ask`) — для действий, которые иногда нужны:** их всегда можно разрешить в диалоге.
- **Подсказки (`additionalContext`) — для эвристик:** они ничего не блокируют.
- Сообщения хуков на английском (правило языка интерфейсов из `AGENTS.md`).

## Что проверяется

| Событие | Проверка | Реакция |
|---|---|---|
| `PreToolUse` Edit/Write | Существующий сериализованный ассет Unity (`.unity`, `.prefab`, `.asset`, `.mat`, `.controller`, …) | ask: предпочтительно менять через Editor, разрешить можно всегда |
| `PreToolUse` Bash/PowerShell | `git push` (обычный и force), `commit --amend`/`--no-verify`, `reset --hard`, `clean` без `-n`, `checkout -- <path>`/`--force`, `restore` рабочего дерева, `switch --discard-changes`, `branch -D`/`-f`, `stash drop/clear`, `rebase`, `filter-branch`, `update-ref -d`, `gc --prune`, `reflog expire`, `add --force` | ask |
| `PreToolUse` Bash/PowerShell | `git add` сгенерированных или личных файлов по правилам `.gitignore` (`Library/`, `*.csproj`, `*.sln`, `.idea/`, `UserSettings/`, `.claude/settings.local.json`, …) | deny |
| `PreToolUse` Bash/PowerShell | `unity command` без `--project-path` (или `UNITY_PROJECT_PATH`) | deny; без `--caller` — подсказка |
| `PreToolUse` PowerShell | Команда не разбирается парсером Windows PowerShell 5.1 | deny с позицией ошибки |
| `PreToolUse` PowerShell | Аргумент внешней программы содержит `"` без `\` — 5.1 его выбросит (`unity command script eval 'X("a")'` → `X(a)`) | deny с вариантами исправления |
| `PostToolUse` `*.cs` | Строковые имена в `SetFloat("…")`, `SetBool("…")` и т. п. вместо кешированных ID | подсказка |
| `PostToolUse` `*.cs`, `*.uxml`, `*.uss` | Кириллица в строковых литералах и разметке UI | подсказка |
| `PostToolUse` `*.cs` | Изменяемое `static`-поле без `[AutoStaticsCleanup]` (рядом нет ни атрибута, ни комментария) | подсказка |
| `PostToolUse` `*.cs` | Публичные объявления в модуле `Assets/Plugins/FrozenBox/<Module>` или `Assets/Scripts/<Dir>` с `README.md` | одно напоминание за сессию на модуль |
| `SessionStart` | `git status` (ветка, расхождение с upstream, незакоммиченные изменения), `unity status`, порт Rider MCP | сводка в контекст |
| `Stop` | Файлы, созданные за сессию в `Assets/`, у которых ещё нет `.meta` (Unity их не импортировал) | один раз не даёт закончить ход, затем только сообщение |

Проверки C# и UI смотрят только новый текст правки, а не весь файл, поэтому старый код не
вызывает повторных подсказок.

## Выключение ПК после задачи

1. Фраза-просьба в сообщении пользователя «взводит» выключение для сессии (хук `UserPromptSubmit`).
   Срабатывают повелительные формы («…и выключи пк», «прошу по завершению выключить компьютер»,
   «shut down the pc»). Не срабатывают: предложения с «если», «хук», «if», «how to», текст в кавычках
   и в коде. Взвод показывается сообщением в интерфейсе.
2. Когда ход заканчивается (`Stop`), регистрируется одноразовая задача планировщика Windows
   `PluginsSandbox-ClaudeShutdown`: через 60 с, или через 5 мин, если последний ответ ждёт вашего ответа.
3. Если Claude остановился на вопросе (`AskUserQuestion`) или запросе разрешения, задача ставится
   на 5 мин. Ответ отменяет её, работа продолжается, а в конце хода выключение планируется снова.
4. Задача сначала закрывает приложение Claude: `CloseMainWindow`, ожидание 20 с, затем
   `Stop-Process -Force` для оставшихся процессов `claude`. Потом выполняется `shutdown /s /t 10`.
   Задача запускается из планировщика, поэтому закрытие Claude её не прерывает.
5. Флаг `/f` не используется. Приложение с несохранёнными изменениями (Unity, Rider) может задержать
   выключение, и Windows покажет экран «приложение препятствует завершению работы».

Отмена:
- любое новое сообщение откладывает выключение до конца следующего хода;
- «не выключай» или «отмени выключение» снимает взвод;
- вручную: `node .claude/hooks/guard.mjs shutdown-cancel`, состояние: `shutdown-status`.

Журнал: `%TEMP%\claude-hooks-pluginssandbox\shutdown.log`.

## Состояние и отключение

- Состояние сессии (изменённые файлы, взвод выключения) лежит в `%TEMP%\claude-hooks-pluginssandbox\`
  и удаляется через неделю. В репозиторий ничего не пишется.
- Отключить все хуки у себя: `"disableAllHooks": true` в `.claude/settings.local.json`
  (личный файл, в git не коммитится).
- Отладка: переменная окружения `CLAUDE_HOOKS_DEBUG=1` выводит исключения хуков в stderr;
  `CLAUDE_SHUTDOWN_DRYRUN=1` — задача выключения только пишет в журнал, что закрыла бы и запустила.

## Проверка

Каждый режим `guard.mjs` читает JSON события со stdin, его можно запускать вручную:

```bash
echo '{"tool_name":"Bash","tool_input":{"command":"git push --force"}}' | node .claude/hooks/guard.mjs pre-tool
node .claude/hooks/guard.mjs test-intent "сделай и выключи пк"
```

Новые настройки хуков подхватываются в новой сессии Claude Code.
