// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI;

public sealed class TypeNode : Node, IExpandPersistNode
{
    private readonly PersistentSettings _settings;
    private readonly string _expandedIdentifier;
    private bool _expanded;

    public TypeNode(SensorType sensorType, Identifier parentId, PersistentSettings settings)
    {
        SensorType = sensorType;
        _expandedIdentifier = new Identifier(parentId, SensorType.ToString(), ".expanded").ToString();
        _settings = settings;

        Image = Icons.FluentIcons.ForSensorType(sensorType);

        switch (sensorType)
        {
            case SensorType.Voltage:
                Text = L("Tensões");
                break;
            case SensorType.Current:
                Text = L("Correntes");
                break;
            case SensorType.Energy:
                Text = L("Capacidades");
                break;
            case SensorType.Clock:
                Text = L("Frequências");
                break;
            case SensorType.Load:
                Text = L("Cargas");
                break;
            case SensorType.Temperature:
                Text = L("Temperaturas");
                break;
            case SensorType.Fan:
                Text = L("Ventoinhas");
                break;
            case SensorType.Flow:
                Text = L("Caudais");
                break;
            case SensorType.Control:
                Text = L("Controlos");
                break;
            case SensorType.Level:
                Text = L("Níveis");
                break;
            case SensorType.Power:
                Text = L("Potência");
                break;
            case SensorType.Data:
                Text = L("Dados");
                break;
            case SensorType.Factor:
                Text = L("Fatores");
                break;
            case SensorType.Frequency:
                Text = L("Frequências");
                break;
            case SensorType.Throughput:
                Text = L("Débito");
                break;
            case SensorType.TimeSpan:
                Text = L("Tempos");
                break;
            case SensorType.Timing:
                Text = L("Temporizações");
                break;
            case SensorType.Noise:
                Text = L("Níveis de ruído");
                break;
            case SensorType.Conductivity:
                Text = L("Condutividades");
                break;
            case SensorType.Humidity:
                Text = L("Níveis de humidade");
                break;
        }

        NodeAdded += TypeNode_NodeAdded;
        NodeRemoved += TypeNode_NodeRemoved;
        _expanded = settings.GetValue(_expandedIdentifier, true);
    }

    private void TypeNode_NodeRemoved(Node node)
    {
        node.IsVisibleChanged -= Node_IsVisibleChanged;
        Node_IsVisibleChanged(null);
    }

    private void TypeNode_NodeAdded(Node node)
    {
        node.IsVisibleChanged += Node_IsVisibleChanged;
        Node_IsVisibleChanged(null);
    }

    private void Node_IsVisibleChanged(Node node)
    {
        foreach (Node n in Nodes)
        {
            if (n.IsVisible)
            {
                IsVisible = true;
                return;
            }
        }
        IsVisible = false;
    }

    public SensorType SensorType { get; }

    public bool Expanded
    {
        get => _expanded;
        set
        {
            _expanded = value;
            _settings.SetValue(_expandedIdentifier, _expanded);
        }
    }
}
