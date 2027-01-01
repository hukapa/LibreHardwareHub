// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware.Gpu;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>Explains why the graphics card has fewer PCI Express lanes than it supports and what to do about it.</summary>
public sealed class NarrowLinkCard : FluentSectionCard
{
    private readonly NoteLabel _note = new(string.Empty);

    public NarrowLinkCard()
    {
        Title = L("A placa gráfica não está a usar a ligação toda");
        AutoHeight = true;

        FluentButton dismiss = PageMetrics.FitButton(new FluentButton { Text = L("Não voltar a avisar") });
        dismiss.Click += (_, _) => Dismissed?.Invoke(this, EventArgs.Empty);
        ToolbarRow actions = new() { OnSurface = true, Height = dismiss.Height };
        actions.Controls.Add(dismiss);

        StackPanel content = new() { OnSurface = true, Gap = 0, Dock = DockStyle.Top };
        content.Controls.Add(_note);
        content.Controls.Add(actions);
        Controls.Add(content);
    }

    /// <summary>Raised when the user does not want to be told again.</summary>
    public event EventHandler Dismissed;

    public void Set(PcieLink link) =>
        _note.Text = L($"Está a usar {link.Width} das {link.MaxWidth} vias PCIe que suporta, o que pode tirar desempenho nos jogos. Quase sempre quer dizer que está no slot errado ou mal encaixada.")
                     + "\n\n" + L("Desligue o PC e a fonte e passe a placa para o slot comprido mais perto do processador, até ouvir o clique. Se já lá está, retire-a e volte a encaixá-la.")
                     + "\n\n" + L("Numa caixa externa, ou se montou a placa assim de propósito, é normal.");
}
