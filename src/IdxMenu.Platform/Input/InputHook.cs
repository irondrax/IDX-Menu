using System.Diagnostics;
using System.Runtime.InteropServices;
using IdxMenu.Core.Models;
using IdxMenu.Platform.Interop;
using static IdxMenu.Platform.Interop.NativeMethods;

namespace IdxMenu.Platform.Input;

/// <summary>What the hook should intercept. Changed at runtime from the settings.</summary>
public sealed class InputHookOptions
{
    public volatile bool ReplaceWinKey = true;
    public volatile bool ReplaceStartButton = true;
    public volatile bool ReplaceCtrlEsc = true;
    public volatile bool Paused;
    public OriginalMenuModifier OriginalModifier = OriginalMenuModifier.Shift;
}

/// <summary>
/// Low level keyboard and mouse hooks (Start11/Open-Shell approach) running on their own thread with a
/// message loop, so a busy UI thread can never delay system input:
/// <list type="bullet">
///   <item>A lone Win key press (no other key in between) opens IDX-Menu. The key-up is replaced by
///   "mask key + Win up" so Windows does not open its own start menu, while all Win+X shortcuts keep working.</item>
///   <item>Modifier + Win (default Shift) opens the original start menu.</item>
///   <item>Left clicks on the taskbar start button are swallowed and open IDX-Menu.</item>
/// </list>
/// Events are raised on the hook thread; subscribers must marshal to their UI thread.
/// </summary>
public sealed class InputHook : IDisposable
{
    private readonly InputHookOptions _options;
    private readonly StartButtonLocator _locator;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();
    private uint _threadId;

    // Delegates must be kept alive for the lifetime of the hooks.
    private LowLevelProc? _keyboardProc;
    private LowLevelProc? _mouseProc;
    private IntPtr _keyboardHook;
    private IntPtr _mouseHook;

    // Keyboard state (only touched on the hook thread).
    private bool _winDown;
    private bool _winUsedInCombo;
    private bool _shiftDown;
    private bool _ctrlDown;
    private bool _altDown;
    private bool _swallowNextLeftUp;

    public InputHook(InputHookOptions options, StartButtonLocator locator)
    {
        _options = options;
        _locator = locator;
        _thread = new Thread(Run) { IsBackground = true, Name = "IDX input hook", Priority = ThreadPriority.Highest };
    }

    /// <summary>Win key or Ctrl+Esc pressed: toggle IDX-Menu.</summary>
    public event EventHandler? StartKeyPressed;

    /// <summary>Start button clicked: toggle IDX-Menu.</summary>
    public event EventHandler? StartButtonClicked;

    /// <summary>Modifier+Win pressed: the original start menu was requested.</summary>
    public event EventHandler? OriginalMenuRequested;

    /// <summary>True when the hooks are installed.</summary>
    public bool IsActive => _keyboardHook != IntPtr.Zero;

    public void Start()
    {
        _thread.Start();
        _started.Wait(TimeSpan.FromSeconds(5));
    }

    private void Run()
    {
        _threadId = GetCurrentThreadId();
        _keyboardProc = KeyboardProc;
        _mouseProc = MouseProc;
        var module = GetModuleHandle(null);
        _keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, module, 0);
        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, module, 0);
        if (_keyboardHook == IntPtr.Zero || _mouseHook == IntPtr.Zero)
            Debug.WriteLine("SetWindowsHookEx failed: " + Marshal.GetLastWin32Error());
        _started.Set();

        while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        if (_keyboardHook != IntPtr.Zero) UnhookWindowsHookEx(_keyboardHook);
        if (_mouseHook != IntPtr.Zero) UnhookWindowsHookEx(_mouseHook);
        _keyboardHook = _mouseHook = IntPtr.Zero;
    }

    private IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0) return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);

        var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
        if ((data.flags & LLKHF_INJECTED) != 0) return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);

        var msg = (int)wParam;
        var down = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
        var up = msg is WM_KEYUP or WM_SYSKEYUP;
        var vk = (int)data.vkCode;

        switch (vk)
        {
            case VK_LSHIFT or VK_RSHIFT or VK_SHIFT:
                _shiftDown = down || (!up && _shiftDown);
                return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
            case VK_LCONTROL or VK_RCONTROL or VK_CONTROL:
                _ctrlDown = down || (!up && _ctrlDown);
                return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
            case VK_LMENU or VK_RMENU or VK_MENU:
                _altDown = down || (!up && _altDown);
                if (down && _winDown) _winUsedInCombo = true;
                return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }

        if (vk is VK_LWIN or VK_RWIN)
        {
            if (down)
            {
                if (!_winDown)
                {
                    _winDown = true;
                    _winUsedInCombo = false;
                }
                return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
            }

            if (up)
            {
                var wasLone = _winDown && !_winUsedInCombo;
                _winDown = false;
                if (!wasLone || _options.Paused) return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);

                var wantsOriginal = _options.OriginalModifier switch
                {
                    OriginalMenuModifier.Shift => _shiftDown,
                    OriginalMenuModifier.Control => _ctrlDown,
                    _ => false,
                };

                if (wantsOriginal)
                {
                    // Make sure Windows opens its menu even though a modifier was held.
                    MaskAndReleaseWin((ushort)vk);
                    Raise(OriginalMenuRequested);
                    return 1;
                }

                if (!_options.ReplaceWinKey) return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);

                MaskAndReleaseWin((ushort)vk);
                Raise(StartKeyPressed);
                return 1; // the original key-up is replaced by the injected one
            }
        }

        if (down && _winDown)
        {
            _winUsedInCombo = true; // Win+E, Win+Shift+S, ... keep working untouched
        }

        if (down && vk == VK_ESCAPE && _ctrlDown && !_shiftDown && !_altDown && !_winDown
            && _options.ReplaceCtrlEsc && _options.ReplaceWinKey && !_options.Paused)
        {
            Raise(StartKeyPressed);
            return 1;
        }

        return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0) return CallNextHookEx(_mouseHook, nCode, wParam, lParam);

        var msg = (int)wParam;
        if (msg == WM_MOUSEMOVE)
        {
            // Cheap check; the locator refreshes the start button position asynchronously when the
            // pointer approaches a taskbar, so it is up to date before the user clicks.
            var move = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
            _locator.NotifyPointer(move.pt.X, move.pt.Y);
            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
        var injected = (data.flags & LLMHF_INJECTED) != 0;

        if (msg is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN && _winDown)
            _winUsedInCombo = true;

        if (!injected && msg == WM_LBUTTONDOWN && _options.ReplaceStartButton && !_options.Paused
            && !_shiftDown && !_ctrlDown && _locator.HitTest(data.pt.X, data.pt.Y))
        {
            _swallowNextLeftUp = true;
            Raise(StartButtonClicked);
            return 1;
        }

        if (msg == WM_LBUTTONUP && _swallowNextLeftUp)
        {
            _swallowNextLeftUp = false;
            return 1;
        }

        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    /// <summary>Injects mask-key down/up followed by the Win key-up, so the shell sees a "Win combo".</summary>
    private static void MaskAndReleaseWin(ushort winVk)
    {
        var inputs = new INPUT[3];
        inputs[0] = Key(VK_MASK, keyUp: false);
        inputs[1] = Key(VK_MASK, keyUp: true);
        inputs[2] = Key(winVk, keyUp: true);
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());

        static INPUT Key(ushort vk, bool keyUp) => new()
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = keyUp ? KEYEVENTF_KEYUP : 0 } },
        };
    }

    private void Raise(EventHandler? handler)
    {
        if (handler is null) return;
        // Never block the hook callback: hand off to the thread pool.
        ThreadPool.QueueUserWorkItem(_ => ErrorSink.Guard(() => handler(this, EventArgs.Empty)));
    }

    public void Dispose()
    {
        if (_threadId != 0) PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _started.Dispose();
    }
}
