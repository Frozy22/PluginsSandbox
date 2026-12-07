using System;
using System.Linq;
using FrozenBox.Networking.FrozenBox.Networking.Runtime;
using Unity.Netcode;

namespace FrozenBox.StatsSystem.Network
{
    /// <summary>A complete immutable-by-convention snapshot; arrays are never edited after publication.</summary>
    public struct NetworkStatsSnapshot : INetworkSerializable, IEquatable<NetworkStatsSnapshot>
    {
        // Increases with every publication by the authority.
        public ulong Revision;
        public StatData[]? Stats;
        public ModifierData[]? Modifiers;

        // NGO keeps a separate baseline for deltas; DuplicateValue isolates its managed arrays.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void RegisterDeltaSerialization()
        {
            // This is a struct with managed arrays, so NGO uses its fallback serializer.
            UserNetworkVariableSerialization<NetworkStatsSnapshot>.WriteValue = WriteValue;
            UserNetworkVariableSerialization<NetworkStatsSnapshot>.ReadValue = ReadValue;
            UserNetworkVariableSerialization<NetworkStatsSnapshot>.DuplicateValue = DuplicateValue;
            UserNetworkVariableSerialization<NetworkStatsSnapshot>.WriteDelta = WriteDelta;
            UserNetworkVariableSerialization<NetworkStatsSnapshot>.ReadDelta = ReadDelta;
        }

        private static void WriteValue(FastBufferWriter writer, in NetworkStatsSnapshot value)
            => writer.WriteNetworkSerializable(value);

        private static void ReadValue(FastBufferReader reader, out NetworkStatsSnapshot value)
            => reader.ReadNetworkSerializable(out value);

        private static void DuplicateValue(in NetworkStatsSnapshot value, ref NetworkStatsSnapshot copy)
        {
            copy = new NetworkStatsSnapshot
            {
                Revision = value.Revision,
                Stats = value.Stats == null ? null : (StatData[])value.Stats.Clone(),
                Modifiers = value.Modifiers == null ? null : (ModifierData[])value.Modifiers.Clone()
            };
        }

        public static void WriteDelta(FastBufferWriter writer, in NetworkStatsSnapshot value,
            in NetworkStatsSnapshot previousValue)
        {
            writer.WriteValueSafe(value.Revision);
            WriteChanges(writer, value.Stats, previousValue.Stats, data => data.StatReference);
            WriteChanges(writer, value.Modifiers, previousValue.Modifiers,
                data => (data.StatReference, data.ModifierGuid));
        }

        private static void WriteChanges<T, TKey>(FastBufferWriter writer, T[]? current, T[]? previous,
            Func<T, TKey> key) where T : struct, INetworkSerializable, IEquatable<T> where TKey : struct
        {
            var before = (previous ?? Array.Empty<T>()).ToDictionary(key);
            var after = (current ?? Array.Empty<T>()).ToDictionary(key);
            var changed = after.Where(pair => !before.TryGetValue(pair.Key, out var old) || !pair.Value.Equals(old))
                .Select(pair => pair.Value).ToArray();
            var removed = before.Where(pair => !after.ContainsKey(pair.Key)).Select(pair => pair.Value).ToArray();
            writer.WriteValueSafe(changed.Length);
            foreach (var item in changed) writer.WriteNetworkSerializable(item);
            writer.WriteValueSafe(removed.Length);
            foreach (var item in removed)
            {
                // Deletions need only identity, never the old modifier payload.
                if (item is StatData stat) writer.WriteValueSafe(stat.StatReference);
                else if (item is ModifierData modifier)
                {
                    writer.WriteValueSafe(modifier.StatReference);
                    writer.WriteValueSafe(modifier.ModifierGuid);
                }
            }
        }

        public static void ReadDelta(FastBufferReader reader, ref NetworkStatsSnapshot value)
        {
            reader.ReadValueSafe(out ulong revision);
            var stats = (value.Stats ?? Array.Empty<StatData>()).ToDictionary(data => data.StatReference);
            reader.ReadValueSafe(out int changedStats);
            for (var i = 0; i < changedStats; i++)
            {
                reader.ReadNetworkSerializable(out StatData stat);
                stats[stat.StatReference] = stat;
            }

            reader.ReadValueSafe(out int removedStats);
            for (var i = 0; i < removedStats; i++)
            {
                reader.ReadValueSafe(out StatsLibrary.Reference reference);
                stats.Remove(reference);
            }

            var modifiers = (value.Modifiers ?? Array.Empty<ModifierData>())
                .ToDictionary(data => (data.StatReference, data.ModifierGuid));
            reader.ReadValueSafe(out int changedModifiers);
            for (var i = 0; i < changedModifiers; i++)
            {
                reader.ReadNetworkSerializable(out ModifierData modifier);
                modifiers[(modifier.StatReference, modifier.ModifierGuid)] = modifier;
            }

            reader.ReadValueSafe(out int removedModifiers);
            for (var i = 0; i < removedModifiers; i++)
            {
                reader.ReadValueSafe(out StatsLibrary.Reference reference);
                reader.ReadValueSafe(out NetGuid id);
                modifiers.Remove((reference, id));
            }

            // Replace arrays instead of editing them: previous and anticipated snapshots may share them.
            value = new NetworkStatsSnapshot
            {
                Revision = revision,
                Stats = stats.Values.ToArray(),
                Modifiers = modifiers.Values.ToArray()
            };
        }

        public static NetworkStatsSnapshot Capture(Stats stats, ulong revision)
        {
            return new NetworkStatsSnapshot
            {
                Revision = revision,
                Stats = stats.Select(pair => new StatData
                {
                    StatReference = new StatsLibrary.Reference(pair.Key),
                    BaseValue = pair.Value.BaseValue
                }).ToArray(),
                Modifiers = stats.SelectMany(pair => pair.Value.Modifiers.Select(id => new ModifierData
                {
                    StatReference = new StatsLibrary.Reference(pair.Key),
                    ModifierGuid = id,
                    Modifier = new ForceNetworkSerializeByMemcpy<StatModifier> { Value = pair.Value.GetModifier(id) }
                })).ToArray()
            };
        }

        public void ApplyTo(Stats stats)
        {
            // The default snapshot can exist before the first server spawn; keep descriptor defaults.
            if (Stats == null) return;
            foreach (var data in Stats)
                stats.Get(data.StatReference.Get()).BaseValue = data.BaseValue;

            foreach (var (asset, stat) in stats)
            {
                var expected = (Modifiers ?? Array.Empty<ModifierData>())
                    .Where(data => data.StatReference.Equals(new StatsLibrary.Reference(asset)))
                    .ToDictionary(data => (UnityEngine.GUID)data.ModifierGuid, data => data.Modifier.Value);

                // Copy IDs before removal. Never mutate the collection while enumerating it.
                foreach (var id in stat.Modifiers.ToArray())
                {
                    if (!expected.TryGetValue(id, out var value) || !stat.GetModifier(id).Equals(value))
                        stat.TryRemoveModifier(id);
                }

                foreach (var (id, modifier) in expected)
                    if (!stat.HasModifier(id))
                        stat.AddModifier(id, modifier);
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Revision);
            var statCount = Stats?.Length ?? 0;
            serializer.SerializeValue(ref statCount);
            if (serializer.IsReader) Stats = new StatData[statCount];
            for (var i = 0; i < statCount; i++) serializer.SerializeValue(ref Stats![i]);

            var modifierCount = Modifiers?.Length ?? 0;
            serializer.SerializeValue(ref modifierCount);
            if (serializer.IsReader) Modifiers = new ModifierData[modifierCount];
            for (var i = 0; i < modifierCount; i++) serializer.SerializeValue(ref Modifiers![i]);
        }

        public bool Equals(NetworkStatsSnapshot other) => Revision == other.Revision
                                                          && (Stats ?? Array.Empty<StatData>()).SequenceEqual(
                                                              other.Stats ?? Array.Empty<StatData>())
                                                          && (Modifiers ?? Array.Empty<ModifierData>()).SequenceEqual(
                                                              other.Modifiers ?? Array.Empty<ModifierData>());

        public override bool Equals(object? obj) => obj is NetworkStatsSnapshot other && Equals(other);
        public override int GetHashCode() => Revision.GetHashCode();

        public struct StatData : INetworkSerializable, IEquatable<StatData>
        {
            public StatsLibrary.Reference StatReference;
            public float BaseValue;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref StatReference);
                serializer.SerializeValue(ref BaseValue);
            }

            public bool Equals(StatData other) =>
                StatReference.Equals(other.StatReference) && BaseValue.Equals(other.BaseValue);
        }

        public struct ModifierData : INetworkSerializable, IEquatable<ModifierData>
        {
            public StatsLibrary.Reference StatReference;
            public NetGuid ModifierGuid;
            public ForceNetworkSerializeByMemcpy<StatModifier> Modifier;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref StatReference);
                serializer.SerializeValue(ref ModifierGuid);
                serializer.SerializeValue(ref Modifier);
            }

            public bool Equals(ModifierData other) => StatReference.Equals(other.StatReference)
                                                      && ModifierGuid.Equals(other.ModifierGuid) &&
                                                      Modifier.Equals(other.Modifier);
        }
    }
}