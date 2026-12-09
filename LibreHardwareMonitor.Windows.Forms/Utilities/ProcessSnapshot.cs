// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace LibreHardwareMonitor.Windows.Forms.Utilities;

/// <summary>Numbers of one process in a snapshot. CPU time and I/O are totals since the process started.</summary>
public struct ProcessSample
{
    public int Pid;
    public long CreateTime;
    public long CpuTime100ns;
    public long PrivateBytes;
    public long IoBytes;
    internal int NameOffset;
    internal int NameLength;
}

/// <summary>
/// Every process of the system in one kernel call (<c>NtQuerySystemInformation(SystemProcessInformation)</c>): id, start
/// time, CPU time, private working set and I/O. No handle is ever opened to any process, so games and their anti-cheats
/// never see this application touch them, and protected processes are listed like the others. The native buffer is
/// reused between calls and released by <see cref="Dispose" />. Not thread safe: callers serialize their use.
/// </summary>
public sealed class ProcessSnapshot : IDisposable
{
    private const int SystemProcessInformation = 5;
    private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);
    private const int InitialBufferBytes = 512 * 1024;
    private const int MaxBufferBytes = 32 * 1024 * 1024;

    // SYSTEM_PROCESS_INFORMATION, 64-bit layout.
    private const int OffNextEntry = 0;
    private const int OffWorkingSetPrivate = 8;
    private const int OffCreateTime = 32;
    private const int OffUserTime = 40;
    private const int OffKernelTime = 48;
    private const int OffImageNameLength = 56;
    private const int OffImageNameBuffer = 64;
    private const int OffProcessId = 80;
    private const int OffReadTransfer = 232;
    private const int OffWriteTransfer = 240;

    private IntPtr _buffer;
    private int _size;
    private bool _valid;

    /// <summary>Queries the kernel; the entries stay readable until the next call. Returns false when Windows refused.</summary>
    public bool Query()
    {
        _valid = false;
        if (IntPtr.Size != 8)
            return false;

        if (_buffer == IntPtr.Zero)
            Allocate(InitialBufferBytes);

        while (true)
        {
            int status = NtQuerySystemInformation(SystemProcessInformation, _buffer, _size, out int needed);
            if (status == StatusInfoLengthMismatch)
            {
                // The list can grow between two calls: ask for what was needed plus a margin.
                int next = Math.Max(needed + (64 * 1024), _size * 2);
                if (next > MaxBufferBytes)
                    return false;

                Allocate(next);
                continue;
            }

            _valid = status >= 0;
            return _valid;
        }
    }

    /// <summary>
    /// Copies the numbers of every process of the last <see cref="Query" /> into <paramref name="target" />, except the
    /// idle process (0), the kernel (4) and Memory Compression, whose figures are the system's, not a program's.
    /// </summary>
    public void CopyTo(List<ProcessSample> target)
    {
        target.Clear();
        if (!_valid)
            return;

        int offset = 0;
        while (true)
        {
            int pid = (int)Marshal.ReadIntPtr(_buffer, offset + OffProcessId);
            if (pid != 0 && pid != 4)
            {
                ProcessSample sample = new()
                {
                    Pid = pid,
                    CreateTime = Marshal.ReadInt64(_buffer, offset + OffCreateTime),
                    CpuTime100ns = Marshal.ReadInt64(_buffer, offset + OffUserTime) + Marshal.ReadInt64(_buffer, offset + OffKernelTime),
                    PrivateBytes = Marshal.ReadInt64(_buffer, offset + OffWorkingSetPrivate),
                    IoBytes = Marshal.ReadInt64(_buffer, offset + OffReadTransfer) + Marshal.ReadInt64(_buffer, offset + OffWriteTransfer),
                    NameOffset = offset,
                    NameLength = (ushort)Marshal.ReadInt16(_buffer, offset + OffImageNameLength) / 2
                };

                if (!IsMemoryCompression(sample))
                    target.Add(sample);
            }

            int next = Marshal.ReadInt32(_buffer, offset + OffNextEntry);
            if (next == 0)
                break;

            offset += next;
        }
    }

    /// <summary>Executable name (for example "game.exe") of a process of the last <see cref="Query" />; null when absent.</summary>
    public string FindName(int pid)
    {
        if (!_valid)
            return null;

        int offset = 0;
        while (true)
        {
            if ((int)Marshal.ReadIntPtr(_buffer, offset + OffProcessId) == pid)
                return ReadName(offset, (ushort)Marshal.ReadInt16(_buffer, offset + OffImageNameLength) / 2);

            int next = Marshal.ReadInt32(_buffer, offset + OffNextEntry);
            if (next == 0)
                return null;

            offset += next;
        }
    }

    /// <summary>Name of a sample copied from the last <see cref="Query" /> (invalid after the next one).</summary>
    public string NameOf(in ProcessSample sample) => _valid ? ReadName(sample.NameOffset, sample.NameLength) : null;

    public void Dispose()
    {
        if (_buffer != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_buffer);
            _buffer = IntPtr.Zero;
            _size = 0;
        }

        _valid = false;
    }

    private string ReadName(int offset, int length)
    {
        IntPtr text = Marshal.ReadIntPtr(_buffer, offset + OffImageNameBuffer);
        return text == IntPtr.Zero || length <= 0 ? null : Marshal.PtrToStringUni(text, length);
    }

    // "Memory Compression" lives in the memory manager; its working set is compressed pages of every other program.
    private bool IsMemoryCompression(in ProcessSample sample)
    {
        const string name = "Memory Compression";
        if (sample.NameLength != name.Length)
            return false;

        IntPtr text = Marshal.ReadIntPtr(_buffer, sample.NameOffset + OffImageNameBuffer);
        if (text == IntPtr.Zero)
            return false;

        for (int i = 0; i < name.Length; i++)
        {
            if ((char)Marshal.ReadInt16(text, i * 2) != name[i])
                return false;
        }

        return true;
    }

    private void Allocate(int bytes)
    {
        if (_buffer != IntPtr.Zero)
            Marshal.FreeHGlobal(_buffer);

        _buffer = Marshal.AllocHGlobal(bytes);
        _size = bytes;
    }

    [DllImport("ntdll.dll", ExactSpelling = true)]
    private static extern int NtQuerySystemInformation(int informationClass, IntPtr information, int length, out int returnLength);
}
