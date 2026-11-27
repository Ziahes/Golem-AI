using System.Runtime.InteropServices;

namespace Golem.App.Services;

/// <summary>
/// Atajo de teclado global de Windows (funciona aunque Golem no esté en primer plano).
/// Se registra en un hilo propio que espera el mensaje WM_HOTKEY.
/// </summary>
public sealed class GlobalHotkey : IDisposable
{
    private const int HotkeyId = 0x474F; // "GO"
    private const uint WmHotkey = 0x0312;
    private const uint WmQuit = 0x0012;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModNoRepeat = 0x4000;
    private const uint VkG = 0x47;

    private readonly Action _onPressed;
    private Thread? _thread;
    private uint _threadId;

    public GlobalHotkey(Action onPressed)
    {
        _onPressed = onPressed;
    }

    /// <summary>Se pudo registrar el atajo (false si otro programa ya lo usa).</summary>
    public bool IsRegistered { get; private set; }

    /// <summary>Registra Ctrl+Alt+G. Devuelve false si no se pudo (otro programa lo usa o no es Windows).</summary>
    public bool Start()
    {
        if (!OperatingSystem.IsWindows() || _thread is not null) return IsRegistered;

        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            _threadId = GetCurrentThreadId();
            IsRegistered = RegisterHotKey(IntPtr.Zero, HotkeyId, ModControl | ModAlt | ModNoRepeat, VkG);
            ready.Set();
            if (!IsRegistered) return;

            while (GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
            {
                if (message.Message == WmHotkey) _onPressed();
            }

            UnregisterHotKey(IntPtr.Zero, HotkeyId);
        })
        {
            IsBackground = true,
            Name = "Golem hotkey"
        };

        _thread.Start();
        ready.Wait(TimeSpan.FromSeconds(2));
        return IsRegistered;
    }

    public void Dispose()
    {
        if (_thread is not null && IsRegistered && _threadId != 0)
            PostThreadMessage(_threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);

        _thread = null;
        IsRegistered = false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int PointX;
        public int PointY;
        public uint Private;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
