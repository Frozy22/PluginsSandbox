#if HAS_NETCODE_GO
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrozenBox.TagsSystem.Networking
{
    /// <summary>
    /// <see cref="NetworkTagsComponent"/> listed in <see cref="TaggedObjects"/> while spawned: registered after the
    /// network state is applied and unregistered before the tags are reset. Subclasses must call the base methods.
    /// </summary>
    [AddComponentMenu("FrozenBox/Tags/Net Tagged Object")]
    public class NetTaggedObject : NetworkTagsComponent, ITaggedObject
    {
        [SerializeField] private Component[] _attachedComponents = Array.Empty<Component>();

        public IEnumerable<Component> GetAttachedComponents() => _attachedComponents;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            TaggedObjects.Register(this);
        }

        public override void OnNetworkDespawn()
        {
            TaggedObjects.Unregister(this);
            base.OnNetworkDespawn();
        }

        public override void OnDestroy()
        {
            TaggedObjects.Unregister(this);
            base.OnDestroy();
        }
    }
}
#endif
