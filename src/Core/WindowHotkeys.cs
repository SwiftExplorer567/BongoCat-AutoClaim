using System.Runtime.InteropServices;

namespace BongoCatAutoClaim.Core;

internal sealed class WindowHotkeys : IDisposable
{
    private const uint HotkeyMessage = 0x0312;
    private const uint DpiChanged = 0x02E0;
    private const uint DisplayChanged = 0x007E;
    private const uint Modifiers = 0x0002 | 0x0004 | 0x4000;
    private const uint FirstFunctionKey = 0x70;
    private const int ShowId = 1;
    private const int ToggleId = 2;
    private readonly nint _window;
    private readonly SubclassProc _callback;
    private readonly Action<bool> _activated;
    private readonly Action _displayChanged;
    private readonly bool _attached;
    private int _show;
    private int _toggle;

    public WindowHotkeys(nint window, Action<bool> activated, Action displayChanged)
    {
        _window = window;
        _activated = activated;
        _displayChanged = displayChanged;
        _callback = OnMessage;
        _attached = SetWindowSubclass(window, _callback, 1, 0);
        if (!_attached) Log.Write("Could not attach the shortcut handler to the app window.");
    }

    public static bool IsSupportedKey(int key) => key == 0 || key is >= 6 and <= 11;

    public bool Set(bool showWindow, int key)
    {
        if (!IsSupportedKey(key)) return false;
        int id = showWindow ? ShowId : ToggleId;
        ref int registered = ref (showWindow ? ref _show : ref _toggle);

        if (key == registered) return true;
        if (!_attached || (key != 0 && key == (showWindow ? _toggle : _show))) return false;

        int previous = registered;
        if (previous != 0) UnregisterHotKey(_window, id);
        registered = 0;

        if (key == 0) return true;
        if (RegisterHotKey(_window, id, Modifiers, FirstFunctionKey + (uint)key - 1))
        {
            registered = key;
            return true;
        }

        Log.Write($"Could not register Ctrl+Shift+F{key} (Windows error {Marshal.GetLastWin32Error()}).");
        if (previous != 0 && RegisterHotKey(_window, id, Modifiers, FirstFunctionKey + (uint)previous - 1))
        {
            registered = previous;
        }
        return false;
    }

    public int Get(bool showWindow) => showWindow ? _show : _toggle;

    private nint OnMessage(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data)
    {
        if (message == HotkeyMessage && (wParam == ShowId && _show != 0 || wParam == ToggleId && _toggle != 0))
        {
            _activated(wParam == ShowId);
            return 0;
        }

        nint result = DefSubclassProc(window, message, wParam, lParam);
        if (message is DpiChanged or DisplayChanged) _displayChanged();
        return result;
    }

    public void Dispose()
    {
        if (!_attached) return;
        if (_show != 0) UnregisterHotKey(_window, ShowId);
        if (_toggle != 0) UnregisterHotKey(_window, ToggleId);
        RemoveWindowSubclass(_window, _callback, 1);
    }

    private delegate nint SubclassProc(nint window, uint message, nuint wParam, nint lParam, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(nint window, SubclassProc callback, nuint id, nuint data);

    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(nint window, SubclassProc callback, nuint id);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);
}
