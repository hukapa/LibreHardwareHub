using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;
using PInvoke = Windows.Win32.PInvoke;

namespace LibreHardwareMonitor.PawnIo;

public class PawnIo
{
    private const uint DEVICE_TYPE = 41394u << 16;
    private const int FN_NAME_LENGTH = 32;
    private const int MaxStackRequest = 64;
    private const uint IOCTL_PIO_EXECUTE_FN = 0x841 << 2;
    private const uint IOCTL_PIO_LOAD_BINARY = 0x821 << 2;

    private readonly SafeFileHandle _handle;

    static PawnIo()
    {
        using RegistryKey subKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");

        if (Version.TryParse(subKey?.GetValue("DisplayVersion") as string, out Version version))
        {
            Version = version;
        }
        else
        {
            using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

            using RegistryKey subKeyWow64 = registryKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");

            if (Version.TryParse(subKeyWow64?.GetValue("DisplayVersion") as string, out version))
            {
                Version = version;
            }
        }
    }

    private PawnIo(SafeFileHandle handle) => _handle = handle;

    /// <summary>
    /// Gets a value indicating whether PawnIO is installed on the system.
    /// </summary>
    public static bool IsInstalled => Version is not null;

    /// <summary>
    /// Retrieves the version information for the installed PawnIO.
    /// </summary>
    public static Version Version { get; }

    /// <summary>
    /// Gets a value indicating whether the underlying handle is currently valid and open.
    /// </summary>
    public bool IsLoaded => _handle is
    {
        IsInvalid: false,
        IsClosed: false
    };

    internal static unsafe PawnIo LoadModuleFromResource(Assembly assembly, string resourceName)
    {
        SafeFileHandle handle = PInvoke.CreateFile(@"\\?\GLOBALROOT\Device\PawnIO",
                                                   (uint)FileAccess.ReadWrite,
                                                   FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
                                                   null,
                                                   FILE_CREATION_DISPOSITION.OPEN_EXISTING,
                                                   FILE_FLAGS_AND_ATTRIBUTES.FILE_ATTRIBUTE_NORMAL,
                                                   null);

        if (handle.IsInvalid)
            return new PawnIo(null);

        using Stream stream = assembly.GetManifestResourceStream(resourceName);
        using MemoryStream memory = new();
        stream.CopyTo(memory);
        byte[] bin = memory.ToArray();

        fixed (byte* pIn = bin)
        {
            if (PInvoke.DeviceIoControl((HANDLE)handle.DangerousGetHandle(), (uint)ControlCode.LoadBinary, pIn, (uint)bin.Length, null, 0u, null, null))
                return new PawnIo(handle);
        }

        handle.Dispose();
        return new PawnIo(null);
    }

    public void Close()
    {
        if (IsLoaded)
            _handle.Close();
    }

    public long[] Execute(string name, long[] input, int outLength)
    {
        long[] output = new long[outLength];
        if (ExecuteCore(name, input, output, out int read))
            return read == outLength ? output : output[..read];

        Array.Clear(output);
        return output;
    }

    /// <summary>
    /// Runs a function that returns one value, without allocating anything: ports and MSRs are read hundreds of times per
    /// update. Returns 0 when the driver refuses, like <see cref="Execute(string, long[], int)" />.
    /// </summary>
    internal long ExecuteSingle(string name, ReadOnlySpan<long> input)
    {
        long value = 0;
        return ExecuteCore(name, input, new Span<long>(ref value), out int read) && read > 0 ? value : 0;
    }

    /// <summary>Runs a function that returns nothing, without allocating anything.</summary>
    internal void ExecuteVoid(string name, ReadOnlySpan<long> input) => ExecuteCore(name, input, [], out _);

    public int ExecuteHr(string name, long[] inBuffer, uint inSize, long[] outBuffer, uint outSize, out uint returnSize)
    {
        if (inBuffer.Length < inSize)
            throw new ArgumentOutOfRangeException(nameof(inSize));

        if (outBuffer.Length < outSize)
            throw new ArgumentOutOfRangeException(nameof(outSize));

        returnSize = 0;
        if (!IsLoaded)
            return 0;

        if (ExecuteCore(name, inBuffer.AsSpan(0, (int)inSize), outBuffer.AsSpan(0, (int)outSize), out int read))
        {
            returnSize = (uint)read;
            return 0;
        }

        return PInvoke.HRESULT_FROM_WIN32((WIN32_ERROR)Marshal.GetLastWin32Error());
    }

    // The request is the name of the function in a fixed field, followed by its arguments. "read" counts values, not bytes.
    private unsafe bool ExecuteCore(string name, ReadOnlySpan<long> input, Span<long> output, out int read)
    {
        read = 0;
        if (!IsLoaded)
            return false;

        const int nameLength = FN_NAME_LENGTH / sizeof(long);
        int length = nameLength + input.Length;
        Span<long> request = length <= MaxStackRequest ? stackalloc long[length] : new long[length];
        request[..nameLength].Clear();
        Encoding.ASCII.GetBytes(name.AsSpan(0, Math.Min(FN_NAME_LENGTH - 1, name.Length)), MemoryMarshal.AsBytes(request));
        input.CopyTo(request[nameLength..]);

        uint bytes = 0;
        fixed (long* pIn = request, pOut = output)
        {
            if (!PInvoke.DeviceIoControl((HANDLE)_handle.DangerousGetHandle(), (uint)ControlCode.Execute, pIn, (uint)(length * sizeof(long)), pOut, (uint)(output.Length * sizeof(long)), &bytes, null))
                return false;
        }

        read = (int)bytes / sizeof(long);
        return true;
    }

    private enum ControlCode : uint
    {
        LoadBinary = DEVICE_TYPE | IOCTL_PIO_LOAD_BINARY,
        Execute = DEVICE_TYPE | IOCTL_PIO_EXECUTE_FN
    }
}
