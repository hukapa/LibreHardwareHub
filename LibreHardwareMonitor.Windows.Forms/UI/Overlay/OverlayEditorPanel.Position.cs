// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;

namespace LibreHardwareMonitor.Windows.Forms.UI.Overlay;

/// <summary>Studio card for where the HUD sits on the screen and whether it reacts to the mouse.</summary>
public sealed partial class OverlayEditorPanel
{
    private Control BuildPositionCard()
    {
        FluentSectionCard card = new()
        {
            Title = L("Posição e interação"),
            Subtitle = L("Onde o HUD fica no ecrã e se reage ao rato."),
            AutoHeight = true
        };

        FluentButton clickThrough = new();
        clickThrough.Click += (_, _) =>
        {
            _config.ClickThrough = !_config.ClickThrough;
            Changed(true);
        };
        _sync.Add(() =>
        {
            clickThrough.Text = _config.ClickThrough ? L("Bloqueado: os cliques passam para o jogo") : L("Desbloqueado: arraste o HUD no ecrã");
            clickThrough.IsActive = !_config.ClickThrough;
        });

        FluentComboBox anchor = new();
        foreach ((OverlayAnchor _, string text) in Anchors)
            anchor.Items.Add(text);
        anchor.SelectedIndexChanged += (_, _) =>
        {
            if (_syncing || anchor.SelectedIndex < 0)
                return;

            _config.Anchor = Anchors[anchor.SelectedIndex].Anchor;
            Changed();
        };
        _sync.Add(() => anchor.SelectedIndex = Array.FindIndex(Anchors, a => a.Anchor == _config.Anchor));

        FluentComboBox screen = new();
        screen.Items.Add(L("Ecrã principal"));
        Screen[] screens = Screen.AllScreens;
        for (int i = 0; i < screens.Length; i++)
            screen.Items.Add(L($"Ecrã {i + 1} ({screens[i].Bounds.Width} x {screens[i].Bounds.Height})"));
        screen.SelectedIndexChanged += (_, _) =>
        {
            if (_syncing || screen.SelectedIndex < 0)
                return;

            _config.ScreenIndex = screen.SelectedIndex - 1;
            Changed();
        };
        _sync.Add(() => screen.SelectedIndex = Math.Clamp(_config.ScreenIndex + 1, 0, screen.Items.Count - 1));

        // Drag mode is the exception: while the HUD is unlocked a quiet warning reminds the player to lock it.
        ToolbarRow dragWarning = Row();
        dragWarning.Controls.Add(new FluentBadge { Height = LogicalToDeviceUnits(24) });
        _sync.Add(() =>
        {
            ((FluentBadge)dragWarning.Controls[0]).SetBadge(L("Modo de arrasto ativo - bloqueie antes de jogar"), BadgeStyle.Warning);
            dragWarning.Visible = !_config.ClickThrough;
        });

        NoteLabel note = new(L("Nota de jogos: para o HUD aparecer sobre jogos como League of Legends, selecione o modo Sem Bordas (Borderless) nas definições de vídeo do jogo. Zero injeção de DLLs (seguro com anti-cheats)."));

        return Stack(card,
            new SettingRow(L("Interação com o rato"), L("Alterna também com o atalho Bloquear/mover"), clickThrough, false) { ShowDivider = false },
            dragWarning,
            new SettingRow(L("Âncora"), L("Canto do ecrã onde o HUD fica preso"), anchor, false),
            new SettingRow(L("Ecrã"), L("Monitor usado pelas âncoras fixas"), screen, false),
            Slider(L("Margem ao ecrã"), L("Distância às margens nas âncoras fixas"), 0, 200, "px", () => _config.Margin, v => _config.Margin = v),
            note);
    }
}
