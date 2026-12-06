---
name: feature-spec
description: >
  Interviews the user and writes a short spec for a new or reworked FrozenBox plugin feature
  before any code: who uses it and how (runtime API, inspector, editor window, project settings),
  public API, serialized data and compatibility, optional dependencies, edge cases and how it will
  be verified in Unity. Use when the user asks for a new plugin, module or feature ("add tag
  categories", "make a hierarchy icon tool", "rework the inspector"), when a request is vague or
  large, or when they ask for a spec, design or requirements. Not for small fixes with an obvious change.
---

# Feature spec

Цель: до кода договориться, *что* строим и *как поймём, что готово*. Спецификация короткая
(обычно 1–2 экрана); длина — не показатель качества.

## 1. Интервью

Задавать вопросы **по одному**, начиная с самого неопределённого. Перед вопросом сначала
изучить код (Rider MCP / поиск), чтобы не спрашивать то, что уже видно в проекте.
Для каждого вопроса предлагать вариант по умолчанию, если он очевиден из кода.
Остановиться, когда ответы на разделы ниже известны или явно отложены.

## 2. Разделы спецификации

1. **Цель и сценарии использования** — кто пользуется (программист через API, дизайнер через
   инспектор/окно) и что считается успехом.
2. **Объём** — что входит; что явно *не* входит (non-goals).
3. **Публичный API** — типы, методы, атрибуты; что internal; пример использования в коде.
4. **Данные и сериализация** — что хранится в ассетах/компонентах/Project Settings, формат,
   совместимость с уже сохранёнными данными и миграция.
5. **Editor UX** — инспекторы, drawers, окна, меню (`Tools/FrozenBox/...`, `Create/FrozenBox/...`),
   Undo, multi-object editing, prefab-инстансы. UI Toolkit или IMGUI — по принятому в модуле.
6. **Встраивание** — какой модуль `Assets/Plugins/FrozenBox/*` или новый, зависимости между
   asmdef, необязательные пакеты через `versionDefines` (`HAS_...`).
7. **Тексты UI** — на английском (правило проекта).
8. **Проверка** — конкретные сценарии в Editor и какие тесты (см. навык `unity-tests`).
9. **Открытые вопросы и риски.**

## 3. Результат

- Показать спецификацию в чате и дождаться подтверждения пользователя.
- Сохранять в файл только по просьбе пользователя (например, в `README.md` модуля).
- После подтверждения переходить к навыку `plan-unity-task`.

## Red flags

- Нет раздела про сериализацию и совместимость, или в нём «потом разберёмся».
- Критерии готовности вида «работает» без сценария проверки.
- Решение принято за пользователя там, где был реальный выбор (спросить).
