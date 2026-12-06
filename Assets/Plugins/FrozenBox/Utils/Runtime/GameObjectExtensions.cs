using UnityEngine;

namespace FrozenBox.Utils.Runtime
{
    public static class GameObjectExtensions
    {
        public static void TryStopCoroutine(this MonoBehaviour component, ref Coroutine? coroutine)
        {
            if (coroutine == null) return;
            component.StopCoroutine(coroutine);
            coroutine = null;
        }
    }
}