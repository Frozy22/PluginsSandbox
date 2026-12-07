using System.Reflection;
using FrozenBox.StatsSystem;
using FrozenBox.StatsSystem.Network;
using Unity.Netcode;
using UnityEngine;

static void Check(bool condition, string name) { if (!condition) throw new Exception(name); Console.WriteLine("PASS " + name); }
static void Set(object instance, string field, object value) => instance.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);
static T Get<T>(object instance, string field) => (T)instance.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)!;
static StatModifier Modifier(float value, StatModifierType type = StatModifierType.PercentMultiply)
{
    object boxed = new StatModifier(); Set(boxed, "_value", value); Set(boxed, "_type", type); Set(boxed, "_order", (int)type); return (StatModifier)boxed;
}
static NetworkStatsSnapshot RoundTrip(NetworkStatsSnapshot value)
{
    var wire = new Wire(); value.NetworkSerialize(new BufferSerializer<Wire>(wire, false));
    var copy = default(NetworkStatsSnapshot); copy.NetworkSerialize(new BufferSerializer<Wire>(wire, true)); return copy;
}

var asset = new StatAsset { name = "Jump" };
Set(asset, "_valueRange", new FrozenBox.Utils.FloatRange { Min = 0, Max = 100 });
Stats Create() => new(new Dictionary<StatAsset, Stat> { [asset] = new Stat(10, asset) });
var server = Create(); var client = Create();
var debuffId = GUID.Generate(); var equipmentId = GUID.Generate();
var debuff = Modifier(0.2f); var equipment = Modifier(5, StatModifierType.Flat);
var initial = NetworkStatsSnapshot.Capture(server, 1);
client.Get(asset).AddModifier(debuffId, debuff);
Check(client.Get(asset).CurrentValue == 2 && server.Get(asset).CurrentValue == 10, "Divergent local edit leaves the source untouched");
server.Get(asset).AddModifier(debuffId, debuff);
var accepted = NetworkStatsSnapshot.Capture(server, 2);
accepted.ApplyTo(client); accepted.ApplyTo(client);
Check(client.Get(asset).Modifiers.Count == 1 && client.Get(asset).CurrentValue == 2, "Applying a snapshot is idempotent and never stacks a modifier");
server.Get(asset).AddModifier(equipmentId, equipment);
NetworkStatsSnapshot.Capture(server, 3).ApplyTo(client);
Check(client.Get(asset).Modifiers.Count == 2 && client.Get(asset).CurrentValue == 3, "Other authority modifiers survive snapshot application");
client.Get(asset).TryRemoveModifier(debuffId);
Check(client.Get(asset).CurrentValue == 15, "Local modifier removal applies immediately");
NetworkStatsSnapshot.Capture(server, 4).ApplyTo(client);
Check(client.Get(asset).CurrentValue == 3, "Snapshot restores a modifier the authority still has");
server.Get(asset).TryRemoveModifier(debuffId);
NetworkStatsSnapshot.Capture(server, 5).ApplyTo(client);
Check(client.Get(asset).Modifiers.Count == 1 && client.Get(asset).CurrentValue == 15, "Authority modifier removal preserves equipment");
client.Get(asset).AddModifier(debuffId, debuff);
NetworkStatsSnapshot.Capture(server, 6).ApplyTo(client);
Check(!client.Get(asset).HasModifier(debuffId), "Snapshot removes a modifier the authority does not have");
server.Get(asset).BaseValue = 20;
var latest = NetworkStatsSnapshot.Capture(server, 7);
latest.ApplyTo(client);
Check(client.Get(asset).BaseValue == 20 && client.Get(asset).CurrentValue == 25, "Base value changes reconcile with modifiers");
server.Get(asset).TryRemoveModifier(equipmentId); server.Get(asset).AddModifier(equipmentId, Modifier(7, StatModifierType.Flat));
var replaced = NetworkStatsSnapshot.Capture(server, 8); replaced.ApplyTo(client);
Check(client.Get(asset).CurrentValue == 27 && client.Get(asset).Modifiers.Count == 1, "Changed modifier with the same GUID replaces its old value");
var decoded = RoundTrip(replaced);
Check(decoded.Equals(replaced) && !ReferenceEquals(decoded.Stats, replaced.Stats) && !ReferenceEquals(decoded.Modifiers, replaced.Modifiers), "Snapshot serialization round trip copies arrays");
var lateJoiner = Create(); decoded.ApplyTo(lateJoiner);
Check(lateJoiner.Get(asset).CurrentValue == 27, "Late joiner receives base values and all modifiers");
initial.ApplyTo(client);
Check(client.Get(asset).Modifiers.Count == 0 && client.Get(asset).CurrentValue == 10, "Despawn reset clears all modifiers without replacing stat objects");
var nextRevision = initial; nextRevision.Revision++;
Check(!initial.Equals(nextRevision), "Revision change makes snapshots unequal");

NetworkStatsSnapshot.RegisterDeltaSerialization();
static NetworkStatsSnapshot DeltaRoundTrip(NetworkStatsSnapshot before, NetworkStatsSnapshot after, out Wire wire)
{
    wire = new Wire();
    UserNetworkVariableSerialization<NetworkStatsSnapshot>.WriteDelta!(new FastBufferWriter(wire), after, before);
    var copy = before;
    UserNetworkVariableSerialization<NetworkStatsSnapshot>.ReadDelta!(new FastBufferReader(wire), ref copy);
    Check(wire.Position == wire.Values.Count, "Delta reader consumes exactly the written payload");
    return copy;
}
static bool SameContent(NetworkStatsSnapshot a, NetworkStatsSnapshot b) => a.Revision == b.Revision
    && a.Stats!.Length == b.Stats!.Length && a.Stats.All(item => b.Stats.Contains(item))
    && a.Modifiers!.Length == b.Modifiers!.Length && a.Modifiers.All(item => b.Modifiers.Contains(item));

var deltaCopy = DeltaRoundTrip(initial, accepted, out var additionWire);
Check(SameContent(deltaCopy, accepted) && (int)additionWire.Values[1]! == 0
    && (int)additionWire.Values[3]! == 1, "Adding one modifier sends no unchanged base values");
var baseOnly = accepted;
baseOnly.Stats = (NetworkStatsSnapshot.StatData[])accepted.Stats!.Clone();
baseOnly.Stats[0].BaseValue = 30;
baseOnly.Revision++;
deltaCopy = DeltaRoundTrip(accepted, baseOnly, out var baseWire);
Check(SameContent(deltaCopy, baseOnly) && (int)baseWire.Values[1]! == 1
    && (int)baseWire.Values[5]! == 0, "Base change sends one base value and no unchanged modifiers");
deltaCopy = DeltaRoundTrip(accepted, nextRevision, out var removalWire);
Check(SameContent(deltaCopy, nextRevision) && removalWire.Values.Count == 7,
    "Modifier removal sends only its stat reference and GUID");
deltaCopy = DeltaRoundTrip(initial, nextRevision, out var confirmationWire);
Check(SameContent(deltaCopy, nextRevision) && confirmationWire.Values.Count == 5,
    "Revision-only change sends only revision and four empty counts");
deltaCopy = DeltaRoundTrip(default, replaced, out _);
Check(SameContent(deltaCopy, replaced), "Delta can start from an empty baseline");
var replacement = replaced;
replacement.Modifiers = (NetworkStatsSnapshot.ModifierData[])replaced.Modifiers!.Clone();
replacement.Modifiers[0].Modifier.Value = Modifier(9, StatModifierType.Flat);
replacement.Revision++;
deltaCopy = DeltaRoundTrip(replaced, replacement, out _);
Check(SameContent(deltaCopy, replacement) && replaced.Modifiers[0].Modifier.Value.Equals(Modifier(7, StatModifierType.Flat)),
    "Same-GUID replacement leaves previous snapshot arrays untouched");
deltaCopy = DeltaRoundTrip(replacement, nextRevision, out _);
Check(SameContent(deltaCopy, nextRevision), "Consecutive deltas remove the replaced modifier");
var duplicate = default(NetworkStatsSnapshot);
UserNetworkVariableSerialization<NetworkStatsSnapshot>.DuplicateValue!(replaced, ref duplicate);
Check(SameContent(duplicate, replaced) && !ReferenceEquals(duplicate.Stats, replaced.Stats)
    && !ReferenceEquals(duplicate.Modifiers, replaced.Modifiers), "NGO baseline duplication isolates managed arrays");
var fullWire = new Wire();
UserNetworkVariableSerialization<NetworkStatsSnapshot>.WriteValue!(new FastBufferWriter(fullWire), replaced);
UserNetworkVariableSerialization<NetworkStatsSnapshot>.ReadValue!(new FastBufferReader(fullWire), out var fullCopy);
Check(SameContent(fullCopy, replaced), "Registered full serializer preserves late-join state");
var duplicateRejected = false;
client.Get(asset).AddModifier(debuffId, debuff);
try { client.Get(asset).AddModifier(debuffId, debuff); } catch (ArgumentException) { duplicateRejected = true; }
Check(duplicateRejected && client.Get(asset).Modifiers.Count == 1, "Duplicate modifier IDs cannot corrupt source collection");

NetworkStatsController Controller(bool hasAuthority)
{
    var controller = new NetworkStatsController { HasAuthority = hasAuthority };
    Set(controller, "_statsDescAsset", new StatsDescAsset { Desc = new StatsDesc { Factory = Create } });
    typeof(NetworkStatsController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(controller, null);
    controller.OnNetworkSpawn(); return controller;
}
NetworkVariable<NetworkStatsSnapshot> Variable(NetworkStatsController controller) => Get<NetworkVariable<NetworkStatsSnapshot>>(controller, "_snapshot");
var authority = Controller(true); var observer = Controller(false);
var authorityVariable = Variable(authority); var observerVariable = Variable(observer);
Check(authorityVariable.Writes == 1 && authorityVariable.Value.Revision == 1, "Authority publishes its initial snapshot on spawn");
Check(observerVariable.Writes == 0, "Observer never writes its snapshot on spawn");
authority.GetStats().Get(asset).AddModifier(debuffId, debuff);
Check(authorityVariable.Value.Modifiers!.Length == 1 && authorityVariable.Value.Revision == 2, "Authority edit publishes a new snapshot immediately");
observerVariable.Receive(authorityVariable.Value);
Check(observer.GetReadonlyStats().GetReadOnly(asset).CurrentValue == 2 && observerVariable.Writes == 1, "Observer applies the replicated snapshot without echoing it");
var observerWriteRejected = false;
try { observer.GetStats(); } catch (Exception) { observerWriteRejected = true; }
Check(observerWriteRejected && !observer.CanWrite && authority.CanWrite, "Only the authority obtains mutable stats");
var lateObserver = new NetworkStatsController { HasAuthority = false };
Set(lateObserver, "_statsDescAsset", new StatsDescAsset { Desc = new StatsDesc { Factory = Create } });
typeof(NetworkStatsController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(lateObserver, null);
Variable(lateObserver).Value = authorityVariable.Value; Variable(lateObserver).Writes = 0;
lateObserver.OnNetworkSpawn();
Check(lateObserver.GetReadonlyStats().GetReadOnly(asset).CurrentValue == 2, "Late joiner applies the current snapshot on spawn");
authority.OnNetworkDespawn(); observer.OnNetworkDespawn();
Check(observer.GetReadonlyStats().GetReadOnly(asset).Modifiers.Count == 0 && authority.GetStats().Get(asset).CurrentValue == 10, "Despawn restores descriptor state");
authority.OnNetworkSpawn();
Check(authority.GetStats().Get(asset).CurrentValue == 10, "Controller can respawn after disposing subscriptions");
Console.WriteLine("All stat/snapshot/controller tests passed. NGO transport requires Unity validation.");

var saturationController = Controller(true);
var progress = new FrozenBox.SaturationProgress();
var affector = new FrozenBox.SaturationAffectorModule { HasAuthority = true, IsSpawned = true };
Set(affector, "_jumpPowerStatAsset", asset); Set(affector, "_jumpModifierOnLose", debuff); Set(affector, "_modifierJumpPowerGuid", debuffId);
affector.Initialize(new FrozenBox.SaturationModuleContext { SaturationProgress = progress, StatsController = saturationController, Stats = saturationController.GetReadonlyStats() });
progress.Set(5);
Check(saturationController.GetReadonlyStats().GetReadOnly(asset).CurrentValue == 2, "Low saturation adds the jump debuff");
Check(Variable(saturationController).Value.Modifiers!.Length == 1, "Jump debuff replicates through the stats snapshot");
progress.Set(4);
Check(saturationController.GetReadonlyStats().GetReadOnly(asset).Modifiers.Count == 1, "Repeated low saturation never stacks the debuff");
progress.Set(15);
Check(saturationController.GetReadonlyStats().GetReadOnly(asset).CurrentValue == 10, "Saturation recovery removes the debuff");
var observerAffector = new FrozenBox.SaturationAffectorModule { HasAuthority = false, IsSpawned = true };
Set(observerAffector, "_jumpPowerStatAsset", asset); Set(observerAffector, "_jumpModifierOnLose", debuff); Set(observerAffector, "_modifierJumpPowerGuid", debuffId);
var remoteStats = Controller(false); var remoteProgress = new FrozenBox.SaturationProgress();
observerAffector.Initialize(new FrozenBox.SaturationModuleContext { SaturationProgress = remoteProgress, StatsController = remoteStats, Stats = remoteStats.GetReadonlyStats() });
remoteProgress.Set(1);
Check(remoteStats.GetReadonlyStats().GetReadOnly(asset).Modifiers.Count == 0, "Non-authority affector never edits stats");
affector.OnNetworkDespawn(); saturationController.OnNetworkDespawn(); progress.Set(0);
Check(saturationController.GetReadonlyStats().GetReadOnly(asset).Modifiers.Count == 0, "Affector unsubscribes before pooled object reuse");
Console.WriteLine("All saturation integration tests passed using standalone progress adapters.");
