#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Netherlands3D.Cursor
{
    internal class WindowsCursorUpdater : MonoBehaviour
    {
        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
        private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private const int GWLP_WNDPROC = -4;
        private const uint WM_SETCURSOR = 0x0020;
        private const int HTCLIENT = 1;

        private static PointerStyle.Style current = PointerStyle.Style.AUTO;
        private static IntPtr hwnd = IntPtr.Zero;
        private static IntPtr oldProc = IntPtr.Zero;
        private static WndProcDelegate newProc; // keep a reference so it is not garbage collected

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
#if !UNITY_EDITOR
            var go = new GameObject("WindowsCursorUpdater");
            DontDestroyOnLoad(go);
            go.AddComponent<WindowsCursorUpdater>();
#endif
        }

        public static void Set(PointerStyle.Style style)
        {
            current = style;
        }

        private void Update()
        {
            // The window may not exist yet in the first frame, so keep trying until we have it
            if (hwnd != IntPtr.Zero) return;

            hwnd = GetActiveWindow();
            if (hwnd == IntPtr.Zero) return;

            newProc = WndProc;
            oldProc = SetWindowLongPtr(hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(newProc));
        }

        private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_SETCURSOR && current != PointerStyle.Style.AUTO)
            {
                int hitTest = (int)(lParam.ToInt64() & 0xFFFF);
                if (hitTest == HTCLIENT)
                {
                    WindowsCursor.ApplyNative(current);
                    return (IntPtr)1; // we handled it, Unity does not get to change it
                }
            }

            return CallWindowProc(oldProc, hWnd, msg, wParam, lParam);
        }

        private void OnDestroy()
        {
            if (hwnd != IntPtr.Zero && oldProc != IntPtr.Zero)
            {
                SetWindowLongPtr(hwnd, GWLP_WNDPROC, oldProc);
                hwnd = IntPtr.Zero;
                oldProc = IntPtr.Zero;
            }
        }
    }
}
#endif