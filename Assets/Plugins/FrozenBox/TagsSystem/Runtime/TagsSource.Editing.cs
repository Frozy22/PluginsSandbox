using System;
using System.Collections.Generic;
using System.Linq;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Mutations of the tree. Used by the editor (which records Undo and marks the asset dirty) and by tests.
    /// Every method keeps indices stable: only <see cref="Compact"/> renumbers tags.
    /// </summary>
    public sealed partial class TagsSource
    {
        internal const string DefaultTagName = "NewTag";

        internal void SetSourceId(TagsSourceId sourceId)
        {
            OnDisable();
            _sourceId = sourceId;
            Register();
            Invalidate();
        }

        internal TagNode? FindNode(TagGuid guid) => _tags.Find(node => node.Guid == guid);

        internal IEnumerable<TagNode> GetChildNodes(TagGuid parent) => _tags.Where(node => node.ParentGuid == parent);

        internal bool CanAddTag => _nextIndex < Capacity;

        /// <summary>Adds a tag with a unique placeholder name and a never-used index.</summary>
        internal TagNode AddTag(TagGuid parent = default, string? tagName = null)
        {
            if (!CanAddTag)
                throw new InvalidOperationException(
                    $"Tags source '{name}' has no free indices. Reuse a retired index or compact the source.");
            return AddTagWithIndex(parent, tagName, _nextIndex++);
        }

        /// <summary>Gives a retired index to a new tag. Baked data and peers that still know the old tag will see the new one.</summary>
        internal TagNode AddTagReusingIndex(int retiredIndex, TagGuid parent = default, string? tagName = null)
        {
            if (!_retiredIndices.Remove(retiredIndex))
                throw new ArgumentException($"Index {retiredIndex} is not retired.", nameof(retiredIndex));
            return AddTagWithIndex(parent, tagName, retiredIndex);
        }

        private TagNode AddTagWithIndex(TagGuid parent, string? tagName, int index)
        {
            if (!parent.IsEmpty && FindNode(parent) == null)
                throw new ArgumentException("Parent tag does not exist.", nameof(parent));

            var node = new TagNode
            {
                Guid = TagGuid.NewGuid(),
                ParentGuid = parent,
                Name = MakeUniqueName(parent, tagName ?? DefaultTagName),
                Index = index,
            };
            _tags.Add(node);
            Invalidate();
            return node;
        }

        /// <summary>Returns null on success, otherwise the reason the name was rejected.</summary>
        internal string? TryRename(TagGuid guid, string newName)
        {
            var node = FindNode(guid) ?? throw new ArgumentException("Tag does not exist.", nameof(guid));
            if (node.Name == newName) return null;

            var error = TagNameRules.Validate(newName);
            if (error != null) return error;
            if (HasSibling(node.ParentGuid, newName, except: node)) return $"A sibling tag is already named '{newName}'.";

            node.Name = newName;
            Invalidate();
            return null;
        }

        /// <summary>Removes the tag and its whole subtree; their indices become retired.</summary>
        internal void RemoveTag(TagGuid guid)
        {
            var removed = new HashSet<TagGuid> { guid };
            bool added;
            do
            {
                added = false;
                foreach (var node in _tags)
                {
                    if (!removed.Contains(node.Guid) && removed.Contains(node.ParentGuid))
                        added |= removed.Add(node.Guid);
                }
            } while (added);

            foreach (var node in _tags)
            {
                if (removed.Contains(node.Guid) && node.Index >= 0 && !_retiredIndices.Contains(node.Index))
                    _retiredIndices.Add(node.Index);
            }

            _tags.RemoveAll(node => removed.Contains(node.Guid));
            _retiredIndices.Sort();
            Invalidate();
        }

        /// <summary>
        /// Moves a tag under <paramref name="newParent"/>, before <paramref name="insertBefore"/> (or last).
        /// Returns null on success, otherwise the reason. The index of the tag does not change.
        /// </summary>
        internal string? TryMove(TagGuid guid, TagGuid newParent, TagGuid insertBefore = default)
        {
            var node = FindNode(guid) ?? throw new ArgumentException("Tag does not exist.", nameof(guid));
            if (!newParent.IsEmpty)
            {
                if (FindNode(newParent) == null) return "Target parent does not exist.";
                var current = newParent;
                for (var steps = 0; !current.IsEmpty && steps <= _tags.Count; steps++)
                {
                    if (current == guid) return "A tag cannot be moved into its own subtree.";
                    current = FindNode(current)?.ParentGuid ?? default;
                }
            }

            if (node.ParentGuid != newParent && HasSibling(newParent, node.Name, except: node))
                return $"A tag named '{node.Name}' already exists there.";

            _tags.Remove(node);
            node.ParentGuid = newParent;
            var position = insertBefore.IsEmpty ? -1 : _tags.FindIndex(other => other.Guid == insertBefore);
            if (position < 0) _tags.Add(node);
            else _tags.Insert(position, node);
            Invalidate();
            return null;
        }

        /// <summary>
        /// Renumbers tags to 0..Count-1 in index order and forgets retired indices. Invalidates generated code,
        /// baked data and network compatibility with builds made before the call.
        /// </summary>
        internal void Compact()
        {
            var ordered = _tags.Where(node => node.Index >= 0).OrderBy(node => node.Index).ToList();
            for (var i = 0; i < ordered.Count; i++) ordered[i].Index = i;
            _nextIndex = ordered.Count;
            _retiredIndices.Clear();
            Invalidate();
        }

        /// <summary>
        /// Fixes structural corruption (usually after a version-control merge): missing or duplicate GUIDs,
        /// invalid or duplicate indices (the later tag gets a new index), missing parents and cycles (moved to
        /// the root), and a stale next index. Names are not changed. Returns the number of fixed problems.
        /// </summary>
        internal int RepairData()
        {
            var fixes = 0;
            _tags.RemoveAll(node => node == null);
            var maxUsed = _tags.Count == 0 ? -1 : _tags.Max(node => node.Index);
            if (_nextIndex <= maxUsed && maxUsed < Capacity)
            {
                _nextIndex = maxUsed + 1;
                fixes++;
            }

            var guids = new HashSet<TagGuid>();
            var indices = new HashSet<int>();
            foreach (var node in _tags)
            {
                if (node.Guid.IsEmpty || !guids.Add(node.Guid))
                {
                    node.Guid = TagGuid.NewGuid();
                    guids.Add(node.Guid);
                    fixes++;
                }

                if ((uint)node.Index >= Capacity || !indices.Add(node.Index))
                {
                    if (!CanAddTag) continue;
                    node.Index = _nextIndex++;
                    indices.Add(node.Index);
                    fixes++;
                }
            }

            // A retired index that a tag still uses (e.g. reused in another branch) stays with that tag.
            fixes += _retiredIndices.RemoveAll(indices.Contains);

            foreach (var node in _tags)
            {
                if (node.ParentGuid.IsEmpty) continue;
                var current = node.ParentGuid;
                var valid = false;
                for (var steps = 0; steps <= _tags.Count; steps++)
                {
                    if (current == node.Guid) break;
                    var parent = FindNode(current);
                    if (parent == null) break;
                    if (parent.ParentGuid.IsEmpty)
                    {
                        valid = true;
                        break;
                    }

                    current = parent.ParentGuid;
                }

                if (valid) continue;
                node.ParentGuid = default;
                fixes++;
            }

            Invalidate();
            return fixes;
        }

        /// <summary>
        /// Makes every name valid and unique among its siblings (see <see cref="TagNameRules.Sanitize"/>).
        /// Renamed tags keep their GUID and index. Returns the number of renamed tags.
        /// </summary>
        internal int FixNames()
        {
            var renamed = 0;
            foreach (var node in _tags)
            {
                var name = TagNameRules.Sanitize(node.Name, DefaultTagName);
                if (HasSibling(node.ParentGuid, name, except: node))
                {
                    var baseName = name;
                    for (var i = 1; HasSibling(node.ParentGuid, name, except: node); i++) name = baseName + i;
                }

                if (name == node.Name) continue;
                node.Name = name;
                renamed++;
            }

            Invalidate();
            return renamed;
        }

        /// <summary>Name and structure problems that the editor shows and that block code generation.</summary>
        internal List<string> Validate()
        {
            var issues = new List<string>(Model.Issues);
            foreach (var node in _tags)
            {
                var error = TagNameRules.Validate(node.Name);
                if (error != null) issues.Add($"Tag '{node.Name}': {error}");
            }

            foreach (var group in _tags.GroupBy(node => (node.ParentGuid, node.Name)).Where(group => group.Count() > 1))
                issues.Add($"Several sibling tags are named '{group.Key.Name}'.");

            if (_nextIndex > Capacity) issues.Add($"Next index {_nextIndex} exceeds the capacity of {Capacity}.");
            foreach (var node in _tags)
            {
                if (node.Index >= _nextIndex) issues.Add($"Tag '{node.Name}' has index {node.Index} that was never allocated.");
                if (_retiredIndices.Contains(node.Index)) issues.Add($"Tag '{node.Name}' uses retired index {node.Index}.");
            }

            return issues;
        }

        private bool HasSibling(TagGuid parent, string tagName, TagNode? except)
            => _tags.Exists(other => other != except && other.ParentGuid == parent && other.Name == tagName);

        private string MakeUniqueName(TagGuid parent, string baseName)
        {
            if (!HasSibling(parent, baseName, null)) return baseName;
            for (var i = 1;; i++)
            {
                var candidate = baseName + i;
                if (!HasSibling(parent, candidate, null)) return candidate;
            }
        }
    }
}
