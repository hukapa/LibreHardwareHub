// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Overlay;

/// <summary>
/// Live preview of the HUD over a mock game backdrop. It paints with the same <see cref="OverlayRenderer" />
/// and the same live readings as the real overlay. Dragging a reading switches to the free layout, starting from the
/// positions currently on screen; it sticks to the edges and the middle of the others (Alt moves freely) and the arrow
/// keys move the selected one pixel by pixel.
/// </summary>
internal sealed class OverlayPreviewCanvas : Control
{
    private const int MinLogicalHeight = 150;
    private const int MaxLogicalHeight = 360;
    private const int FreeLogicalHeight = 260;
    private const int SnapLogical = 7;

    private readonly OverlayConfig _config;
    private readonly OverlayRenderer _renderer;
    private OverlayMetricItem _hovered;
    private OverlayMetricItem _dragged;
    private OverlayMetricItem _selected;
    private Point _dragOffset;
    private Point _pressed;
    private bool _moving;
    private readonly SnapAxis _snapX = new();
    private readonly SnapAxis _snapY = new();
    private int? _guideX;
    private int? _guideY;
    private float _scale = 1f;

    public OverlayPreviewCanvas(OverlayConfig config, OverlayTelemetry telemetry)
    {
        _config = config;
        _renderer = new OverlayRenderer(config, telemetry, preview: true);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        AccessibleName = L("Pré-visualização do HUD");
        TabStop = true;
        Height = LogicalToDeviceUnits(MinLogicalHeight);
    }

    /// <summary>Raised when a reading was moved (at the end of the drag, or on each arrow key).</summary>
    public event Action LayoutEdited;

    private int Inset => LogicalToDeviceUnits(16);

    /// <summary>Call after a configuration change: forgets cached widths and fits the canvas height to the HUD.</summary>
    public void ConfigChanged()
    {
        _renderer.Invalidate();
        RefreshPreview();
    }

    /// <summary>Call when new readings arrived.</summary>
    public void RefreshPreview()
    {
        if (!IsHandleCreated)
            return;

        using (Graphics g = CreateGraphics())
            _renderer.Layout(g);

        // The free layout needs room around the readings to drag them into.
        bool free = _config.Layout == OverlayLayout.FreeCanvas;
        int wanted = Math.Clamp(_renderer.Size.Height + (Inset * (free ? 4 : 2)), LogicalToDeviceUnits(free ? FreeLogicalHeight : MinLogicalHeight), LogicalToDeviceUnits(MaxLogicalHeight));
        if (wanted != Height && _dragged == null)
            Height = wanted;

        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RefreshPreview();
    }

    // HUD coordinates of a canvas point (the HUD is drawn at the inset, scaled down when it does not fit).
    private Point ToHud(Point point) => new((int)((point.X - Inset) / _scale), (int)((point.Y - Inset) / _scale));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;

        Focus();
        _pressed = e.Location;
        _dragged = _selected = _renderer.HitTest(ToHud(e.Location));
        Capture = _dragged != null;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point hud = ToHud(e.Location);
        if (_dragged == null)
        {
            OverlayMetricItem hovered = _renderer.HitTest(hud);
            if (hovered != _hovered)
            {
                _hovered = hovered;
                Cursor = hovered != null ? Cursors.SizeAll : Cursors.Default;
                Invalidate();
            }

            return;
        }

        // A click only selects; the layout changes when the reading really moves.
        if (!_moving)
        {
            Size threshold = SystemInformation.DragSize;
            if (Math.Abs(e.X - _pressed.X) < threshold.Width && Math.Abs(e.Y - _pressed.Y) < threshold.Height)
                return;

            BeginMove();
        }

        int x = Math.Max(0, hud.X - _dragOffset.X);
        int y = Math.Max(0, hud.Y - _dragOffset.Y);
        _guideX = _guideY = null;
        if ((ModifierKeys & Keys.Alt) == 0)
        {
            Size size = BoundsOf(_dragged).Size;
            int tolerance = (int)(LogicalToDeviceUnits(SnapLogical) / _scale);
            x = Math.Max(0, _snapX.Snap(x, size.Width, tolerance, out _guideX));
            y = Math.Max(0, _snapY.Snap(y, size.Height, tolerance, out _guideY));
        }

        _dragged.GridX = x;
        _dragged.GridY = y;
        Invalidate();
    }

    // The other readings stay still during the drag, so their lines are collected once.
    private void BeginMove()
    {
        EnsureFreeLayout();
        _moving = true;
        Rectangle bounds = BoundsOf(_dragged);
        Point start = ToHud(_pressed);
        _dragOffset = new Point(start.X - bounds.X, start.Y - bounds.Y);
        _snapX.Clear();
        _snapY.Clear();
        foreach (OverlayRenderer.Row row in _renderer.Rows)
        {
            if (row.Item == _dragged)
                continue;

            _snapX.AddSpan(row.Bounds.X, row.Bounds.Width);
            _snapY.AddSpan(row.Bounds.Y, row.Bounds.Height);
        }
    }

    private void EnsureFreeLayout()
    {
        if (_config.Layout == OverlayLayout.FreeCanvas)
            return;

        _renderer.SeedFreePositions();
        _config.Layout = OverlayLayout.FreeCanvas;
    }

    private Rectangle BoundsOf(OverlayMetricItem item)
    {
        foreach (OverlayRenderer.Row row in _renderer.Rows)
        {
            if (row.Item == item)
                return row.Bounds;
        }

        return Rectangle.Empty;
    }

    protected override bool IsInputKey(Keys keyData) =>
        (_selected != null && (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down) || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int step = e.Shift ? 10 : 1;
        Size move = e.KeyCode switch
        {
            Keys.Left => new Size(-step, 0),
            Keys.Right => new Size(step, 0),
            Keys.Up => new Size(0, -step),
            Keys.Down => new Size(0, step),
            _ => Size.Empty
        };
        if (move.IsEmpty || _selected is not { Enabled: true } || _dragged != null)
            return;

        e.Handled = true;
        EnsureFreeLayout();
        _selected.GridX += move.Width;
        _selected.GridY += move.Height;
        TrimFreeMargins();
        LayoutEdited?.Invoke();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        _selected = null;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragged == null)
            return;

        _dragged = null;
        _guideX = _guideY = null;
        Capture = false;
        if (!_moving)
            return;

        _moving = false;
        TrimFreeMargins();
        LayoutEdited?.Invoke();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hovered != null)
        {
            _hovered = null;
            Invalidate();
        }
    }

    /// <summary>Moves all readings together so the free layout keeps a regular margin at its top-left corner.</summary>
    private void TrimFreeMargins()
    {
        int minX = int.MaxValue;
        int minY = int.MaxValue;
        foreach (OverlayMetricItem item in _config.MetricItems)
        {
            if (!item.Enabled)
                continue;

            minX = Math.Min(minX, item.GridX);
            minY = Math.Min(minY, item.GridY);
        }

        if (minX == int.MaxValue)
            return;

        int margin = _config.Spacing + 4;
        foreach (OverlayMetricItem item in _config.MetricItems)
        {
            item.GridX += margin - minX;
            item.GridY += margin - minY;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Theme theme = Theme.Current;
        Rectangle bounds = ClientRectangle;

        // Mock game scene: dark backdrop with a faint grid, so transparency and shadows can be judged.
        using (LinearGradientBrush backdrop = new(bounds, Color.FromArgb(34, 40, 52), Color.FromArgb(14, 16, 22), 60f))
            g.FillRectangle(backdrop, bounds);
        using (Pen mesh = new(Color.FromArgb(14, Color.White)))
        {
            int step = LogicalToDeviceUnits(32);
            for (int x = step; x < bounds.Width; x += step)
                g.DrawLine(mesh, x, 0, x, bounds.Height);
            for (int y = step; y < bounds.Height; y += step)
                g.DrawLine(mesh, 0, y, bounds.Width, y);
        }

        Size size = _renderer.Layout(g);
        if (size.IsEmpty)
        {
            TextRenderer.DrawText(g, L("Nenhuma leitura ativa. Ative pelo menos uma em \"Leituras\"."), FluentStyle.UiFont, bounds,
                                  Color.FromArgb(170, 175, 190), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        int inset = Inset;
        // The scale stays put during a drag: the HUD grows as a reading moves out, and rescaling would pull it from the cursor.
        if (!_moving)
        {
            _scale = Math.Min(1f, Math.Min((bounds.Width - (inset * 2)) / (float)size.Width, (bounds.Height - (inset * 2)) / (float)size.Height));
            _scale = Math.Max(0.1f, _scale);
        }

        GraphicsState state = g.Save();
        g.TranslateTransform(inset, inset);
        g.ScaleTransform(_scale, _scale);
        _renderer.Draw(g, Point.Empty);

        OverlayMetricItem marked = _dragged ?? _hovered ?? _selected;
        if (marked != null)
        {
            foreach (OverlayRenderer.Row row in _renderer.Rows)
            {
                if (row.Item != marked)
                    continue;

                using Pen outline = new(theme.AccentColor, 1.5f / _scale) { DashStyle = marked == _selected ? DashStyle.Solid : DashStyle.Dash };
                g.SmoothingMode = SmoothingMode.None;
                g.DrawRectangle(outline, Rectangle.Inflate(row.Bounds, 3, 1));
            }
        }

        g.Restore(state);
        if (_guideX != null || _guideY != null)
        {
            using Pen guide = new(theme.AccentColor);
            g.SmoothingMode = SmoothingMode.None;
            if (_guideX is { } lineX)
                g.DrawLine(guide, inset + (lineX * _scale), 0, inset + (lineX * _scale), bounds.Height);
            if (_guideY is { } lineY)
                g.DrawLine(guide, 0, inset + (lineY * _scale), bounds.Width, inset + (lineY * _scale));
        }

        string hint = _moving ? L($"{_dragged.DisplayName}: {_dragged.GridX}, {_dragged.GridY}  ·  Alt move sem encaixar")
            : _selected != null ? L("Setas movem 1 px, Shift + setas 10 px")
            : _config.Layout == OverlayLayout.FreeCanvas ? L("Arraste as leituras: encaixam nas linhas das outras")
            : L("Arraste uma leitura para passar a disposição livre");
        if (_scale < 0.99f)
            hint += $"  ·  {_scale * 100f:F0}%";

        Rectangle hintBounds = new(0, bounds.Height - LogicalToDeviceUnits(22), bounds.Width - LogicalToDeviceUnits(10), LogicalToDeviceUnits(18));
        TextRenderer.DrawText(g, hint, FluentStyle.UiFontSmall, hintBounds, Color.FromArgb(130, 136, 150),
                              TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _renderer.Dispose();

        base.Dispose(disposing);
    }
}
