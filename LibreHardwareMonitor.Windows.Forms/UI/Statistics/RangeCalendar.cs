// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// Month grid that only offers days with data. One click marks a day, which the button below shows alone; a click on a
/// second day shows the interval between the two. Arrow keys, Page Up/Down and Enter do the same without the mouse.
/// </summary>
public sealed class RangeCalendar : Control
{
    private const int CellWidth = 38;
    private const int CellHeight = 32;
    private const int Pad = 10;
    private const int HeaderHeight = 34;
    private const int WeekHeight = 22;
    private const int FooterHeight = 40;
    private const int PreviousHit = -2;
    private const int NextHit = -3;
    private const int ApplyHit = -4;
    private const TextFormatFlags Center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");
    private static readonly string[] Week = { "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb", "Dom" };

    private readonly HashSet<DateTime> _recorded;
    private readonly Action<HistoryRange> _choose;
    private readonly DateTime _firstMonth;
    private DateTime _month;
    private DateTime _cursor;
    private DateTime? _start;
    private DateTime? _end;
    private int _hover = -1;

    public RangeCalendar(HashSet<DateTime> recorded, HistoryRange current, Action<HistoryRange> choose)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        _recorded = recorded;
        _choose = choose;
        if (current.Period == HistoryPeriod.Custom)
            (_start, _end) = (current.FirstDay, current.LastDay);

        _cursor = _end ?? DateTime.Today;
        _month = MonthOf(_cursor);
        _firstMonth = MonthOf(recorded.Count > 0 ? recorded.Min() : DateTime.Today);
        AccessibleName = "Calendário";
        Size = new Size(LogicalToDeviceUnits((CellWidth * 7) + (Pad * 2)), LogicalToDeviceUnits(HeaderHeight + WeekHeight + (CellHeight * 6) + FooterHeight + Pad));
    }

    private event EventHandler Done;

    /// <summary>Drops the calendar under <paramref name="anchor" />; it closes on a choice, Escape or a click outside.</summary>
    public static void Open(Control anchor, HashSet<DateTime> recorded, HistoryRange current, Action<HistoryRange> choose)
    {
        RangeCalendar calendar = new(recorded, current, choose);
        ToolStripDropDown popup = new() { Padding = Padding.Empty, DropShadowEnabled = true };
        popup.Items.Add(new ToolStripControlHost(calendar) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = calendar.Size });
        calendar.Done += (_, _) => popup.Close();
        popup.Closed += (_, _) => anchor.BeginInvoke(new Action(popup.Dispose));
        popup.Show(anchor, new Point(0, anchor.Height + 4));
        calendar.Focus();
    }

    private static DateTime MonthOf(DateTime day) => new(day.Year, day.Month, 1);

    // The first cell is the Monday on or before the first of the month.
    private DateTime CellDay(int index) => _month.AddDays(index - (((int)_month.DayOfWeek + 6) % 7));

    private bool Available(DateTime day) => day <= DateTime.Today && _recorded.Contains(day);

    private Rectangle CellBounds(int index) => new(LogicalToDeviceUnits(Pad + (index % 7 * CellWidth)),
        LogicalToDeviceUnits(HeaderHeight + WeekHeight + (index / 7 * CellHeight)), LogicalToDeviceUnits(CellWidth), LogicalToDeviceUnits(CellHeight));

    private Rectangle PreviousBounds => new(LogicalToDeviceUnits(Pad), LogicalToDeviceUnits(4), LogicalToDeviceUnits(30), LogicalToDeviceUnits(26));

    private Rectangle NextBounds => new(Width - LogicalToDeviceUnits(Pad + 30), LogicalToDeviceUnits(4), LogicalToDeviceUnits(30), LogicalToDeviceUnits(26));

    private Rectangle ApplyBounds => new(LogicalToDeviceUnits(Pad), Height - LogicalToDeviceUnits(FooterHeight), Width - LogicalToDeviceUnits(Pad * 2), LogicalToDeviceUnits(30));

    private int HitTest(Point point)
    {
        if (PreviousBounds.Contains(point))
            return PreviousHit;
        if (NextBounds.Contains(point))
            return NextHit;
        if (_start != null && _end == null && ApplyBounds.Contains(point))
            return ApplyHit;

        for (int i = 0; i < 42; i++)
        {
            if (CellBounds(i).Contains(point))
                return i;
        }

        return -1;
    }

    private void ShowMonth(int offset)
    {
        DateTime month = _month.AddMonths(offset);
        if (month < _firstMonth || month > MonthOf(DateTime.Today))
            return;

        _month = month;
        Invalidate();
    }

    private void Pick(DateTime day)
    {
        if (!Available(day))
            return;

        if (_start == null || _end != null || day == _start)
        {
            (_start, _end) = (day, null);
            Invalidate();
            return;
        }

        Apply(HistoryRange.Days(_start.Value, day));
    }

    private void Apply(HistoryRange range)
    {
        Done?.Invoke(this, EventArgs.Empty);
        _choose(range);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hover = HitTest(e.Location);
        if (hover == _hover)
            return;

        _hover = hover;
        Cursor = hover == PreviousHit || hover == NextHit || hover == ApplyHit || (hover >= 0 && Available(CellDay(hover))) ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;

        int hit = HitTest(e.Location);
        if (hit == PreviousHit)
            ShowMonth(-1);
        else if (hit == NextHit)
            ShowMonth(1);
        else if (hit == ApplyHit)
            Apply(HistoryRange.Days(_start.Value, _start.Value));
        else if (hit >= 0)
        {
            _cursor = CellDay(hit);
            Pick(_cursor);
        }
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Enter || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int days = e.KeyCode switch { Keys.Left => -1, Keys.Right => 1, Keys.Up => -7, Keys.Down => 7, _ => 0 };
        if (days != 0)
        {
            DateTime cursor = _cursor.AddDays(days);
            if (MonthOf(cursor) >= _firstMonth && cursor <= DateTime.Today)
            {
                _cursor = cursor;
                _month = MonthOf(cursor);
                Invalidate();
            }
        }
        else if (e.KeyCode is Keys.PageUp or Keys.PageDown)
            ShowMonth(e.KeyCode == Keys.PageUp ? -1 : 1);
        else if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            // Enter twice on the same day shows that day alone.
            if (_end == null && _start == _cursor)
                Apply(HistoryRange.Days(_cursor, _cursor));
            else
                Pick(_cursor);
        }
        else if (e.KeyCode == Keys.Escape)
            Done?.Invoke(this, EventArgs.Empty);
        else
            return;

        e.Handled = e.SuppressKeyPress = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(theme.SurfaceColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float radius = LogicalToDeviceUnits(FluentStyle.ControlCornerLogical);

        TextRenderer.DrawText(g, _month.ToString("MMMM 'de' yyyy", Pt).ToUpper(Pt)[..1] + _month.ToString("MMMM 'de' yyyy", Pt)[1..], FluentStyle.UiFontSemibold,
            new Rectangle(0, PreviousBounds.Y, Width, PreviousBounds.Height), theme.ForegroundColor, Center);
        TextRenderer.DrawText(g, "<", FluentStyle.UiFontSemibold, PreviousBounds, _month > _firstMonth ? theme.ForegroundColor : theme.SurfaceStrokeColor, Center);
        TextRenderer.DrawText(g, ">", FluentStyle.UiFontSemibold, NextBounds, _month < MonthOf(DateTime.Today) ? theme.ForegroundColor : theme.SurfaceStrokeColor, Center);

        for (int i = 0; i < 7; i++)
        {
            Rectangle cell = CellBounds(i);
            TextRenderer.DrawText(g, Week[i], FluentStyle.UiFontSmall, new Rectangle(cell.X, LogicalToDeviceUnits(HeaderHeight), cell.Width, LogicalToDeviceUnits(WeekHeight)), theme.MutedForegroundColor, Center);
        }

        DateTime? last = _end ?? _start;
        for (int i = 0; i < 42; i++)
        {
            DateTime day = CellDay(i);
            if (day.Month != _month.Month)
                continue;

            Rectangle cell = Rectangle.Inflate(CellBounds(i), -2, -2);
            bool available = Available(day);
            bool end = day == _start || day == _end;
            if (end)
                FluentStyle.FillRounded(g, theme.AccentColor, cell, radius);
            else if (_start != null && day > _start && day < last)
                FluentStyle.FillRounded(g, FluentStyle.Blend(theme.SurfaceColor, theme.AccentColor, 0.25), cell, radius);
            else if (i == _hover && available)
                FluentStyle.FillRounded(g, FluentStyle.Blend(theme.SurfaceColor, theme.ForegroundColor, 0.1), cell, radius);

            if (Focused && day == _cursor)
                FluentStyle.DrawRounded(g, theme.ForegroundColor, cell, radius);

            Color text = end ? theme.AccentForegroundColor : available ? theme.ForegroundColor : FluentStyle.Blend(theme.SurfaceColor, theme.MutedForegroundColor, 0.45);
            TextRenderer.DrawText(g, day.Day.ToString(), available ? FluentStyle.UiFontSemibold : FluentStyle.UiFont, cell, text, Center);
        }

        if (_start != null && _end == null)
        {
            FluentStyle.FillRounded(g, FluentStyle.Blend(theme.SurfaceColor, theme.ForegroundColor, _hover == ApplyHit ? 0.15 : 0.07), ApplyBounds, radius);
            TextRenderer.DrawText(g, "Ver só este dia", FluentStyle.UiFontSemibold, ApplyBounds, theme.ForegroundColor, Center);
        }
        else
            TextRenderer.DrawText(g, "Escolha um dia, ou dois para um intervalo", FluentStyle.UiFontSmall, ApplyBounds, theme.MutedForegroundColor, Center);

        FluentStyle.DrawRounded(g, theme.SurfaceStrokeColor, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 1);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }
}
