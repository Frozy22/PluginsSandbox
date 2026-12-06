#if HAS_NETCODE_GO
using FrozenBox.TagsSystem.Networking;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;

namespace FrozenBox.TagsSystem.Tests
{
    public class NetworkTagsTests : TagsFixture
    {
        [Test]
        public void Snapshot_RoundTripsThroughNetworkBuffers()
        {
            var snapshot = new NetworkTagsSnapshot
            {
                Flags = new NetFlagsHandle[] { Set(Dot, Stun), new FlagsHandle(new TagsSourceId(77), TagMask256.Bit(255)) },
            };

            using var writer = new FastBufferWriter(1024, Allocator.Temp);
            writer.WriteNetworkSerializable(snapshot);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out NetworkTagsSnapshot copy);

            Assert.AreEqual(snapshot, copy);
            Assert.AreEqual(Set(Dot, Stun), (FlagsHandle)copy.Flags[0]);
            Assert.IsTrue(((FlagsHandle)copy.Flags[1]).Mask.HasBit(255));
        }

        [Test]
        public void NetTagHandle_RestoresSubtreeFromLoadedSource()
        {
            NetTagHandle net = Fire;
            TagHandle restored = net;

            Assert.AreEqual(Fire, restored);
            Assert.AreEqual(Fire.Subtree, restored.Subtree);
        }

        [Test]
        public void NetTagHandle_OfUnknownSource_KeepsIdentity()
        {
            TagHandle restored = new NetTagHandle { Source = 0xBADu, Index = 9 };

            Assert.IsTrue(restored.IsValid);
            Assert.AreEqual(9, restored.Index);
            Assert.AreEqual(TagMask256.Bit(9), restored.Subtree);
            Assert.IsFalse(((TagHandle)default(NetTagHandle)).IsValid);
        }
    }
}
#endif
