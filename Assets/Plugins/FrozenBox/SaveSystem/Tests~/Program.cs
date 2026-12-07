using System.Reflection;
using FrozenBox.SaveSystem;
using Newtonsoft.Json.Linq;
using UnityEngine;

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAIL " + name);
    Console.WriteLine("PASS " + name);
}

static void Set(object instance, string field, object? value) =>
    instance.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);

static TValue Value<TValue, T>(T value) where TValue : StorageValue<T>, new() => new() { Value = value };

static StorageAsset Asset(string id, params StorageDefault[] defaults)
{
    var asset = ScriptableObject.CreateInstance<StorageAsset>();
    Set(asset, "_id", id);
    Set(asset, "_defaults", defaults.ToList());
    return asset;
}

var serializer = StorageJson.CreateSerializer();

// ---- Key-value core ----
var settings = Asset("settings",
    new StorageDefault("volume", Value<FloatStorageValue, float>(0.8f)),
    new StorageDefault("mode", Value<TestModeStorageValue, TestMode>(TestMode.Windowed)),
    new StorageDefault("name", Value<StringStorageValue, string>("Player")),
    new StorageDefault("tint", Value<ColorStorageValue, Color>(new Color(1, 0.5f, 0, 1))),
    new StorageDefault("loadout", new JsonStorageValue { Json = "{\"Slots\":[1,2,3],\"Label\":\"A\"}" }));
var storage = new KeyValueStorage("settings", settings, serializer);
var changes = new List<string>();
var reloads = 0;
storage.Changed.Subscribe(changes.Add);
storage.Reloaded.Subscribe(_ => reloads++);

Check(storage.Get<float>("volume") == 0.8f && !storage.Has("volume"), "Get returns the asset default without storing it");
Check(storage.Get<TestMode>("mode") == TestMode.Windowed, "Enum default resolves");
Check(storage.Get<Color>("tint").g == 0.5f, "Color default resolves through the converter");
Check(storage.Get<Loadout>("loadout").Slots.SequenceEqual(new[] { 1, 2, 3 }), "Raw JSON default resolves to an object");
Check(!storage.IsDirty, "Reading defaults does not dirty the storage");

storage.Set("volume", 0.25f);
Check(storage.Get<float>("volume") == 0.25f && storage.Has("volume") && storage.IsDirty, "Set stores a value over the default");
Check(changes.SequenceEqual(new[] { "volume" }), "Set reports the changed key");
storage.Set("volume", 0.25f);
Check(changes.Count == 1, "Setting the same value reports nothing");

storage.Set("mode", TestMode.Fullscreen);
Check(storage.CreateSnapshot()["mode"]!.Type == JTokenType.String && (string)storage.CreateSnapshot()["mode"]! == "Fullscreen",
    "Enums are stored by name");

storage.Set("position", new Vector3(1, 2, 3));
var position = (JObject)storage.CreateSnapshot()["position"]!;
Check(position.Properties().Select(p => p.Name).SequenceEqual(new[] { "x", "y", "z" }) && storage.Get<Vector3>("position").z == 3,
    "Vector3 is stored as its components only");
storage.Set("tint", new Color(0, 0, 1, 1));
Check(((JObject)storage.CreateSnapshot()["tint"]!).Count == 4, "Color is stored as r, g, b, a only");

var loadout = storage.Get<Loadout>("loadout");
loadout.Label = "Changed";
Check(storage.Get<Loadout>("loadout").Label == "A", "Get of a reference type returns a copy");
storage.Set("loadout", loadout);
Check(storage.Get<Loadout>("loadout").Label == "Changed", "Set of a modified copy keeps the change");

Debug.Warnings.Clear();
storage.Set("volume", "loud");
Check(storage.Get<float>("volume") == 0.8f && Debug.Warnings.Count == 1, "Mismatching stored type falls back to the default with a warning");
storage.Get<float>("volume");
Check(Debug.Warnings.Count == 1, "The same mismatch is reported once");

storage.Set("count", 1.5);
Check(storage.Get<int>("count") == 0, "A fractional number is not read as an integer");
storage.Set("count", 2.0);
Check(storage.Get<int>("count") == 2, "A whole float number is read as an integer");
storage.Set("count", 300);
Check(storage.Get<byte>("count") == 0, "Overflow is a mismatch, not an exception");
storage.Set("mode", "Missing");
Check(storage.Get<TestMode>("mode") == TestMode.Windowed, "An unknown enum name falls back to the default");
storage.Set("mode", "5");
Check(storage.Get<TestMode>("mode") == TestMode.Windowed, "An undeclared enum number falls back to the default");

Debug.Warnings.Clear();
Check(storage.Get<int>("unknown") == 0 && Debug.Warnings.Count == 1, "A key without value or default warns and returns default(T)");
Check(!storage.TryGet<int>("unknown2", out _) && Debug.Warnings.Count == 1, "TryGet of a missing key answers false silently");
Check(storage.TryGet<int?>("nullable", out var nullable) == false && nullable == null, "Nullable without value is not found");

changes.Clear();
Check(storage.Remove("volume") && !storage.Has("volume") && storage.Get<float>("volume") == 0.8f, "Remove restores the default");
Check(changes.SequenceEqual(new[] { "volume" }) && !storage.Remove("volume"), "Remove reports once and is idempotent");
storage.Set<string?>("name", "Custom");
storage.Set<string?>("name", null);
Check(!storage.Has("name") && storage.Get<string>("name") == "Player", "Setting null removes the stored value");

var version = storage.ChangeVersion;
storage.Set("late", true);
storage.MarkSaved(version);
Check(storage.IsDirty, "A change made while saving keeps the storage dirty");
storage.MarkSaved(storage.ChangeVersion);
Check(!storage.IsDirty, "Saving the latest change clears the dirty flag");

storage.Clear();
Check(reloads == 1 && !storage.Keys.Any() && storage.Get<float>("volume") == 0.8f && storage.IsDirty, "Clear drops stored values and reports a reload");
storage.Replace(JObject.Parse("{\"volume\":0.1}"));
Check(reloads == 2 && storage.Get<float>("volume") == 0.1f && !storage.IsDirty, "Replace loads data as saved and reports a reload");

storage.IsReadOnly = true;
Debug.Warnings.Clear();
storage.Set("volume", 0.3f);
storage.Set("volume", 0.4f);
Check(storage.Get<float>("volume") == 0.4f && Debug.Warnings.Count == 1, "A read-only storage keeps changes in memory and warns once");

var threw = false;
try { storage.Get<int>(""); } catch (ArgumentException) { threw = true; }
Check(threw, "An empty key is a programming error");

// ---- Asset validation ----
var invalid = Asset("bad/id",
    new StorageDefault("a", Value<IntStorageValue, int>(1)),
    new StorageDefault("a", Value<IntStorageValue, int>(2)),
    new StorageDefault("b", null!));
Set(invalid, "_version", 3);
Set(invalid, "_migrations", new List<StorageMigrationSet> { new(1), new(1), new(3) });
var problems = invalid.Validate();
Check(problems.Count == 5,"Validation reports id, duplicate and empty defaults, duplicate and out-of-range migrations");
Check(invalid.TryGetDefault("a", out var first) && (int)first == 1, "The first of duplicate defaults wins");
Check(settings.Validate().Count == 0, "A valid asset has no problems");
Check(Asset("x", Array.Empty<StorageDefault>()).Kind == StorageKind.Local, "Default kind is local");
var platform = Asset("p", Array.Empty<StorageDefault>());
Set(platform, "_scope", StorageScope.Platform);
Set(platform, "_kind", StorageKind.Cloud);
Check(platform.Kind == StorageKind.Local, "Platform storages are always local");

// ---- Platform overrides ----
PlatformProfile Profile(string name, PlatformProfile? parent = null)
{
    var profile = ScriptableObject.CreateInstance<PlatformProfile>();
    profile.name = name;
    Set(profile, "_parent", parent);
    return profile;
}
var pc = Profile("PC");
var steam = Profile("PC-Steam", pc);
var console = Profile("Console");
var overridden = Asset("overridden",
    new StorageDefault("volume", Value<FloatStorageValue, float>(0.8f)),
    new StorageDefault("mode", Value<TestModeStorageValue, TestMode>(TestMode.Windowed)),
    new StorageDefault("name", Value<StringStorageValue, string>("Player")));
Set(overridden, "_overrides", new List<StorageDefaultOverride>
{
    new(pc, new StorageDefault("mode", Value<TestModeStorageValue, TestMode>(TestMode.Fullscreen)),
        new StorageDefault("name", Value<StringStorageValue, string>("PC player"))),
    new(steam, new StorageDefault("name", Value<StringStorageValue, string>("Steam player"))),
    new(console, new StorageDefault("volume", Value<FloatStorageValue, float>(0.5f)))
});
Check(overridden.Validate().Count == 0, "Valid overrides pass validation");
var onSteam = new KeyValueStorage("o", overridden.ForProfile(steam), serializer);
Check(onSteam.Get<string>("name") == "Steam player", "The profile's own override wins");
Check(onSteam.Get<TestMode>("mode") == TestMode.Fullscreen, "A parent's override applies when the profile has none");
Check(onSteam.Get<float>("volume") == 0.8f, "Keys without overrides fall back to the common default");
var onConsole = new KeyValueStorage("o", overridden.ForProfile(console), serializer);
Check(onConsole.Get<float>("volume") == 0.5f && onConsole.Get<string>("name") == "Player", "Another profile sees only its own overrides");
Check(new KeyValueStorage("o", overridden.ForProfile(null), serializer).Get<string>("name") == "Player", "Without a profile only common defaults apply");
onSteam.Set("name", "Chosen");
Check(onSteam.Get<string>("name") == "Chosen", "A stored value wins over every default");

var badOverrides = Asset("bad", new StorageDefault("volume", Value<FloatStorageValue, float>(1f)));
Set(badOverrides, "_overrides", new List<StorageDefaultOverride>
{
    new(console, new StorageDefault("missing", Value<IntStorageValue, int>(1))),
    new(console, new StorageDefault("volume", null!)),
    new()
});
Check(badOverrides.Validate().Count == 4, "Overrides of unknown keys, empty values, repeated and missing profiles are reported");
var loopA = Profile("A");
var loopB = Profile("B", loopA);
Set(loopA, "_parent", loopB);
Check(PlatformProfile.HasParentCycle(loopA) && PlatformProfile.Chain(loopA).Count() == 2, "A parent cycle is detected and does not hang lookups");

// ---- File format ----
var envelope = new StorageEnvelope
{
    Guid = Guid.NewGuid(), Revision = 5, BaseRevision = 3, Timestamp = 1_800_000_000, Version = 2,
    Data = JObject.Parse("{\"volume\":0.5,\"mode\":\"Windowed\"}")
};
var encoded = StorageFormat.Encode(envelope);
var decodedFile = StorageFormat.Decode(encoded);
Check(encoded[0] == (byte)'{', "Encoded file is plain JSON without BOM");
Check(decodedFile.Status == StorageDecodeStatus.Ok && decodedFile.Envelope!.Guid == envelope.Guid &&
      decodedFile.Envelope.Revision == 5 && decodedFile.Envelope.BaseRevision == 3 &&
      decodedFile.Envelope.Timestamp == 1_800_000_000 && decodedFile.Envelope.Version == 2 &&
      JToken.DeepEquals(decodedFile.Envelope.Data, envelope.Data), "Envelope round trip keeps every header field and the data");
Check(StorageFormat.Decode(encoded[..(encoded.Length / 2)]).Status == StorageDecodeStatus.Corrupt, "A truncated file is corrupt");
Check(StorageFormat.Decode(System.Text.Encoding.UTF8.GetBytes("{\"format\":\"Other\"}")).Status == StorageDecodeStatus.Corrupt,
    "A foreign JSON file is corrupt");
var oddTypes = JObject.Parse(System.Text.Encoding.UTF8.GetString(encoded));
oddTypes["guid"] = new JObject();
Check(StorageFormat.Decode(System.Text.Encoding.UTF8.GetBytes(oddTypes.ToString())).Status == StorageDecodeStatus.Corrupt &&
      StorageFormat.Decode(System.Text.Encoding.UTF8.GetBytes("{\"format\":[1]}")).Status == StorageDecodeStatus.Corrupt,
    "Header fields of the wrong JSON type are corrupt, not an exception");
var badHeader = JObject.Parse(System.Text.Encoding.UTF8.GetString(encoded));
badHeader["baseRevision"] = 9;
Check(StorageFormat.Decode(System.Text.Encoding.UTF8.GetBytes(badHeader.ToString())).Status == StorageDecodeStatus.Corrupt,
    "A base revision above the revision is corrupt");
var future = JObject.Parse(System.Text.Encoding.UTF8.GetString(encoded));
future["container"] = StorageFormat.ContainerVersion + 1;
Check(StorageFormat.Decode(System.Text.Encoding.UTF8.GetBytes(future.ToString())).Status == StorageDecodeStatus.UnsupportedContainer,
    "A newer container is reported, not treated as corrupt");

// ---- Files: atomic writes, backups, quarantine ----
var plain = new StorageCodec(null, false);
var root = Path.Combine(Path.GetTempPath(), "FrozenBoxSaveSystemTests", Guid.NewGuid().ToString("N"));
var file = Path.Combine(root, "nested", "settings.json");
var noMigrations = new List<StorageMigrationSet>();
StorageEnvelope Copy(long revision) => new() { Guid = envelope.Guid, Revision = revision, Version = 2, Data = new JObject { ["r"] = revision } };
long Revision(StorageLoadResult result) => (long)result.Envelope!.Data["r"]!;
try
{
    Check(StorageLoader.LoadFile(file, plain, 2, noMigrations, serializer).Status == StorageLoadStatus.Missing, "No file loads as missing");
    StorageFiles.Write(file, StorageFormat.Encode(Copy(1)));
    Check(File.Exists(file) && !File.Exists(file + ".bak") && !File.Exists(file + ".tmp"), "The first write creates the file without a backup");
    StorageFiles.Write(file, StorageFormat.Encode(Copy(2)));
    var loaded = StorageLoader.LoadFile(file, plain, 2, noMigrations, serializer);
    Check(loaded.Status == StorageLoadStatus.Loaded && Revision(loaded) == 2 && !loaded.Migrated, "The latest write is loaded");
    Check(StorageFormat.Decode(File.ReadAllBytes(file + ".bak")).Envelope!.Revision == 1, "The previous copy is kept as the backup");

    File.WriteAllText(file + ".tmp", "partial");
    Check(StorageLoader.LoadFile(file, plain, 2, noMigrations, serializer).Status == StorageLoadStatus.Loaded, "A leftover temp file is ignored");

    File.WriteAllText(file, "{ damaged");
    var restored = StorageLoader.LoadFile(file, plain, 2, noMigrations, serializer);
    var quarantined = Directory.GetFiles(Path.GetDirectoryName(file)!, "settings.json.corrupt-*");
    Check(restored.Status == StorageLoadStatus.RestoredFromBackup && Revision(restored) == 1 && !File.Exists(file),
        "A damaged file is moved aside and the backup is loaded");
    Check(quarantined.Length == 1 && File.ReadAllText(quarantined[0]) == "{ damaged", "The damaged copy is kept untouched");
    StorageFiles.Write(file, StorageFormat.Encode(Copy(3)));
    Check(Revision(StorageLoader.LoadFile(file, plain, 2, noMigrations, serializer)) == 3 &&
          StorageFormat.Decode(File.ReadAllBytes(file + ".bak")).Envelope!.Revision == 1, "Saving after a restore keeps the backup");

    File.WriteAllText(file, "x");
    File.WriteAllText(file + ".bak", "y");
    var corrupt = StorageLoader.LoadFile(file, plain, 2, noMigrations, serializer);
    Check(corrupt.Status == StorageLoadStatus.Corrupt && corrupt.Envelope == null && !File.Exists(file) && !File.Exists(file + ".bak"),
        "When the file and its backup are both unreadable, defaults apply");
    Check(Directory.GetFiles(Path.GetDirectoryName(file)!, "settings.json*.corrupt-*").Length == 3, "Every unreadable copy is kept aside");

    File.WriteAllBytes(file + ".bak", StorageFormat.Encode(Copy(4)));
    var fromBackup = StorageLoader.LoadFile(file, plain, 2, noMigrations, serializer);
    Check(fromBackup.Status == StorageLoadStatus.RestoredFromBackup && Revision(fromBackup) == 4,
        "A backup without its file (crash during replace) is loaded");

    File.WriteAllBytes(file, StorageFormat.Encode(Copy(5)));
    var newer = StorageLoader.LoadFile(file, plain, 1, noMigrations, serializer);
    Check(newer.Status == StorageLoadStatus.FutureVersion && newer.IsReadOnly && Revision(newer) == 5,
        "Data from a newer version is readable but read-only");
    File.WriteAllText(file, future.ToString());
    var newerContainer = StorageLoader.LoadFile(file, plain, 2, noMigrations, serializer);
    Check(newerContainer.Status == StorageLoadStatus.FutureVersion && newerContainer.Envelope == null && File.Exists(file),
        "A newer container is left in place and read-only");

    StorageFiles.Delete(file);
    Check(!File.Exists(file) && !File.Exists(file + ".bak") &&
          Directory.GetFiles(Path.GetDirectoryName(file)!, "*.corrupt-*").Length == 3, "Delete removes the file and backup but keeps quarantined copies");
}
finally
{
    if (Directory.Exists(root)) Directory.Delete(root, true);
}

// ---- Encryption ----
var alice = new StorageCodec("steam_1", true);
var aliceReader = new StorageCodec("steam_1", false);
var bob = new StorageCodec("steam_2", true);
var platformCodec = new StorageCodec(null, true);
var secretEnvelope = Copy(9);
var sealedBytes = alice.Encode(secretEnvelope);
Check(StorageCipher.IsEncrypted(sealedBytes) && !System.Text.Encoding.UTF8.GetString(sealedBytes).Contains("\"r\""),
    "An encrypted copy hides the JSON");
var opened = alice.Decode(sealedBytes);
Check(opened.Status == StorageDecodeStatus.Ok && opened.Envelope!.Revision == 9 && (long)opened.Envelope.Data["r"]! == 9,
    "An encrypted copy round-trips");
Check(aliceReader.Decode(sealedBytes).Status == StorageDecodeStatus.Ok, "A build without the define still reads encrypted copies");
Check(alice.Decode(StorageFormat.Encode(secretEnvelope)).Status == StorageDecodeStatus.Ok, "A build with encryption still reads plain copies");
Check(!sealedBytes.SequenceEqual(alice.Encode(secretEnvelope)), "Every write uses a fresh IV");
Check(bob.Decode(sealedBytes).Status == StorageDecodeStatus.Corrupt, "Another user's key cannot open the copy");
Check(platformCodec.Decode(sealedBytes).Status == StorageDecodeStatus.Corrupt &&
      platformCodec.Decode(platformCodec.Encode(secretEnvelope)).Status == StorageDecodeStatus.Ok, "Platform storages use their own key");
for (var offset = 0; offset < sealedBytes.Length; offset += 7)
{
    var tampered = (byte[])sealedBytes.Clone();
    tampered[offset] ^= 0x40;
    var status = alice.Decode(tampered).Status;
    if (status == StorageDecodeStatus.Ok) throw new Exception($"FAIL tampered byte {offset} was accepted");
}
Console.WriteLine("PASS Changing any byte of an encrypted copy is detected");
var newerKey = (byte[])sealedBytes.Clone();
newerKey[5] = 200;
Check(alice.Decode(newerKey).Status == StorageDecodeStatus.UnsupportedContainer, "An unknown key version is left alone, not treated as damage");
Check(alice.Decode(sealedBytes[..30]).Status == StorageDecodeStatus.Corrupt, "A truncated encrypted copy is corrupt");
var encryptedRoot = Path.Combine(Path.GetTempPath(), "FrozenBoxSaveSystemTests", Guid.NewGuid().ToString("N"));
try
{
    var encryptedFile = Path.Combine(encryptedRoot, "secret.json");
    StorageFiles.Write(encryptedFile, alice.Encode(secretEnvelope));
    Check(StorageLoader.LoadFile(encryptedFile, alice, 2, noMigrations, serializer).Status == StorageLoadStatus.Loaded,
        "The loader reads an encrypted file");
    var foreign = StorageLoader.LoadFile(encryptedFile, bob, 2, noMigrations, serializer);
    Check(foreign.Status == StorageLoadStatus.Corrupt && Directory.GetFiles(encryptedRoot, "secret.json.corrupt-*").Length == 1,
        "A file moved in from another account is set aside, not overwritten");
}
finally
{
    if (Directory.Exists(encryptedRoot)) Directory.Delete(encryptedRoot, true);
}

// ---- Migrations ----
var migrations = new List<StorageMigrationSet>
{
    new(1, new RenameKeyMigration("vol", "volume"), new RemoveKeyMigration("legacy"),
        new SetValueMigration("mode", new StringStorageValue { Value = "Windowed" })),
    new(3, new ScaleMigration("volume", 0.5))
};
var old = new StorageEnvelope { Guid = envelope.Guid, Revision = 7, Version = 1, Data = JObject.Parse("{\"vol\":0.8,\"legacy\":1,\"mode\":\"Fullscreen\"}") };
var migrated = StorageLoader.LoadBytes(StorageFormat.Encode(old), plain, 4, migrations, serializer);
Check(migrated.Status == StorageLoadStatus.Loaded && migrated.Migrated && migrated.Envelope!.Version == 4, "Data is upgraded to the asset version");
Check(Math.Abs((double)migrated.Envelope.Data["volume"]! - 0.4) < 1e-9 && !migrated.Envelope.Data.ContainsKey("vol") &&
      !migrated.Envelope.Data.ContainsKey("legacy") && (string)migrated.Envelope.Data["mode"]! == "Fullscreen",
    "Rename, remove, keep-existing set and a code migration apply in order; a version without a set is skipped");
Check(migrated.Envelope.Revision == 7 && migrated.Envelope.Guid == envelope.Guid, "Migration keeps the copy identity");
var broken = new List<StorageMigrationSet> { new(1, new SetValueMigration()) };
var failed = StorageLoader.LoadBytes(StorageFormat.Encode(old), plain, 2, broken, serializer);
Check(failed.Status == StorageLoadStatus.MigrationFailed && failed.IsReadOnly && failed.Envelope == null, "A failing migration makes the storage read-only");

// ---- Paths ----
Check(StoragePaths.GetPath("R", StorageScope.Platform, StorageKind.Cloud, "a", "u") == Path.Combine("R", "Platform", "a.json"),
    "Platform storages ignore the user");
Check(StoragePaths.GetPath("R", StorageScope.User, StorageKind.Cloud, "a", "steam_1") == Path.Combine("R", "Users", "steam_1", "a.json") &&
      StoragePaths.GetPath("R", StorageScope.User, StorageKind.Temporary, "a", "steam_1") == Path.Combine("R", "Users", "steam_1", "Temp", "a.json"),
    "User storages live under the user, temporary ones in its Temp folder");

// ---- Cloud sync rule ----
var line = Guid.NewGuid();
StorageEnvelope At(long revision, long baseRevision, Guid? guid = null) =>
    new() { Guid = guid ?? line, Revision = revision, BaseRevision = baseRevision, Version = 1, Timestamp = revision };
Check(StorageSync.Decide(null, null) == StorageSyncAction.UseDefaults, "No copies: defaults, nothing written");
Check(StorageSync.Decide(At(3, 3), null) == StorageSyncAction.UploadLocal, "Only a local copy: upload it");
Check(StorageSync.Decide(null, At(3, 3)) == StorageSyncAction.TakeCloud, "Only a cloud copy (new machine): take it");
Check(StorageSync.Decide(At(5, 5), At(5, 5)) == StorageSyncAction.KeepLocal, "Unchanged on both sides: keep");
Check(StorageSync.Decide(At(6, 5), At(5, 5)) == StorageSyncAction.UploadLocal, "Changed here only: upload");
Check(StorageSync.Decide(At(5, 5), At(7, 7)) == StorageSyncAction.TakeCloud, "Changed on another machine only: take the cloud copy");
Check(StorageSync.Decide(At(6, 5), At(6, 6)) == StorageSyncAction.Conflict,
    "Both machines played from the same base (offline on two PCs): conflict, whatever the timestamps");
Check(StorageSync.Decide(At(9, 5), At(6, 6)) == StorageSyncAction.Conflict, "A newer local revision does not win a conflict");
Check(StorageSync.Decide(At(5, 5), At(5, 5, Guid.NewGuid())) == StorageSyncAction.Conflict, "Different lines of saves: conflict");
var adopted = StorageSync.AdoptCloud(At(7, 2));
Check(adopted.Revision == 7 && adopted.BaseRevision == 7, "An adopted cloud copy is in sync");
var kept = StorageSync.KeepLocalOver(At(6, 5), At(8, 8));
Check(kept.Revision == 9 && kept.BaseRevision == 8 && StorageSync.Decide(kept, At(8, 8)) == StorageSyncAction.UploadLocal,
    "Keeping the local copy moves past the cloud and retries the upload without a new conflict");
var otherLine = At(8, 8, Guid.NewGuid());
var keptOther = StorageSync.KeepLocalOver(At(6, 5), otherLine);
Check(keptOther.Guid == otherLine.Guid && keptOther.Revision == 9 && StorageSync.Decide(keptOther, otherLine) == StorageSyncAction.UploadLocal,
    "Keeping the local copy over another line joins that line, so a failed upload is not asked about again");
var uploadedKept = StorageSync.AdoptCloud(keptOther);
Check(StorageSync.Decide(At(5, 5, otherLine.Guid), uploadedKept) == StorageSyncAction.TakeCloud,
    "Another machine on that line takes the kept copy without a conflict");

Console.WriteLine("All save-system checks passed.");

public sealed class ScaleMigration(string key, double factor) : IStorageMigration
{
    public void Apply(JObject data, Newtonsoft.Json.JsonSerializer serializer)
    {
        if (data[key] is { } value) data[key] = (double)value * factor;
    }
}

public enum TestMode { Fullscreen, Windowed }

[Serializable] public sealed class TestModeStorageValue : EnumStorageValue<TestMode> { }

public sealed class Loadout
{
    public int[] Slots = Array.Empty<int>();
    public string Label = "";
}
