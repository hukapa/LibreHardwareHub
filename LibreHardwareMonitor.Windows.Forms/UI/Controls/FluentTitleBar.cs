// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI.Controls;

/// <summary>Part of the title bar under a point, as the window reports it to Windows (WM_NCHITTEST codes).</summary>
public enum TitleBarPart
{
    None = 0,
    Caption = 2,
    Minimize = 8,
    Maximize = 9,
    Close = 20
}

/// <summary>
/// Windows 11 style title bar drawn in the client area: icon, title and the three caption buttons (46 x 32 logical px).
/// It is transparent to the mouse: the window answers WM_NCHITTEST with <see cref="HitTest" />, so dragging, snapping,
/// double-click, the system menu and the Snap Layouts flyout stay native. The window reports hover and press through
/// <see cref="SetState" />.
/// </summary>
public sealed class FluentTitleBar : Control, IThemedControl
{
    public const int LogicalHeight = 32;
    private const int ButtonLogicalWidth = 46;
    private const int IconLogicalSize = 16;
    private const int GlyphLogicalSize = 10;

    private static readonly Color CloseHover = Color.FromArgb(196, 43, 28);
    private static readonly Color ClosePressed = Color.FromArgb(200, 60, 49);

    private readonly Form _form;
    private Icon _icon;
    private Pen _glyphPen;
    private Pen _glyphPenWhite;
    private SolidBrush _fill;
    private TitleBarPart _hover;
    private TitleBarPart _pressed;
    private bool _active = true;

    public FluentTitleBar(Form form)
    {
        _form = form;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        Dock = DockStyle.Top;
        Height = LogicalToDeviceUnits(LogicalHeight);

        _form.TextChanged += OnFormChanged;
        _form.Activated += OnActivated;
        _form.Deactivate += OnDeactivated;
        _form.Resize += OnFormChanged;
    }

    /// <summary>Which part of the bar is under a point in this control's coordinates.</summary>
    public TitleBarPart HitTest(Point point)
    {
        if (!ClientRectangle.Contains(point))
            return TitleBarPart.None;

        int width = LogicalToDeviceUnits(ButtonLogicalWidth);
        int fromRight = Width - point.X;
        if (fromRight <= width)
            return TitleBarPart.Close;
        if (fromRight <= width * 2)
            return _form.MaximizeBox ? TitleBarPart.Maximize : TitleBarPart.Caption;
        if (fromRight <= width * 3)
            return _form.MinimizeBox ? TitleBarPart.Minimize : TitleBarPart.Caption;

        return TitleBarPart.Caption;
    }

    /// <summary>Updates the hovered and pressed button; repaints only when something changed.</summary>
    public void SetState(TitleBarPart hover, TitleBarPart pressed)
    {
        if (hover == _hover && pressed == _pressed)
            return;

        _hover = hover;
        _pressed = pressed;
        Invalidate(new Rectangle(Width - (LogicalToDeviceUnits(ButtonLogicalWidth) * 3), 0, LogicalToDeviceUnits(ButtonLogicalWidth) * 3, Height));
    }

    public TitleBarPart Pressed => _pressed;

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.WindowTitlebarBackgroundColor;
        ForeColor = theme.WindowTitlebarForegroundColor;
        Invalidate();
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCHITTEST = 0x0084;
        const int HTTRANSPARENT = -1;
        if (m.Msg == WM_NCHITTEST)
        {
            // The window decides what each point is, so caption and buttons behave like the native ones.
            m.Result = HTTRANSPARENT;
            return;
        }

        base.WndProc(ref m);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        EnsureResources();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        EnsureResources();
        Graphics g = e.Graphics;
        Theme theme = Theme.Current;
        Color text = _active ? ForeColor : FluentStyle.Blend(ForeColor, BackColor, 0.45);

        int iconSize = LogicalToDeviceUnits(IconLogicalSize);
        int left = LogicalToDeviceUnits(12);
        g.DrawIcon(_icon, new Rectangle(left, (Height - iconSize) / 2, iconSize, iconSize));

        int buttons = LogicalToDeviceUnits(ButtonLogicalWidth) * 3;
        int textLeft = left + iconSize + LogicalToDeviceUnits(10);
        Rectangle title = new(textLeft, 0, Math.Max(0, Width - buttons - textLeft - LogicalToDeviceUnits(8)), Height);
        TextRenderer.DrawText(g, _form.Text, FluentStyle.UiFont, title, text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

        DrawButton(g, theme, TitleBarPart.Minimize, 2, text);
        DrawButton(g, theme, TitleBarPart.Maximize, 1, text);
        DrawButton(g, theme, TitleBarPart.Close, 0, text);
    }

    private void DrawButton(Graphics g, Theme theme, TitleBarPart part, int indexFromRight, Color text)
    {
        if ((part == TitleBarPart.Minimize && !_form.MinimizeBox) || (part == TitleBarPart.Maximize && !_form.MaximizeBox))
            return;

        int width = LogicalToDeviceUnits(ButtonLogicalWidth);
        Rectangle bounds = new(Width - (width * (indexFromRight + 1)), 0, width, Height);
        bool hot = _hover == part;
        bool down = _pressed == part && hot;
        bool close = part == TitleBarPart.Close;
        if (hot || down)
        {
            _fill.Color = close
                ? down ? ClosePressed : CloseHover
                : FluentStyle.Blend(BackColor, ForeColor, down ? (theme.IsDark ? 0.06 : 0.05) : (theme.IsDark ? 0.09 : 0.07));
            g.FillRectangle(_fill, bounds);
        }

        Pen pen = close && (hot || down) ? _glyphPenWhite : _glyphPen;
        if (!close || !(hot || down))
            pen.Color = text;

        // Glyphs on whole pixels, without anti-aliasing, like the native 10 px caption glyphs.
        int size = LogicalToDeviceUnits(GlyphLogicalSize);
        int x = bounds.X + ((bounds.Width - size) / 2);
        int y = (Height - size) / 2;
        SmoothingMode smoothing = g.SmoothingMode;
        switch (part)
        {
            case TitleBarPart.Minimize:
                g.DrawLine(pen, x, y + (size / 2), x + size, y + (size / 2));
                break;
            case TitleBarPart.Maximize when _form.WindowState == FormWindowState.Maximized:
                int offset = Math.Max(2, LogicalToDeviceUnits(2));
                g.DrawRectangle(pen, x, y + offset, size - offset, size - offset);
                g.DrawLine(pen, x + offset, y, x + size, y);
                g.DrawLine(pen, x + size, y, x + size, y + size - offset);
                break;
            case TitleBarPart.Maximize:
                g.DrawRectangle(pen, x, y, size, size);
                break;
            case TitleBarPart.Close:
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawLine(pen, x, y, x + size, y + size);
                g.DrawLine(pen, x + size, y, x, y + size);
                break;
        }

        g.SmoothingMode = smoothing;
    }

    private void EnsureResources()
    {
        int iconSize = LogicalToDeviceUnits(IconLogicalSize);
        if (_icon == null || _icon.Width != iconSize)
        {
            _icon?.Dispose();
            _icon = new Icon(EmbeddedResources.AppIcon, iconSize, iconSize);
        }

        float width = Math.Max(1, LogicalToDeviceUnits(1));
        _glyphPen ??= new Pen(ForeColor, width);
        _glyphPenWhite ??= new Pen(Color.White, width);
        _fill ??= new SolidBrush(BackColor);
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        Height = LogicalToDeviceUnits(LogicalHeight);
        _glyphPen?.Dispose();
        _glyphPenWhite?.Dispose();
        _glyphPen = _glyphPenWhite = null;
        EnsureResources();
    }

    private void OnFormChanged(object sender, EventArgs e) => Invalidate();

    private void OnActivated(object sender, EventArgs e)
    {
        _active = true;
        Invalidate();
    }

    private void OnDeactivated(object sender, EventArgs e)
    {
        _active = false;
        SetState(TitleBarPart.None, TitleBarPart.None);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _form.TextChanged -= OnFormChanged;
            _form.Activated -= OnActivated;
            _form.Deactivate -= OnDeactivated;
            _form.Resize -= OnFormChanged;
            _icon?.Dispose();
            _glyphPen?.Dispose();
            _glyphPenWhite?.Dispose();
            _fill?.Dispose();
        }

        base.Dispose(disposing);
    }
}
