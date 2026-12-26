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

/// <summary>Quiet line under every page: the version, and the way to what changed in it.</summary>
public sealed class AppFooter : Control, IThemedControl
{
    private const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
    private static readonly string VersionText = $"{AppInfo.Name} v{AppInfo.Version}";
    private static readonly string NewsText = L("Novidades");

    private bool _hasNews;
    private bool _hover;

    public AppFooter()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Height = LogicalToDeviceUnits(26);
    }

    /// <summary>Raised when the user asks what changed.</summary>
    public event EventHandler NewsRequested;

    /// <summary>Draws a small dot next to the link: this version has notes that were not opened yet.</summary>
    public bool HasNews
    {
        get => _hasNews;
        set
        {
            _hasNews = value;
            Invalidate();
        }
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        Invalidate();
    }

    private static int TextWidth(string text) => TextRenderer.MeasureText(text, FluentStyle.UiFontSmall, Size.Empty, Flags).Width;

    private Rectangle NewsBounds => new(Padding.Left + TextWidth(VersionText) + LogicalToDeviceUnits(16), 0, TextWidth(NewsText) + LogicalToDeviceUnits(4), Height);

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(theme.BackgroundColor);
        TextRenderer.DrawText(g, VersionText, FluentStyle.UiFontSmall, new Rectangle(Padding.Left, 0, Width, Height), theme.MutedForegroundColor, Flags);

        Rectangle news = NewsBounds;
        TextRenderer.DrawText(g, NewsText, FluentStyle.UiFontSmall, news, _hover || _hasNews ? theme.AccentColor : theme.MutedForegroundColor, Flags);
        if (!_hasNews)
            return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        int dot = LogicalToDeviceUnits(6);
        FluentStyle.FillRounded(g, theme.AccentColor, new RectangleF(news.Right + LogicalToDeviceUnits(2), (Height - dot) / 2f, dot, dot), dot / 2f);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHover(NewsBounds.Contains(e.Location));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(false);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left && _hover)
            NewsRequested?.Invoke(this, EventArgs.Empty);
    }

    private void SetHover(bool hover)
    {
        if (hover == _hover)
            return;

        _hover = hover;
        Cursor = hover ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }
}
