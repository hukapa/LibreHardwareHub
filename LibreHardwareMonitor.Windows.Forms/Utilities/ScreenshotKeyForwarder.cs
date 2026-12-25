// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LibreHardwareMonitor.Windows.Forms.Utilities;

/// <summary>
/// Lets screenshot tools work with this application in front. Windows does not deliver a global shortcut to a normal
/// program (Flameshot, ShareX, Greenshot...) while the active window runs as administrator, as this one does. When Print
/// Screen is released over one of our windows, the desktop becomes the active window (nothing moves on screen) and the key
/// is pressed again, now where the tool receives it. It uses the keyboard messages of our own windows: no hook, no timer,
/// and nothing is seen while another program is in front.
/// </summary>
internal sealed class ScreenshotKeyForwarder : IMessageFilter
{
    private const int WM_INPUT = 0x00FF;
    private const int RID_INPUT = 0x10000003;
    private const int RIM_TYPEKEYBOARD = 1;
    private const int RI_KEY_BREAK = 1;
    private const int KEYEVENTF_EXTENDEDKEY = 1;
    private const int KEYEVENTF_KEYUP = 2;
    private const byte VK_SNAPSHOT = 0x2C;
    private const int FirstBuildWithSnippingKey = 22621;

    private static readonly uint HeaderSize = (uint)Marshal.SizeOf<RawInputHeader>();

    public ScreenshotKeyForwarder()
    {
        RawInputDevice keyboard = new() { UsagePage = 1, Usage = 6 };
        RegisterRawInputDevices(ref keyboard, 1, (uint)Marshal.SizeOf<RawInputDevice>());
    }

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != WM_INPUT)
            return false;

        uint size = (uint)Marshal.SizeOf<RawKeyboardInput>();
        // No device: the key was pressed by a program, such as the repeated one below.
        if (GetRawInputData(m.LParam, RID_INPUT, out RawKeyboardInput input, ref size, HeaderSize) == uint.MaxValue
            || input.Header.Type != RIM_TYPEKEYBOARD || input.Header.Device == IntPtr.Zero
            || input.VirtualKey != VK_SNAPSHOT || (input.Flags & RI_KEY_BREAK) == 0)
            return false;

        // Alt and Windows + Print Screen, and the Snipping Tool, belong to Windows and already work.
        if (!IsDown(Keys.Menu) && !IsDown(Keys.LWin) && !IsDown(Keys.RWin) && !WindowsHandlesKey() && Form.ActiveForm != null)
            Forward();

        return false;
    }

    private static void Forward()
    {
        SetForegroundWindow(GetShellWindow());
        keybd_event(VK_SNAPSHOT, 0, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
        keybd_event(VK_SNAPSHOT, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, UIntPtr.Zero);
    }

    private static bool IsDown(Keys key) => GetAsyncKeyState((int)key) < 0;

    // Windows setting "Use the Print screen key to open screen capture", on by default since Windows 11 22H2.
    private static bool WindowsHandlesKey()
    {
        object value = Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Keyboard", "PrintScreenKeyForSnippingEnabled", null);
        return value is int enabled ? enabled != 0 : Environment.OSVersion.Version.Build >= FirstBuildWithSnippingKey;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader
    {
        public int Type;
        public int Size;
        public IntPtr Device;
        public IntPtr WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawKeyboardInput
    {
        public RawInputHeader Header;
        public ushort MakeCode;
        public ushort Flags;
        public ushort Reserved;
        public ushort VirtualKey;
        public uint Message;
        public uint ExtraInformation;
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterRawInputDevices(ref RawInputDevice devices, uint count, uint size);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(IntPtr input, int command, out RawKeyboardInput data, ref uint size, uint headerSize);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte key, byte scan, int flags, UIntPtr extra);
}
