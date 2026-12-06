using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// List of every tags source of the project, kept up to date by the editor and loaded through Preloaded
    /// Assets (Project Settings → FrozenBox → TagsSystem). It keeps all sources loaded in a player, so that
    /// <see cref="TagsSource.TryGetLoaded"/> and network lookups by <see cref="TagsSourceId"/> work.
    /// </summary>
    public sealed class TagsConfig : ScriptableObject
    {
        [SerializeField] internal TagsSource[] _sources = Array.Empty<TagsSource>();

        // Not reset on entering Play Mode on purpose: the preloaded asset stays loaded and its OnEnable does not
        // run again when domain reload is disabled. A destroyed instance is found again lazily.
#if !UNITY_EDITOR
        private static TagsConfig? _active;
#endif

        public IReadOnlyList<TagsSource> Sources => _sources;

        /// <summary>
        /// The project's config (the one in Preloaded Assets), or null when none is set up. In the Editor it is
        /// read from the Player Settings every time, so another loaded TagsConfig asset never takes its place.
        /// </summary>
        public static TagsConfig? Active
        {
            get
            {
#if UNITY_EDITOR
                return Find();
#else
                if (_active == null) _active = Find();
                return _active;
#endif
            }
        }

        /// <summary>Finds a source by id among loaded sources; the active config makes sure they are loaded.</summary>
        public static bool TryGetSource(TagsSourceId id, out TagsSource source)
        {
            if (TagsSource.TryGetLoaded(id, out source)) return true;
            var config = Active;
            if (config != null)
            {
                foreach (var candidate in config._sources)
                {
                    if (candidate == null || candidate.SourceId != id) continue;
                    source = candidate;
                    return true;
                }
            }

            source = null!;
            return false;
        }

        // In a player only the preloaded config is loaded at startup. In the Editor any TagsConfig asset may be
        // loaded (selected, duplicated), so the Editor resolves the active one from the Player Settings instead.
        private void OnEnable()
        {
#if !UNITY_EDITOR
            if (_active == null) _active = this;
#endif
        }

        private static TagsConfig? Find()
        {
#if UNITY_EDITOR
            foreach (var asset in UnityEditor.PlayerSettings.GetPreloadedAssets())
            {
                if (asset is TagsConfig config) return config;
            }

            return null;
#else
            var configs = Resources.FindObjectsOfTypeAll<TagsConfig>();
            return configs.Length > 0 ? configs[0] : null;
#endif
        }
    }
}
