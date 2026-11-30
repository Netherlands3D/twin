#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine;

namespace Netherlands3D.Cursor
{
    internal class WindowsCursorUpdater : MonoBehaviour
    {
        private static PointerStyle.Style current = PointerStyle.Style.AUTO;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            var go = new GameObject("WindowsCursorUpdater");
            DontDestroyOnLoad(go);
            go.AddComponent<WindowsCursorUpdater>();
        }

        public static void Set(PointerStyle.Style style)
        {
            current = style;
        }

        private void LateUpdate()
        {
            if (current == PointerStyle.Style.AUTO) return;
            WindowsCursor.ApplyNative(current);
        }
    }
}
#endif