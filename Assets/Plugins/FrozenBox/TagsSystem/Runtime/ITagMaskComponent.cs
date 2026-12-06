namespace FrozenBox.TagsSystem
{
    /// <summary>
    /// Implemented by generated ECS components (<c>&lt;Name&gt;TagsData</c>) so that generic code and jobs can work
    /// with any source's tag mask. Does not depend on the Entities package.
    /// </summary>
    public interface ITagMaskComponent
    {
        TagsSourceId Source { get; }
        TagMask256 Mask { get; set; }
    }
}
