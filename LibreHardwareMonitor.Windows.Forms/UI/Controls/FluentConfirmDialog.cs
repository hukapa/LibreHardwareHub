// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI.Controls;

/// <summary>
/// Themed yes/no question with the confirming button on the right (red for a destructive action). For what cannot be undone
/// it also asks for a tick on a sentence that says so; the confirming button only works after it.
/// </summary>
public sealed class FluentConfirmDialog : Form
{
    private FluentConfirmDialog(string title, string message, string confirmText, bool destructive, string acknowledge)
    {
        Theme theme = Theme.Current;
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Icon = EmbeddedResources.AppIcon;
        BackColor = theme.BackgroundColor;
        ForeColor = theme.ForegroundColor;
        Font = FluentStyle.UiFont;
        AutoScaleMode = AutoScaleMode.None; // sizes below are already in device units

        int pad = LogicalToDeviceUnits(18);
        int width = LogicalToDeviceUnits(460);
        Size text = TextRenderer.MeasureText(message, Font, new Size(width - (pad * 2), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        Label body = new()
        {
            Text = message,
            AutoSize = false,
            UseMnemonic = false,
            Location = new Point(pad, pad),
            Size = new Size(width - (pad * 2), text.Height + LogicalToDeviceUnits(4)),
            BackColor = theme.BackgroundColor,
            ForeColor = theme.ForegroundColor
        };

        int y = body.Bottom + LogicalToDeviceUnits(18);
        FluentButton cancel = PageMetrics.FitButton(new FluentButton { Text = L("Cancelar") });
        FluentButton confirm = PageMetrics.FitButton(new FluentButton { Text = confirmText, Variant = destructive ? FluentButtonVariant.Danger : FluentButtonVariant.Accent });
        if (acknowledge != null)
        {
            CheckBox tick = new()
            {
                Text = acknowledge,
                UseMnemonic = false,
                AutoSize = false,
                Location = new Point(pad, y),
                Size = new Size(width - (pad * 2), LogicalToDeviceUnits(24)),
                BackColor = theme.BackgroundColor,
                ForeColor = theme.ForegroundColor
            };
            tick.CheckedChanged += (_, _) => confirm.Enabled = tick.Checked;
            confirm.Enabled = false;
            Controls.Add(tick);
            y = tick.Bottom + LogicalToDeviceUnits(18);
        }

        confirm.Location = new Point(width - pad - confirm.Width, y);
        cancel.Location = new Point(confirm.Left - LogicalToDeviceUnits(8) - cancel.Width, y);

        ClientSize = new Size(width, y + confirm.Height + pad);
        Controls.AddRange(new Control[] { body, cancel, confirm });
        confirm.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                e.Handled = true;
            }
        };

        // A destructive action is never the default: Enter does nothing until a button is focused.
        ActiveControl = cancel;
    }

    /// <summary>Shows the question and returns true when the user confirmed.</summary>
    /// <param name="acknowledge">Sentence the user has to tick before confirming; for actions that lose data for good.</param>
    public static bool Ask(IWin32Window owner, string title, string message, string confirmText, bool destructive = false, string acknowledge = null)
    {
        using FluentConfirmDialog dialog = new(title, message, confirmText, destructive, acknowledge);
        return dialog.ShowDialog(owner) == DialogResult.OK;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.Current.ApplyTitleBar(this);
    }
}
