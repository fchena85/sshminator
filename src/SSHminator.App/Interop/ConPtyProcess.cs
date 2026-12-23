using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace SSHminator.App.Interop;

/// <summary>
/// Launches cmd.exe attached to a Windows 10/11 ConPTY pseudo-console for full interactive terminal support.
/// </summary>
internal sealed class ConPtySession : IDisposable
{
    private const uint EXTENDED_STARTUPINFO_PRESENT = 0x00080000;
    private const int PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE = 0x00020016;
    private const uint INFINITE = 0xFFFFFFFF;

    private IntPtr _pseudoConsoleHandle = IntPtr.Zero;
    private IntPtr _processHandle = IntPtr.Zero;
    private IntPtr _threadHandle = IntPtr.Zero;
    private FileStream? _inputWriter;
    private FileStream? _outputReader;
    private SafeFileHandle? _inWritePipe;
    private SafeFileHandle? _outReadPipe;
    private CancellationTokenSource? _cts;
    private bool _disposed;

    public event Action<string>? DataReceived;
    public event Action<int>? Exited;

    [StructLayout(LayoutKind.Sequential)]
    private struct COORD
    {
        public short X;
        public short Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFOW
    {
        public int cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public int dwX;
        public int dwY;
        public int dwXSize;
        public int dwYSize;
        public int dwXCountChars;
        public int dwYCountChars;
        public int dwFillAttribute;
        public int dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct STARTUPINFOEXW
    {
        public STARTUPINFOW StartupInfo;
        public IntPtr lpAttributeList;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public int dwProcessId;
        public int dwThreadId;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CreatePipe(
        out SafeFileHandle hReadPipe,
        out SafeFileHandle hWritePipe,
        IntPtr lpPipeAttributes,
        int nSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern int CreatePseudoConsole(
        COORD size,
        SafeFileHandle hInput,
        SafeFileHandle hOutput,
        uint dwFlags,
        out IntPtr phPC);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern int ResizePseudoConsole(IntPtr hPC, COORD size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern void ClosePseudoConsole(IntPtr hPC);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool InitializeProcThreadAttributeList(
        IntPtr lpAttributeList,
        int dwAttributeCount,
        int dwFlags,
        ref IntPtr lpSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateProcThreadAttribute(
        IntPtr lpAttributeList,
        uint dwFlags,
        IntPtr Attribute,
        IntPtr lpValue,
        IntPtr cbSize,
        IntPtr lpPreviousValue,
        IntPtr lpReturnSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern void DeleteProcThreadAttributeList(IntPtr lpAttributeList);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessW(
        string? lpApplicationName,
        string lpCommandLine,
        IntPtr lpProcessAttributes,
        IntPtr lpThreadAttributes,
        bool bInheritHandles,
        uint dwCreationFlags,
        IntPtr lpEnvironment,
        string? lpCurrentDirectory,
        ref STARTUPINFOEXW lpStartupInfo,
        out PROCESS_INFORMATION lpProcessInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    public void Start(string commandLine, string? workingDirectory, short cols, short rows)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!CreatePipe(out var inReadPipe, out _inWritePipe, IntPtr.Zero, 0))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "No se pudo crear el pipe de entrada ConPTY.");

        if (!CreatePipe(out _outReadPipe, out var outWritePipe, IntPtr.Zero, 0))
        {
            inReadPipe.Dispose();
            throw new Win32Exception(Marshal.GetLastWin32Error(), "No se pudo crear el pipe de salida ConPTY.");
        }

        var size = new COORD { X = Math.Max((short)20, cols), Y = Math.Max((short)5, rows) };
        var hr = CreatePseudoConsole(size, inReadPipe, outWritePipe, 0, out _pseudoConsoleHandle);
        // Close our copies of the child ends right after CreatePseudoConsole duplicates them
        inReadPipe.Dispose();
        outWritePipe.Dispose();

        if (hr != 0)
            throw new Win32Exception(hr, $"CreatePseudoConsole falló (0x{hr:X8}).");

        IntPtr lpSize = IntPtr.Zero;
        InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref lpSize);
        var attrList = Marshal.AllocHGlobal(lpSize);

        try
        {
            if (!InitializeProcThreadAttributeList(attrList, 1, 0, ref lpSize))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            if (!UpdateProcThreadAttribute(
                    attrList,
                    0,
                    (IntPtr)PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE,
                    _pseudoConsoleHandle,
                    (IntPtr)IntPtr.Size,
                    IntPtr.Zero,
                    IntPtr.Zero))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            var si = new STARTUPINFOEXW
            {
                StartupInfo = new STARTUPINFOW { cb = Marshal.SizeOf<STARTUPINFOEXW>() },
                lpAttributeList = attrList
            };

            var cwd = !string.IsNullOrWhiteSpace(workingDirectory) && Directory.Exists(workingDirectory)
                ? workingDirectory
                : null;

            if (!CreateProcessW(
                    null,
                    commandLine,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    false,
                    EXTENDED_STARTUPINFO_PRESENT,
                    IntPtr.Zero,
                    cwd,
                    ref si,
                    out var pi))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "No se pudo iniciar cmd.exe.");
            }

            _processHandle = pi.hProcess;
            _threadHandle = pi.hThread;
        }
        finally
        {
            DeleteProcThreadAttributeList(attrList);
            Marshal.FreeHGlobal(attrList);
        }

        _inputWriter = new FileStream(_inWritePipe, FileAccess.Write, 4096, isAsync: false);
        _outputReader = new FileStream(_outReadPipe, FileAccess.Read, 4096, isAsync: false);

        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _ = Task.Run(() => ReadLoop(token), token);
        _ = Task.Run(() => WaitLoop(token), token);
    }

    public void Send(string data)
    {
        if (_disposed || _inputWriter == null || string.IsNullOrEmpty(data)) return;
        try
        {
            var bytes = Encoding.UTF8.GetBytes(data);
            _inputWriter.Write(bytes, 0, bytes.Length);
            _inputWriter.Flush();
        }
        catch
        {
            // Process may have exited
        }
    }

    public void Resize(short cols, short rows)
    {
        if (_disposed || _pseudoConsoleHandle == IntPtr.Zero) return;
        try
        {
            ResizePseudoConsole(_pseudoConsoleHandle, new COORD
            {
                X = Math.Max((short)20, cols),
                Y = Math.Max((short)5, rows)
            });
        }
        catch { }
    }

    private void ReadLoop(CancellationToken token)
    {
        var buffer = new byte[8192];
        var decoder = Encoding.UTF8.GetDecoder();
        var chars = new char[8192];

        try
        {
            while (!token.IsCancellationRequested && _outputReader != null)
            {
                int read = _outputReader.Read(buffer, 0, buffer.Length);
                if (read <= 0) break;

                int count = decoder.GetChars(buffer, 0, read, chars, 0, flush: false);
                if (count > 0)
                    DataReceived?.Invoke(new string(chars, 0, count));
            }
        }
        catch
        {
            // Pipe closed when pseudo-console terminates
        }
    }

    private void WaitLoop(CancellationToken token)
    {
        if (_processHandle == IntPtr.Zero) return;
        WaitForSingleObject(_processHandle, INFINITE);
        int exitCode = 0;
        if (GetExitCodeProcess(_processHandle, out var code))
            exitCode = unchecked((int)code);

        if (!token.IsCancellationRequested)
            Exited?.Invoke(exitCode);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try { _cts?.Cancel(); } catch { }
        try { _inputWriter?.Dispose(); } catch { }
        try { _outputReader?.Dispose(); } catch { }

        if (_pseudoConsoleHandle != IntPtr.Zero)
        {
            ClosePseudoConsole(_pseudoConsoleHandle);
            _pseudoConsoleHandle = IntPtr.Zero;
        }

        if (_processHandle != IntPtr.Zero)
        {
            try { TerminateProcess(_processHandle, 0); } catch { }
            CloseHandle(_processHandle);
            _processHandle = IntPtr.Zero;
        }

        if (_threadHandle != IntPtr.Zero)
        {
            CloseHandle(_threadHandle);
            _threadHandle = IntPtr.Zero;
        }

        _cts?.Dispose();
    }
}
