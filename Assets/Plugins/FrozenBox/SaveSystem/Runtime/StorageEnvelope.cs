using System;
using Newtonsoft.Json.Linq;

namespace FrozenBox.SaveSystem
{
    /// <summary>
    /// One saved copy of a storage: the data with what cloud sync needs to compare copies.
    /// <see cref="Guid"/> names the line of saves and is assigned on the first write; <see cref="Revision"/>
    /// grows with every write; <see cref="BaseRevision"/> is the revision both this copy and the cloud had at
    /// the last sync, so a copy changed since then has <c>Revision &gt; BaseRevision</c>.
    /// <see cref="Timestamp"/> (UTC Unix seconds) is shown to the player and never decides a sync.
    /// </summary>
    public sealed class StorageEnvelope
    {
        public Guid Guid { get; set; }
        public long Revision { get; set; }
        public long BaseRevision { get; set; }
        public long Timestamp { get; set; }
        public int Version { get; set; } = 1;
        public JObject Data { get; set; } = new();

        public StorageEnvelope Clone() => new()
        {
            Guid = Guid,
            Revision = Revision,
            BaseRevision = BaseRevision,
            Timestamp = Timestamp,
            Version = Version,
            Data = (JObject)Data.DeepClone()
        };
    }
}
