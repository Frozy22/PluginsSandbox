using Newtonsoft.Json.Linq;

namespace FrozenBox.SaveSystem
{
    /// <summary>Source of default values of a storage, used when a key has no stored value.</summary>
    public interface IStorageDefaults
    {
        /// <summary>Returns the default of <paramref name="key"/>; callers must not modify the token.</summary>
        bool TryGetDefault(string key, out JToken value);
    }
}
