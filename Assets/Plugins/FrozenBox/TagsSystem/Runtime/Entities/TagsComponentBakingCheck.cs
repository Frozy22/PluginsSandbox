#if HAS_ENTITIES
using Unity.Entities;
using UnityEngine;

namespace FrozenBox.TagsSystem.Entities
{
    /// <summary>
    /// Reports tags that cannot be baked: their source has no generated ECS component ("ECS Component" off).
    /// The components themselves are added by the generated bakers, one per source.
    /// </summary>
    internal sealed class TagsComponentBakingCheck : Baker<TagsComponent>
    {
        public override void Bake(TagsComponent authoring)
        {
            foreach (var reference in authoring.InitialTags)
            {
                var source = reference?.Source;
                if (source == null) continue;
                DependsOn(source);
                if (source._generateCode && source._generateEcsComponent) continue;
                Debug.LogWarning($"'{authoring.name}' has tags of source '{source.name}', which has no ECS component; " +
                                 "they are not baked. Enable Generate Code and ECS Component on the source.", authoring);
            }
        }
    }
}
#endif
