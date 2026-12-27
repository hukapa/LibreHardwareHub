// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Icons;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>
/// Base of the component cards. Every card reads the same way: what it is and how it is doing, two big figures, a few
/// lines of detail and how the day went. Derived cards only fill in the data. On the overview the size never changes, so it does
/// not move; a click opens the page of the device.
/// </summary>
public abstract partial class BentoCardBase : ClickableCard, IWrapGridItem
{
    /// <summary>Lines of detail that fit in a card.</summary>
    protected const int MaxRows = 4;

    private readonly Figure[] _figures = new Figure[2];
    private readonly List<(string Label, string Value, Color? Color)> _rows = new(MaxRows);
    private string _note = string.Empty;
    private string _badgeText;
    private Color _badgeColor;

    protected BentoCardBase(string title, HardwareType icon)
    {
        Title = title;
        Icon = FluentIcons.ForHardware(icon);
    }

    /// <summary>One of the two big numbers; the bar under it is only drawn when there is a <paramref name="Ratio" />.</summary>
    protected readonly record struct Figure(string Label, string Value, string Unit = null, float? Ratio = null, Color? Color = null);

    /// <summary>What the component is, in plain words ("Processador").</summary>
    public string Title { get; protected set; }

    /// <summary>The model, as the hardware reports it.</summary>
    public string Model { get; protected set; } = string.Empty;

    protected Image Icon { get; set; }

    /// <summary>The device the card stands for (a click opens the page of its kind).</summary>
    public IHardware Hardware { get; private set; }

    /// <summary>Quiet line at the bottom, for example the average and the maximum of the day.</summary>
    public string Note
    {
        get => _note;
        set
        {
            _note = value ?? string.Empty;
            Invalidate();
        }
    }

    /// <summary>Where a click leads.</summary>
    public string LinkText { get; set; } = L("Ver tudo");

    public bool FullRow => false;

    /// <summary>Reads the sensors of the device; <paramref name="all" /> is every device of the PC, for the cards that sum up several.</summary>
    public abstract void UpdateSensors(IHardware device, IList<IHardware> all);

    /// <summary>Starts a sensor update.</summary>
    protected void BeginUpdate(IHardware hardware)
    {
        Hardware = hardware;
        Model = hardware.Name;
        AccessibleName = $"{Title}, {Model}";
        _rows.Clear();
        _badgeText = null;
        Invalidate();
    }

    protected void SetFigures(Figure left, Figure right)
    {
        _figures[0] = left;
        _figures[1] = right;
    }

    /// <summary>Adds a line of detail; one without a value is left out.</summary>
    protected void AddRow(string label, string value, Color? color = null)
    {
        if (value != null && _rows.Count < MaxRows)
            _rows.Add((label, value, color));
    }

    protected void SetBadge(string text, Color color)
    {
        _badgeText = text;
        _badgeColor = color;
    }

    /// <summary>Sets the header badge from a value and its thresholds; the default words are the ones for a temperature.</summary>
    protected void SetBadge(float? value, float warn, float critical, string warning = null, string criticalText = null)
    {
        if (value is not float v)
            return;

        Theme theme = Theme.Current;
        if (v >= critical)
            SetBadge(criticalText ?? L("Muito quente"), theme.StateHotColor);
        else if (v >= warn)
            SetBadge(warning ?? L("Quente"), theme.StateWarmColor);
        else
            SetBadge(L("Normal"), theme.StateCoolColor);
    }

    /// <summary>A percentage with its bar; the number only takes a color past the limits, so color always means something.</summary>
    protected static Figure Percent(string label, float? value, float warn = float.MaxValue, float critical = float.MaxValue) =>
        new(label, value?.ToString("F0"), "%", value / 100f, StateColor(value, warn, critical));

    /// <inheritdoc cref="Percent" />
    protected static Figure Temperature(float? value, float warn, float critical) =>
        new(L("Temperatura"), value?.ToString("F0"), "°C", value / 100f, StateColor(value, warn, critical));

    /// <summary>Color of a value past its limits; null while it is normal.</summary>
    protected static Color? StateColor(float? value, float warn, float critical) =>
        value >= critical ? Theme.Current.StateHotColor : value >= warn ? Theme.Current.StateWarmColor : null;

    /// <summary>"8,8 de 15,7 GB (56 %)"; null without readings.</summary>
    protected static string UsedOfTotal(float? usedGb, float? totalGb) =>
        usedGb is float used && totalGb is > 0f and float total ? L($"{used:F1} de {total:F1} GB ({used / total * 100f:F0} %)") : null;
}
