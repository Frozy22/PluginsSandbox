using System;
using Plugins.FrozenBox.Utils.Editor;
using UnityEditor;

namespace FrozenBox.TagsSystem.Editor
{
    // ReSharper disable once ClassNeverInstantiated.Global
    public class TagsConfigSettingsProvider : ConfigSettingsProvider<TagsConfig>
    {
        [SettingsProvider]
        public static SettingsProvider CreateSettingsProvider() 
            => CreateSettingsProvider_Internal($"{RootPath}FrozenBox/TagsSystem");
    }
}