using System.Runtime.InteropServices;
using System.Windows.Threading;
using Shpargalka.Core.Keys;

namespace Shpargalka.Native;

/// <summary>Низькорівневий хук клавіатури у власному потоці, щоб друк не залежав від UI.</summary>
internal sealed class KeyboardHookThread(HotkeyEngine engine, Action<IReadOnlyList<EngineAction>> onActions) : IDisposable
{
    private readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
    private Win32.LowLevelKeyboardProc? _proc;
    private Thread? _thread;
    private uint _threadId;
    private nint _hook;
    private readonly ManualResetEventSlim _started = new();

    public void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "Shpargalka.KeyboardHook", Priority = ThreadPriority.Highest };
        _thread.Start();
        _started.Wait(TimeSpan.FromSeconds(5));
        if (_hook == 0) throw new InvalidOperationException("Could not install the keyboard hook");
    }

    private void Run()
    {
        _threadId = Win32.GetCurrentThreadId();
        _proc = Callback;
        _hook = Win32.SetWindowsHookEx(Win32.WH_KEYBOARD_LL, _proc, Win32.GetModuleHandle(null), 0);
        _started.Set();
        if (_hook == 0) return;
        while (Win32.GetMessage(out _, 0, 0, 0) > 0) { }
        Win32.UnhookWindowsHookEx(_hook);
        _hook = 0;
    }

    private nint Callback(int nCode, nint wParam, nint lParam)
    {
        if (nCode < 0) return Win32.CallNextHookEx(0, nCode, wParam, lParam);
        try
        {
            var k = Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam);
            if (k.dwExtraInfo == Win32.Marker) return Win32.CallNextHookEx(0, nCode, wParam, lParam);
            var down = wParam == Win32.WM_KEYDOWN || wParam == Win32.WM_SYSKEYDOWN;
            var r = engine.OnKey(new KeyEvent((int)k.vkCode, down));
            Trace.Write($"key {k.vkCode:X2} {(down ? "down" : "up")} {((k.flags & 0x10) != 0 ? "inj" : "REAL")} swallow={r.Swallow} actions={string.Join(",", r.Actions.Select(x => x.Kind))}");
            if (r.NeedMaskKey) Win32.SendMaskKey();
            if (r.Actions.Count > 0) _ui.BeginInvoke(onActions, DispatcherPriority.Send, r.Actions);
            if (r.Swallow) return 1;
        }
        catch
        {
            // Помилка в обробці ніколи не повинна блокувати клавіатуру.
        }
        return Win32.CallNextHookEx(0, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_threadId != 0) Win32.PostThreadMessage(_threadId, Win32.WM_QUIT, 0, 0);
        _thread?.Join(1000);
    }
}
