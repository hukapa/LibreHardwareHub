// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Controls;

/// <summary>
/// Windows 11 settings-style row used inside a card: title and description on the left, an editor control
/// in the middle and the current value (with its default as a hint) on the right. Rows after the first draw
/// a hairline divider on top.
/// </summary>
public sealed class SettingRow : Panel, IThemedControl
{
    private const int RowLogicalHeight = 60;
    private const int ValueLogicalWidth = 132;
    private const int EditorMinLogicalWidth = 80;
    private const int EditorMaxLogicalWidth = 420;
    private const int EndComboLogicalWidth = 220;
    private const int HighlightLogicalInset = 12;

    private readonly Control _editor;
    private readonly string _title;
    private bool _highlighted;
    private string _description;
    private string _value = string.Empty;
    private string _hint = string.Empty;
    private Font _detailFont;

    public SettingRow(string title, string description, Control editor, bool showValue = true)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        _title = title ?? string.Empty;
        _description = description ?? string.Empty;
        _editor = editor;
        ShowValue = showValue;
        Height = LogicalToDeviceUnits(RowLogicalHeight);
        if (_editor != null)
            Controls.Add(_editor);
    }

    public bool ShowValue { get; }

    public string Title => _title;

    public Control Editor => _editor;

    /// <summary>Other words people use for this option. Never shown, only searched.</summary>
    public string Keywords { get; set; } = string.Empty;

    /// <summary>
    /// The editor takes its natural width at the right end, with the value (if any) before it. Without it the editors of a
    /// page share their left edge and the values have a column of their own.
    /// </summary>
    public bool EditorAtEnd { get; set; }

    /// <summary>Marks the row the user was looking for.</summary>
    public bool Highlighted
    {
        get => _highlighted;
        set
        {
            if (value == _highlighted)
                return;

            _highlighted = value;
            ApplySurface(Theme.Current);
            PerformLayout();
            Invalidate(true);
        }
    }

    /// <summary>Draws the divider above the row; disable for the first row of a card.</summary>
    public bool ShowDivider { get; set; } = true;

    private Font DetailFont => _detailFont ??= FluentStyle.CreateUiFont(FontStyle.Regular, 8.25f);

    public void SetValue(string value, string hint = "")
    {
        value ??= string.Empty;
        hint ??= string.Empty;
        if (value == _value && hint == _hint)
            return;

        _value = value;
        _hint = hint;
        Invalidate();
    }

    public string Description
    {
        get => _description;
        set { _description = value ?? string.Empty; Invalidate(); }
    }

    private int Inset => _highlighted ? LogicalToDeviceUnits(HighlightLogicalInset) : 0;

    private int TextColumnWidth => Math.Max(LogicalToDeviceUnits(180), Math.Min(LogicalToDeviceUnits(320), (int)(Width * 0.38)));

    protected override void OnLayout(LayoutEventArgs e)
    {
        if (_editor == null)
            return;

        if (EditorAtEnd)
        {
            int room = Math.Max(0, Width - TextColumnWidth - LogicalToDeviceUnits(16) - Inset);
            int natural = _editor switch
            {
                ComboBox => LogicalToDeviceUnits(EndComboLogicalWidth),
                ToolbarRow row => HasFill(row) ? LogicalToDeviceUnits(EditorMaxLogicalWidth) : row.GetPreferredSize(Size.Empty).Width,
                _ => _editor.Width
            };
            // Never without width: a list would lose its height with it, and be placed with the wrong one afterwards.
            natural = Math.Max(LogicalToDeviceUnits(EditorMinLogicalWidth), Math.Min(natural, room));
            _editor.SetBounds(Width - Inset - natural, (Height - _editor.Height) / 2, natural, _editor.Height);
            return;
        }

        // Windows 11 settings pattern: the editor column has a maximum width and sits next to the value
        // column on the right; the value column is always reserved so every editor shares the same left edge.
        int gap = LogicalToDeviceUnits(16);
        int valueColumn = LogicalToDeviceUnits(ValueLogicalWidth) + gap;
        int available = Width - TextColumnWidth - gap - valueColumn;
        int column = Math.Max(LogicalToDeviceUnits(EditorMinLogicalWidth), Math.Min(LogicalToDeviceUnits(EditorMaxLogicalWidth), available));
        if (_editor is ToolbarRow)
        {
            // A row of buttons is never cut; one with a part that stretches gives way to the text of the row.
            int wanted = _editor.GetPreferredSize(Size.Empty).Width;
            if (HasFill(_editor))
                wanted = Math.Min(wanted, available);

            column = Math.Max(column, wanted);
        }

        int x = Width - valueColumn - column;

        int width = _editor is ComboBox ? Math.Min(column, LogicalToDeviceUnits(260)) : column;
        _editor.SetBounds(x, (Height - _editor.Height) / 2, width, _editor.Height);
    }

    private static bool HasFill(Control row)
    {
        foreach (Control c in row.Controls)
        {
            if (ReferenceEquals(c.Tag, PageMetrics.Fill))
                return true;
        }

        return false;
    }

    public void ApplyTheme(Theme theme)
    {
        if (_editor is IThemedControl themed)
            themed.ApplyTheme(theme);

        ApplySurface(theme);
        Invalidate();
    }

    // What is inside the row clears itself with the color of its parent, except a row of controls and the path of a folder.
    private void ApplySurface(Theme theme)
    {
        BackColor = _highlighted ? FluentStyle.Blend(theme.SurfaceColor, theme.AccentColor, theme.IsDark ? 0.16 : 0.1) : theme.SurfaceColor;
        if (_editor is not ToolbarRow)
            return;

        _editor.BackColor = BackColor;
        foreach (Control c in _editor.Controls)
        {
            if (c is TextBoxBase)
                c.BackColor = BackColor;
        }
    }

    /// <summary>Gives the keyboard to the first control of the editor; false when the row only shows something.</summary>
    public bool FocusEditor()
    {
        if (_editor == null)
            return false;

        if (_editor is not ToolbarRow)
            return _editor.Focus();

        foreach (Control c in _editor.Controls)
        {
            if (c is not TextBoxBase && c.CanSelect && c.Focus())
                return true;
        }

        return false;
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(theme.SurfaceColor);

        if (_highlighted)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            FluentStyle.FillRounded(g, BackColor, new RectangleF(0, 0, Width, Height), LogicalToDeviceUnits(FluentStyle.ControlCornerLogical));
            FluentStyle.FillRounded(g, theme.AccentColor, new RectangleF(0, Height * 0.25f, LogicalToDeviceUnits(3), Height * 0.5f), LogicalToDeviceUnits(1));
        }
        else if (ShowDivider)
        {
            using Pen pen = new(theme.LineColor);
            g.DrawLine(pen, 0, 0, Width, 0);
        }

        bool enabled = Enabled && (_editor?.Enabled ?? true);
        Color fore = enabled ? theme.ForegroundColor : theme.MutedForegroundColor;
        TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

        // Everything up to the editor (or the value) belongs to the text, so descriptions are only cut when there is no room.
        int valueWidth = LogicalToDeviceUnits(ValueLogicalWidth);
        int valueRight = EditorAtEnd && _editor != null ? _editor.Left - LogicalToDeviceUnits(12) : Width - Inset;
        bool showValue = EditorAtEnd ? _value.Length > 0 : ShowValue;
        int textRight = EditorAtEnd && showValue || _editor == null ? valueRight - valueWidth : _editor.Left;
        int textWidth = Math.Max(0, textRight - LogicalToDeviceUnits(16) - Inset);
        int titleHeight = FluentStyle.UiFont.Height;
        int detailHeight = DetailFont.Height;
        bool hasDescription = _description.Length > 0;
        int blockHeight = hasDescription ? titleHeight + LogicalToDeviceUnits(2) + detailHeight : titleHeight;
        int y = (Height - blockHeight) / 2;

        TextRenderer.DrawText(g, _title, FluentStyle.UiFont, new Rectangle(Inset, y, textWidth, titleHeight), fore, flags);
        if (hasDescription)
            TextRenderer.DrawText(g, _description, DetailFont, new Rectangle(Inset, y + titleHeight + LogicalToDeviceUnits(2), textWidth, detailHeight), theme.MutedForegroundColor, flags);

        if (!showValue)
            return;

        TextFormatFlags right = TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        bool hasHint = _hint.Length > 0;
        int valueBlock = hasHint ? titleHeight + LogicalToDeviceUnits(2) + detailHeight : titleHeight;
        int vy = (Height - valueBlock) / 2;
        TextRenderer.DrawText(g, _value, FluentStyle.UiFontSemibold, new Rectangle(valueRight - valueWidth, vy, valueWidth, titleHeight), fore, right);
        if (hasHint)
            TextRenderer.DrawText(g, _hint, DetailFont, new Rectangle(valueRight - valueWidth, vy + titleHeight + LogicalToDeviceUnits(2), valueWidth, detailHeight), theme.MutedForegroundColor, right);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _detailFont?.Dispose();

        base.Dispose(disposing);
    }
}
