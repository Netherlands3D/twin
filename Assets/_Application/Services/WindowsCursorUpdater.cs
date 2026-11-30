
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN

using System;
using System.Runtime.InteropServices;
using Netherlands3D.Cursor;
using UnityEngine;

public class WindowsCursorUpdater : MonoBehaviour
{
    private const int GWLP_WNDPROC = -4;
    private const uint WM_SETCURSOR = 0x0020;

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(
        IntPtr hWnd,
        int nIndex,
        IntPtr dwNewLong
    );

    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
    private static extern IntPtr CallWindowProc(
        IntPtr lpPrevWndFunc,
        IntPtr hWnd,
        uint msg,
        IntPtr wParam,
        IntPtr lParam
    );

    [DllImport("kernel32.dll")]
    private static extern void SetLastError(uint dwErrCode);

    private delegate IntPtr WndProcDelegate(
        IntPtr hWnd,
        uint msg,
        IntPtr wParam,
        IntPtr lParam
    );

    private static PointerStyle.Style current = PointerStyle.Style.AUTO;

    private static IntPtr hwnd = IntPtr.Zero;
    private static IntPtr oldProc = IntPtr.Zero;

    private static WndProcDelegate newProc;
    private static WindowsCursorUpdater instance;

    private static bool loggedCursorMessage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        if (instance != null)
            return;

        GameObject go = new GameObject("WindowsCursorUpdater");

        instance = go.AddComponent<WindowsCursorUpdater>();

        DontDestroyOnLoad(go);
    }

    public static void Set(PointerStyle.Style style)
    {
        current = style;

        WindowsCursor.ApplyNative(style);
    }

    private void Update()
    {
        if (hwnd == IntPtr.Zero)
        {
            InstallHook();
        }
    }

    private void InstallHook()
    {
        IntPtr window = GetActiveWindow();

        if (window == IntPtr.Zero)
            return;

        newProc = WndProcMethod;

        IntPtr newProcPtr = Marshal.GetFunctionPointerForDelegate(newProc);

        SetLastError(0);

        IntPtr previousProc = SetWindowLongPtr(
            window,
            GWLP_WNDPROC,
            newProcPtr
        );

        if (previousProc == IntPtr.Zero)
        {
            int error = Marshal.GetLastWin32Error();

            Debug.LogError(
                "WindowsCursorUpdater: Failed to install hook. Error: " + error
            );

            return;
        }

        hwnd = window;
        oldProc = previousProc;

        Debug.LogError(
            "WindowsCursorUpdater: Hook installed. HWND: " + hwnd
        );
    }

    
    private static IntPtr WndProcMethod(
        IntPtr hWnd,
        uint msg,
        IntPtr wParam,
        IntPtr lParam)
    {
        IntPtr result = CallWindowProc(
            oldProc,
            hWnd,
            msg,
            wParam,
            lParam
        );

        if (current != PointerStyle.Style.AUTO &&
            (msg == WM_SETCURSOR || msg == 0x0200))
        {
            WindowsCursor.ApplyNative(current);
        }

        return result;
    }


    private void OnDestroy()
    {
        if (hwnd != IntPtr.Zero && oldProc != IntPtr.Zero)
        {
            SetWindowLongPtr(
                hwnd,
                GWLP_WNDPROC,
                oldProc
            );
        }

        hwnd = IntPtr.Zero;
        oldProc = IntPtr.Zero;
        newProc = null;

        loggedCursorMessage = false;

        if (instance == this)
        {
            instance = null;
        }
    }
}

#endif
