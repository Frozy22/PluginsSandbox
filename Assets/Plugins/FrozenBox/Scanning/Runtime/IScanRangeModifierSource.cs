namespace FrozenBox.Scanning
{
    /// <summary>
    /// Environment-wide range multiplier for scanners (weather, darkness). Put the component on the NetworkManager
    /// object: a spawned <see cref="Scanner"/> looks it up there and multiplies its shapes by the returned value.
    /// </summary>
    public interface IScanRangeModifierSource
    {
        /// <summary>Multiplier for scanners of <paramref name="category"/>; 1 leaves ranges unchanged.</summary>
        float ScannerMultiplier(ScanCategory category);
    }
}
