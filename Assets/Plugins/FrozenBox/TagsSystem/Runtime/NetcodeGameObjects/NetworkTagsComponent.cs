#if HAS_NETCODE_GO
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace FrozenBox.TagsSystem.Networking
{
    /// <summary>
    /// Replicated tags (<see cref="ITagsComponent"/>). Only the authority changes them: the server in
    /// client-server, the owner in Distributed Authority. Other peers, late joiners included, receive the full
    /// state; intermediate changes within one network tick are not sent. Before spawn and on non-authority peers
    /// mutations return false and do nothing: send a game RPC to the authority instead.
    /// </summary>
    [AddComponentMenu("FrozenBox/Tags/Network Tags Component")]
    public class NetworkTagsComponent : NetworkBehaviour, ITagsComponent
    {
        public event Action<TagHandle>? OnTagAdded;
        public event Action<TagHandle>? OnTagRemoved;
        public event Action<FlagsHandle>? OnFlagsChanged;

        [SerializeField] private FlagsReference[] _tags = Array.Empty<FlagsReference>();

        // Server permission: in Distributed Authority mode NGO treats it as owner permission.
        private readonly NetworkVariable<NetworkTagsSnapshot> _snapshot =
            new(new NetworkTagsSnapshot(), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        [NonSerialized] private TagsState? _state;
        [NonSerialized] private bool _warnedUnknownSource;

        public IReadOnlyList<FlagsReference> InitialTags => _tags;

        /// <summary>True when this peer may change the tags.</summary>
        public bool CanWrite => IsSpawned && HasAuthority;

        private TagsState State => _state ??= CreateInitialState();

        public bool HasTag(in TagHandle tag) => State.HasTag(tag);
        public bool HasTagExact(in TagHandle tag) => State.HasTagExact(tag);
        public bool HasAny(in FlagsHandle tags) => State.HasAny(tags);
        public bool HasAll(in FlagsHandle tags) => State.HasAll(tags);
        public bool HasAnyExact(in FlagsHandle tags) => State.HasAnyExact(tags);
        public bool HasAllExact(in FlagsHandle tags) => State.HasAllExact(tags);
        public FlagsHandle GetFlags(TagsSourceId source) => State.GetFlags(source);

        public bool AddTag(in TagHandle tag) => tag.IsValid && Write(tag.Source, State.GetMask(tag.Source) | tag.Bit);
        public bool RemoveTag(in TagHandle tag) => tag.IsValid && Write(tag.Source, State.GetMask(tag.Source) & ~tag.Bit);
        public bool AddTags(in FlagsHandle tags) => tags.IsValid && Write(tags.Source, State.GetMask(tags.Source) | tags.Mask);
        public bool RemoveTags(in FlagsHandle tags) => tags.IsValid && Write(tags.Source, State.GetMask(tags.Source) & ~tags.Mask);

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _snapshot.OnValueChanged += HandleSnapshotChanged;
            if (HasAuthority) Publish();
            else Apply(_snapshot.Value);
        }

        public override void OnNetworkDespawn()
        {
            _snapshot.OnValueChanged -= HandleSnapshotChanged;
            // Back to the Inspector tags, with events: suits pooled objects.
            Replace(CreateInitialState());
            base.OnNetworkDespawn();
        }

        private bool Write(TagsSourceId source, TagMask256 mask)
        {
            if (!CanWrite) return false;
            var previous = State.SetMask(source, mask);
            if (previous == mask) return false;
            Publish();
            TagsState.Notify(source, previous, mask, OnTagRemoved, OnTagAdded, OnFlagsChanged);
            return true;
        }

        private void Publish() => _snapshot.Value = new NetworkTagsSnapshot
        {
            Flags = State.Entries.OrderBy(pair => pair.Key.Value)
                .Select(pair => new NetFlagsHandle { Source = pair.Key.Value, Mask = pair.Value }).ToArray(),
        };

        private void HandleSnapshotChanged(NetworkTagsSnapshot previous, NetworkTagsSnapshot current)
        {
            if (!HasAuthority) Apply(current);
        }

        private void Apply(NetworkTagsSnapshot snapshot)
        {
            var next = new TagsState();
            foreach (var flags in snapshot.Flags)
            {
                var source = new TagsSourceId(flags.Source);
                if (!source.IsValid) continue;
                if (!_warnedUnknownSource && !TagsConfig.TryGetSource(source, out _))
                {
                    // The bits are kept; only event handles lose their subtree. Usually a build mismatch.
                    _warnedUnknownSource = true;
                    Debug.LogWarning($"Received tags of unknown source {source} on '{name}'. Are all peers on the same build?", this);
                }

                next.SetMask(source, flags.Mask);
            }

            Replace(next);
        }

        /// <summary>Commits the whole new state first, then raises events for every changed source.</summary>
        private void Replace(TagsState next)
        {
            var previous = State;
            _state = next;
            var sources = new HashSet<TagsSourceId>(previous.Entries.Select(pair => pair.Key));
            sources.UnionWith(next.Entries.Select(pair => pair.Key));
            foreach (var source in sources)
                TagsState.Notify(source, previous.GetMask(source), next.GetMask(source), OnTagRemoved, OnTagAdded, OnFlagsChanged);
        }

        private TagsState CreateInitialState()
        {
            var state = new TagsState();
            foreach (var reference in _tags)
            {
                if (reference?.Source == null) continue;
                var flags = reference.Flags;
                state.SetMask(flags.Source, state.GetMask(flags.Source) | flags.Mask);
            }

            return state;
        }
    }
}
#endif
