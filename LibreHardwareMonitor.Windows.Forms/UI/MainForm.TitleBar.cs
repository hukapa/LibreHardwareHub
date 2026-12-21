// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;

namespace LibreHardwareMonitor.Windows.Forms.UI;

/// <summary>
/// Client-drawn title bar. The native caption is only 23 px tall and, when the window is maximized, its top 8 px sit
/// outside the screen, so the caption buttons look cut. The client area now starts at the top edge of the window
/// (inset by the frame when maximized) and <see cref="FluentTitleBar" /> draws a 32 px bar. Hit testing returns the
/// native codes (caption, buttons, top border), so dragging, Aero Snap, double-click, the system menu and the
/// Windows 11 Snap Layouts flyout keep working; the buttons send the same WM_SYSCOMMAND as the native ones, so
/// "minimize to tray" and "close to tray" still apply.
/// </summary>
public sealed partial class MainForm
{
    private const int WM_NCCALCSIZE = 0x0083;
    private const int WM_NCHITTEST = 0x0084;
    private const int WM_NCMOUSEMOVE = 0x00A0;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int WM_NCLBUTTONUP = 0x00A2;
    private const int WM_NCLBUTTONDBLCLK = 0x00A3;
    private const int WM_NCMOUSELEAVE = 0x02A2;
    private const int HTCLIENT = 1;
    private const int HTTOP = 12;
    private const int HTTOPLEFT = 13;
    private const int HTTOPRIGHT = 14;

    private FluentTitleBar _titleBar;
    private bool _trackingNcLeave;

    private void InitializeTitleBar()
    {
        _titleBar = new FluentTitleBar(this);
        Controls.Add(_titleBar);

        // Docked first, so it spans the whole width above the menu, the sidebar and the content.
        _titleBar.SendToBack();
        HandleCreated += (_, _) => RefreshFrame();
        if (IsHandleCreated)
            RefreshFrame();
    }

    // Makes Windows ask for the client area again (WM_NCCALCSIZE) without moving or resizing the window.
    private void RefreshFrame()
    {
        const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020;
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    /// <summary>Handles the non-client messages of the custom title bar; returns true when the message was consumed.</summary>
    private bool HandleTitleBarMessage(ref Message m)
    {
        if (_titleBar == null)
            return false;

        switch (m.Msg)
        {
            case WM_NCCALCSIZE when m.WParam != IntPtr.Zero:
            {
                // Keep the native left, right and bottom borders; drop the caption. Maximized windows overhang the
                // monitor by the frame thickness, so the client area starts that much lower to stay on screen. IsZoomed,
                // not WindowState: WinForms updates WindowState only after this message during a maximize.
                Rect before = Marshal.PtrToStructure<Rect>(m.LParam);
                base.WndProc(ref m);
                Rect after = Marshal.PtrToStructure<Rect>(m.LParam);
                after.Top = before.Top + (IsZoomed(Handle) ? FrameThickness(true) : 0);
                Marshal.StructureToPtr(after, m.LParam, false);
                m.Result = IntPtr.Zero;
                return true;
            }
            case WM_NCHITTEST:
            {
                base.WndProc(ref m);
                if (m.Result.ToInt32() != HTCLIENT)
                    return true;

                Point screen = new((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF));
                Point client = PointToClient(screen);
                if (!IsZoomed(Handle) && client.Y < FrameThickness(false))
                {
                    int corner = FrameThickness(true) * 2;
                    m.Result = client.X < corner ? HTTOPLEFT : client.X >= ClientSize.Width - corner ? HTTOPRIGHT : HTTOP;
                }
                else if (_titleBar.Visible && client.Y < _titleBar.Bottom)
                {
                    TitleBarPart part = _titleBar.HitTest(_titleBar.PointToClient(screen));
                    m.Result = part == TitleBarPart.None ? HTCLIENT : (int)part;
                }

                return true;
            }
            case WM_NCMOUSEMOVE:
            {
                TitleBarPart part = ButtonPart(m.WParam);
                if (!_trackingNcLeave)
                {
                    TrackMouseEvent tme = new() { Size = Marshal.SizeOf<TrackMouseEvent>(), Flags = 0x00000002 | 0x00000010, Window = Handle };
                    _trackingNcLeave = TrackMouseEventNative(ref tme);
                }

                _titleBar.SetState(part, _titleBar.Pressed);
                return Consumed(ref m, part);
            }
            case WM_NCMOUSELEAVE:
                _trackingNcLeave = false;
                _titleBar.SetState(TitleBarPart.None, TitleBarPart.None);
                return false;
            case WM_NCLBUTTONDOWN:
            case WM_NCLBUTTONDBLCLK:
            {
                TitleBarPart part = ButtonPart(m.WParam);
                if (part != TitleBarPart.None)
                    _titleBar.SetState(part, part);
                return Consumed(ref m, part);
            }
            case WM_NCLBUTTONUP:
            {
                TitleBarPart part = ButtonPart(m.WParam);
                bool click = part != TitleBarPart.None && _titleBar.Pressed == part;
                _titleBar.SetState(part, TitleBarPart.None);
                if (click)
                    RunCaptionButton(part);
                return Consumed(ref m, part);
            }
            default:
                return false;
        }
    }

    // Buttons are handled here: letting DefWindowProc see them would paint classic buttons over the client area.
    private static bool Consumed(ref Message m, TitleBarPart part)
    {
        if (part == TitleBarPart.None)
            return false;

        m.Result = IntPtr.Zero;
        return true;
    }

    private static TitleBarPart ButtonPart(IntPtr hit) => hit.ToInt32() switch
    {
        (int)TitleBarPart.Minimize => TitleBarPart.Minimize,
        (int)TitleBarPart.Maximize => TitleBarPart.Maximize,
        (int)TitleBarPart.Close => TitleBarPart.Close,
        _ => TitleBarPart.None
    };

    private void RunCaptionButton(TitleBarPart part)
    {
        const int WM_SYSCOMMAND = 0x0112, SC_MINIMIZE = 0xF020, SC_MAXIMIZE = 0xF030, SC_RESTORE = 0xF120, SC_CLOSE = 0xF060;
        if (part == TitleBarPart.Minimize && _minimizeToTray.Value)
        {
            BeginInvoke(new Action(SysTrayHideShow));
            return;
        }

        int command = part switch
        {
            TitleBarPart.Minimize => SC_MINIMIZE,
            TitleBarPart.Maximize => WindowState == FormWindowState.Maximized ? SC_RESTORE : SC_MAXIMIZE,
            _ => SC_CLOSE
        };

        // Posted, so the button press finishes before the window changes state (or hides to the tray).
        PostMessage(Handle, WM_SYSCOMMAND, (IntPtr)command, IntPtr.Zero);
    }

    // Resize border (plus the padded border when asked) at the window's DPI.
    private int FrameThickness(bool padded)
    {
        const int SM_CYSIZEFRAME = 33, SM_CXPADDEDBORDER = 92;
        uint dpi = (uint)DeviceDpi;
        return GetSystemMetricsForDpi(SM_CYSIZEFRAME, dpi) + (padded ? GetSystemMetricsForDpi(SM_CXPADDEDBORDER, dpi) : 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackMouseEvent
    {
        public int Size;
        public uint Flags;
        public IntPtr Window;
        public uint HoverTime;
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll", EntryPoint = "TrackMouseEvent")]
    private static extern bool TrackMouseEventNative(ref TrackMouseEvent tme);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}
