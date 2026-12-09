// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// Shows the exact text of the AI export before it leaves the application: nothing is sent anywhere, the user reads it
/// and copies it (button or Ctrl+C) to paste in the assistant of their choice.
/// </summary>
public sealed class AiExportPreviewDialog : Form
{
    private const string CopyText = "Copiar para a área de transferência";

    private readonly Font _titleFont = FluentStyle.CreateUiFont(FontStyle.Bold, 13f);
    private readonly Font _textFont = FluentStyle.CreateMonoFont(9.5f, FontStyle.Regular);
    private readonly string _markdown;
    private readonly TextBox _text;
    private readonly FeedbackButton _copy;

    private AiExportPreviewDialog(string markdown, bool includesNames)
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
        ClientSize = new Size(LogicalToDeviceUnits(780), LogicalToDeviceUnits(600));
        MinimumSize = new Size(LogicalToDeviceUnits(520), LogicalToDeviceUnits(380));
        Padding = new Padding(LogicalToDeviceUnits(20), LogicalToDeviceUnits(16), LogicalToDeviceUnits(20), LogicalToDeviceUnits(16));

        // Header: title, one line on what to do with it, then size and privacy as badges.
        Label title = new() { Text = "Diagnóstico pronto para a IA", AutoSize = true, Font = _titleFont, ForeColor = theme.ForegroundColor };
        Label subtitle = new()
        {
            Text = "Resumo do histórico em Markdown, pronto a colar num assistente de IA. Nada é enviado pela aplicação.",
            AutoSize = true,
            ForeColor = theme.MutedForegroundColor
        };
        int bytes = Encoding.UTF8.GetByteCount(markdown);
        FluentBadge size = new();
        size.SetBadge(string.Format(CultureInfo.GetCultureInfo("pt-PT"), "{0:F1} KB de {1:F0} KB", bytes / 1024.0, AiDiagnosticsExporter.MaxBytes / 1024.0), BadgeStyle.Neutral);
        FluentBadge privacy = new();
        privacy.SetBadge(includesNames ? "Nomes de processos incluídos" : "Nomes de processos ocultos", includesNames ? BadgeStyle.Neutral : BadgeStyle.Success);

        Panel header = new() { Dock = DockStyle.Top, BackColor = theme.BackgroundColor };
        header.Controls.AddRange(new Control[] { title, subtitle, size, privacy });
        int gap = LogicalToDeviceUnits(4);
        subtitle.Top = title.PreferredHeight + gap;
        size.Top = privacy.Top = subtitle.Bottom + LogicalToDeviceUnits(10);
        privacy.Left = size.Right + LogicalToDeviceUnits(8);
        header.Height = size.Bottom + LogicalToDeviceUnits(14);

        // Preview: monospace text on the card surface, with inner margins and a 1 px stroke around it.
        _text = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            BorderStyle = BorderStyle.None,
            Font = _textFont,
            BackColor = theme.SurfaceColor,
            ForeColor = theme.ForegroundColor,
            Text = markdown.Replace("\n", Environment.NewLine)
        };
        _text.HandleCreated += (_, _) =>
        {
            if (theme.IsDark)
                SetWindowTheme(_text.Handle, "DarkMode_Explorer", null);
        };
        Panel surface = new() { Dock = DockStyle.Fill, BackColor = theme.SurfaceColor, Padding = new Padding(LogicalToDeviceUnits(14), LogicalToDeviceUnits(10), LogicalToDeviceUnits(4), LogicalToDeviceUnits(10)) };
        surface.Controls.Add(_text);
        Panel frame = new() { Dock = DockStyle.Fill, BackColor = theme.SurfaceStrokeColor, Padding = new Padding(1) };
        frame.Controls.Add(surface);

        // Footer: shortcuts on the left, the primary copy button and Fechar on the right.
        _copy = PageMetrics.FitButton(new FeedbackButton { Text = CopyText, Variant = FluentButtonVariant.Accent });
        FluentButton close = PageMetrics.FitButton(new FluentButton { Text = "Fechar" });
        _copy.Click += (_, _) => Copy();
        close.Click += (_, _) => Close();
        Label hint = new()
        {
            Text = "Ctrl+C copia tudo  ·  Esc fecha",
            AutoSize = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = FluentStyle.UiFontSmall,
            ForeColor = theme.MutedForegroundColor
        };

        Panel footer = new() { Dock = DockStyle.Bottom, Height = _copy.Height + LogicalToDeviceUnits(16), BackColor = theme.BackgroundColor };
        footer.Controls.AddRange(new Control[] { hint, _copy, close });
        footer.Layout += (_, _) =>
        {
            int y = footer.Height - _copy.Height;
            close.Location = new Point(footer.Width - close.Width, y);
            _copy.Location = new Point(close.Left - LogicalToDeviceUnits(8) - _copy.Width, y);
            hint.Bounds = new Rectangle(0, y, Math.Max(0, _copy.Left - LogicalToDeviceUnits(8)), _copy.Height);
        };

        Controls.Add(frame);
        Controls.Add(header);
        Controls.Add(footer);
        KeyPreview = true;
        KeyDown += OnKeyDown;
        ActiveControl = _copy;
    }

    public static void Show(IWin32Window owner, string markdown, bool includesNames)
    {
        using AiExportPreviewDialog dialog = new(markdown, includesNames);
        dialog.ShowDialog(owner);
    }

    /// <summary>Reads and analyses the period off the UI thread, then shows the preview (the button is disabled meanwhile).</summary>
    public static async void ShowFor(Control source, TelemetryHistoryService history, IComputer computer, HistoryPeriod period)
    {
        bool names = history.IncludeProcessNames;
        source.Enabled = false;
        try
        {
            string markdown = await HistoryActions.BuildMarkdownAsync(history, computer, period);
            if (!source.IsDisposed && source.FindForm() is { } form)
                Show(form, markdown, names);
        }
        finally
        {
            if (!source.IsDisposed)
                source.Enabled = true;
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (e.Control && e.KeyCode == Keys.C && !(ActiveControl == _text && _text.SelectionLength > 0))
        {
            // Ctrl+C copies everything, unless the user selected part of the text (then the text box copies the selection).
            Copy();
            e.Handled = e.SuppressKeyPress = true;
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
        {
            KeyDown -= OnKeyDown;
            _titleFont.Dispose();
            _textFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private void Copy() => _copy.Flash(HistoryActions.TryCopy(_markdown) ? HistoryActions.CopiedText : HistoryActions.BusyText);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string subAppName, string subIdList);
}
