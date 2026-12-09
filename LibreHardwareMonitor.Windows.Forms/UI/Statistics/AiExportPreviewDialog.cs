// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// Shows the exact text of the AI export before it leaves the application: nothing is sent anywhere, the user reads it
/// and copies it to the clipboard.
/// </summary>
public sealed class AiExportPreviewDialog : Form
{
    private readonly Font _textFont = FluentStyle.CreateMonoFont(9f, FontStyle.Regular);
    private readonly string _markdown;
    private readonly Label _status;

    private AiExportPreviewDialog(string markdown)
    {
        _markdown = markdown;
        Theme theme = Theme.Current;
        Text = "Diagnóstico para IA";
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Icon = EmbeddedResources.AppIcon;
        BackColor = theme.BackgroundColor;
        ForeColor = theme.ForegroundColor;
        Font = FluentStyle.UiFont;
        AutoScaleMode = AutoScaleMode.None;

        int pad = LogicalToDeviceUnits(14);
        ClientSize = new Size(LogicalToDeviceUnits(760), LogicalToDeviceUnits(560));
        MinimumSize = new Size(LogicalToDeviceUnits(480), LogicalToDeviceUnits(320));
        Padding = new Padding(pad);

        Label intro = new()
        {
            Dock = DockStyle.Top,
            Height = LogicalToDeviceUnits(40),
            Text = "Este é o texto exato que será copiado. Nada é enviado pela aplicação: cole-o no assistente de IA que preferir.",
            ForeColor = theme.MutedForegroundColor,
            BackColor = theme.BackgroundColor
        };

        TextBox text = new()
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            BorderStyle = BorderStyle.FixedSingle,
            Font = _textFont,
            BackColor = theme.SurfaceColor,
            ForeColor = theme.ForegroundColor,
            Text = markdown.Replace("\n", Environment.NewLine)
        };

        int bytes = Encoding.UTF8.GetByteCount(markdown);
        _status = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = $"{bytes:N0} de {AiDiagnosticsExporter.MaxBytes:N0} bytes",
            ForeColor = theme.MutedForegroundColor,
            BackColor = theme.BackgroundColor
        };

        FluentButton copy = PageMetrics.FitButton(new FluentButton { Text = "Copiar para Área de Transferência", Variant = FluentButtonVariant.Accent });
        FluentButton close = PageMetrics.FitButton(new FluentButton { Text = "Fechar" });
        copy.Click += (_, _) => Copy();
        close.Click += (_, _) => Close();

        Panel footer = new() { Dock = DockStyle.Bottom, Height = copy.Height + LogicalToDeviceUnits(12), BackColor = theme.BackgroundColor };
        copy.Anchor = close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        footer.Controls.Add(_status);
        footer.Controls.Add(copy);
        footer.Controls.Add(close);
        footer.Layout += (_, _) =>
        {
            int y = footer.Height - copy.Height;
            close.Location = new Point(footer.Width - close.Width, y);
            copy.Location = new Point(close.Left - LogicalToDeviceUnits(8) - copy.Width, y);
            _status.Bounds = new Rectangle(0, y, Math.Max(0, copy.Left - LogicalToDeviceUnits(8)), copy.Height);
        };

        Controls.Add(text);
        Controls.Add(intro);
        Controls.Add(footer);
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
                e.Handled = true;
            }
        };

        ActiveControl = copy;
    }

    public static void Show(IWin32Window owner, string markdown)
    {
        using AiExportPreviewDialog dialog = new(markdown);
        dialog.ShowDialog(owner);
    }

    /// <summary>Reads and analyses the period off the UI thread, then shows the preview (the button is disabled meanwhile).</summary>
    public static async void ShowFor(Control source, TelemetryHistoryService history, IComputer computer, HistoryPeriod period)
    {
        string hardware = AiDiagnosticsExporter.DescribeHardware(computer);
        bool names = history.IncludeProcessNames;
        source.Enabled = false;
        try
        {
            string markdown = await Task.Run(() => AiDiagnosticsExporter.Build(HistoryAnalysis.Load(history, period, DateTime.UtcNow), hardware, names));
            if (!source.IsDisposed && source.FindForm() is { } form)
                Show(form, markdown);
        }
        finally
        {
            if (!source.IsDisposed)
                source.Enabled = true;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.Current.ApplyTitleBar(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _textFont.Dispose();

        base.Dispose(disposing);
    }

    private void Copy()
    {
        try
        {
            Clipboard.SetText(_markdown.Replace("\n", Environment.NewLine));
            _status.Text = "Copiado. Pode colar no assistente de IA.";
        }
        catch (ExternalException)
        {
            // Another application holds the clipboard open.
            _status.Text = "A área de transferência está ocupada; tente novamente.";
        }
    }
}
