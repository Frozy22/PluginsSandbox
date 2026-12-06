---
name: doubt-check
description: >
  Adversarial second look at a non-trivial PluginsSandbox decision before committing to it:
  public API of a FrozenBox plugin, serialization format of assets and components, asmdef and
  dependency structure, optional package integration, package changes. Runs a fresh-context
  review that tries to break the decision. Use when a choice is hard to reverse, when the user
  asks "are you sure" or for a sanity check, or when a plan step is marked risky.
---

# Doubt check

Цель — найти, почему решение неверно, пока его дёшево поменять.

## Когда применять

Решение трудно откатить: публичный API модуля `Assets/Plugins/FrozenBox/*`, формат
сериализованных данных (поля компонентов, ScriptableObject, `[SerializeReference]`), структура
asmdef и зависимости между модулями, интеграция необязательных пакетов (`versionDefines`),
добавление или обновление пакетов. Для мелких локальных правок не применять.

## Процесс

1. **Сформулировать решение** в 3–5 строк: что выбрано, какие альтернативы, почему.
2. **Независимая проверка.** Запустить субагента (Agent, свежий контекст) с этой формулировкой
   и путями к релевантному коду. Поручить ему *опровергнуть* решение, а не одобрить:
   - совместимость: что сломается у проектов, уже использующих плагин (переименования полей и
     типов без `[FormerlySerializedAs]`/`[MovedFrom]`, изменения GUID, изменение API);
   - сборки: Runtime-код без `UnityEditor`, компиляция без необязательных пакетов,
     циклические ссылки asmdef;
   - Editor: Undo, multi-object editing, prefab-инстансы, domain reload, производительность
     отрисовки инспектора на больших массивах;
   - нагрузка: аллокации в покадровом коде, кеши без инвалидации;
   - противоречия правилам `AGENTS.md`/`CLAUDE.md` и существующим модулям;
   - стоимость отката, если решение окажется неверным.
   Субагент только читает код, ничего не меняет.
3. **Разобрать замечания:** принять, отклонить с причиной или вынести вопрос пользователю.
4. **Итог в чате:** решение (возможно изменённое), принятые и отклонённые замечания, что
   осталось риском.

## Red flags

- Проверку выполняет тот же контекст, который принял решение, и «соглашается с собой».
- Замечания отклонены без аргумента.
- Риск, о котором пользователь не узнал.
