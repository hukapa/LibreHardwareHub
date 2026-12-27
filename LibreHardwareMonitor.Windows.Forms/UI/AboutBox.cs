// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI;

public sealed partial class AboutBox : Form
{
    public AboutBox()
    {
        InitializeComponent();
        Icon = EmbeddedResources.AppIcon;
        using (Icon logo = new(EmbeddedResources.AppIcon, 48, 48))
            pictureBox1.Image = logo.ToBitmap();
        FormClosed += (_, _) => pictureBox1.Image?.Dispose();
        Font = SystemFonts.MessageBoxFont;
        Text = L($"Sobre o {AppInfo.Name}");
        label1.Text = AppInfo.Name;
        label2.Text = "Copyright © LibreHardwareHub Contributors";
        label3.Text = L($"Versão {Application.ProductVersion}");
        projectLinkLabel.Links.Remove(projectLinkLabel.Links[0]);
        projectLinkLabel.Links.Add(0, projectLinkLabel.Text.Length, "https://github.com/hukapa/LibreHardwareHub");
        licenseLinkLabel.Links.Remove(licenseLinkLabel.Links[0]);
        licenseLinkLabel.Links.Add(0, licenseLinkLabel.Text.Length, "https://www.mozilla.org/en-US/MPL/2.0/");
        Theme.Current.Apply(this);
    }

    private void LinkLabel_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
    {
        try
        {
            using Process _ = Process.Start(new ProcessStartInfo(e.Link.LinkData.ToString())
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // No browser could be started; the address is fixed (https) and shown as text.
        }
    }
}
