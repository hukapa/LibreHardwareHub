// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Runtime.InteropServices;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// Cheap system readings that are not sensors: user idle time, power source, memory and commit charge, and the window in
/// front. Plain user32/kernel32 calls on structs, with no handle opened to any process.
/// </summary>
internal static class SystemProbe
{
    /// <summary>Seconds since the last keyboard or mouse input of this session.</summary>
    public static uint IdleSeconds()
    {
        LastInputInfo info = new() { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        if (!GetLastInputInfo(ref info))
            return 0;

        // Both are 32-bit tick counts: the unsigned subtraction stays right across the 49.7-day wrap.
        return unchecked((uint)Environment.TickCount - info.Time) / 1000;
    }

    public static HistoryFlags PowerSource()
    {
        if (!GetSystemPowerStatus(out SystemPowerStatus status))
            return HistoryFlags.None;

        return status.AcLineStatus switch
        {
            0 => HistoryFlags.OnBattery,
            1 => HistoryFlags.OnAcPower,
            _ => HistoryFlags.None
        };
    }

    /// <summary>Physical memory in use and commit charge, both in percent; NaN when Windows does not answer.</summary>
    public static void Memory(out float physicalPercent, out float commitPercent, out ulong totalPhysical)
    {
        MemoryStatusEx status = new() { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status) || status.TotalPhys == 0 || status.TotalPageFile == 0)
        {
            physicalPercent = commitPercent = float.NaN;
            totalPhysical = 0;
            return;
        }

        totalPhysical = status.TotalPhys;
        physicalPercent = (float)((status.TotalPhys - status.AvailPhys) * 100.0 / status.TotalPhys);
        // TotalPageFile is the commit limit and AvailPageFile what is left of it: their difference is the commit charge.
        commitPercent = (float)((status.TotalPageFile - status.AvailPageFile) * 100.0 / status.TotalPageFile);
    }

    /// <summary>Process that owns the window in front (0 when none) and whether that window covers its whole monitor.</summary>
    public static int Foreground(out bool fullscreen)
    {
        fullscreen = false;
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero || window == GetShellWindow() || window == GetDesktopWindow())
            return 0;

        GetWindowThreadProcessId(window, out uint pid);

        MonitorInfo monitor = new() { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        IntPtr handle = MonitorFromWindow(window, MonitorDefaultToNearest);
        // A maximized window with a title bar is not full screen, even with an auto-hidden taskbar.
        bool captioned = (GetWindowLongPtr(window, GwlStyle).ToInt64() & WsCaption) == WsCaption;
        if (!captioned && handle != IntPtr.Zero && GetMonitorInfo(handle, ref monitor) && GetWindowRect(window, out Rect rect))
        {
            fullscreen = rect.Left <= monitor.Monitor.Left && rect.Top <= monitor.Monitor.Top &&
                         rect.Right >= monitor.Monitor.Right && rect.Bottom >= monitor.Monitor.Bottom;
        }

        return (int)pid;
    }

    private const uint MonitorDefaultToNearest = 2;
    private const int GwlStyle = -16;
    private const long WsCaption = 0x00C00000;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", ExactSpelling = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LastInputInfo info);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out Rect rect);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
