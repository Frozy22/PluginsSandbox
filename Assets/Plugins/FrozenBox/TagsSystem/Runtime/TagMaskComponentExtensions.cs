namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Burst-compatible checks for any generated ECS tag component, for generic code and jobs. A tag of another
    /// source never matches. Generated components also have typed methods that reject other sources at compile time.
    /// </summary>
    public static class TagMaskComponentExtensions
    {
        public static bool HasTag<T>(this T component, in TagHandle tag) where T : struct, ITagMaskComponent
            => tag.IsValid && tag.Source == component.Source && component.Mask.Intersects(tag.Subtree);

        public static bool HasTagExact<T>(this T component, in TagHandle tag) where T : struct, ITagMaskComponent
            => tag.IsValid && tag.Source == component.Source && component.Mask.HasBit(tag.Index);

        public static FlagsHandle ToFlags<T>(this T component) where T : struct, ITagMaskComponent
            => new(component.Source, component.Mask);
    }
}
