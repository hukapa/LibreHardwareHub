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
/// Drop-down menu of a button, bound to the options of the user: the check marks are read when it opens, and it stays open
/// while options are switched on and off.
/// </summary>
public sealed class OptionsMenu : ContextMenuStrip
{
    private readonly Control _button;

    public OptionsMenu(Control button)
    {
        _button = button;
        Renderer = new ThemedToolStripRenderer();
        Font = FluentStyle.UiFont;
        ShowCheckMargin = true;
        ShowImageMargin = false;
        button.Click += (_, _) => Show(button, new Point(0, button.Height + LogicalToDeviceUnits(4)));
        button.Disposed += (_, _) => Dispose();
        KeepOpen(this);
    }

    public void AddAction(string text, Action action, ToolStripMenuItem parent = null) =>
        Add(new ToolStripMenuItem(text, null, (_, _) =>
        {
            Close();
            action();
        }), parent);

    public void AddSwitch(string text, UserOption option, ToolStripMenuItem parent = null)
    {
        ToolStripMenuItem item = new(text, null, (_, _) => option.Value = !option.Value);
        option.Changed += (_, _) => item.Checked = option.Value;
        Add(item, parent);
    }

    /// <summary>A submenu to pick one of the choices of <paramref name="group" />.</summary>
    public void AddChoices(string text, UserRadioGroup group, ToolStripMenuItem parent = null)
    {
        ToolStripMenuItem menu = AddSubmenu(text, parent);
        for (int i = 0; i < group.Texts.Count; i++)
        {
            int index = i;
            menu.DropDownItems.Add(new ToolStripRadioButtonMenuItem(group.Texts[i], null, (_, _) => group.Value = index));
        }

        group.Changed += (_, _) =>
        {
            for (int i = 0; i < menu.DropDownItems.Count; i++)
                ((ToolStripMenuItem)menu.DropDownItems[i]).Checked = i == group.Value;
        };
    }

    public ToolStripMenuItem AddSubmenu(string text, ToolStripMenuItem parent = null)
    {
        ToolStripMenuItem menu = new(text);
        KeepOpen(menu.DropDown);
        Add(menu, parent);
        return menu;
    }

    public void AddLine() => Items.Add(new ToolStripSeparator());

    private void Add(ToolStripItem item, ToolStripMenuItem parent) => (parent?.DropDownItems ?? Items).Add(item);

    private static void KeepOpen(ToolStripDropDown menu) =>
        menu.Closing += (_, e) => e.Cancel = e.CloseReason == ToolStripDropDownCloseReason.ItemClicked;
}
