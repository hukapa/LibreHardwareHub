// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Collections.Generic;

namespace LibreHardwareMonitor.Windows.Forms.UI.DiskHealth;

/// <summary>Where a S.M.A.R.T. value is listed: what tells if the drive is well, how much it was used, and the rest.</summary>
public enum SmartGroup
{
    Health,
    Usage,
    Other
}

/// <summary>How the raw number of a value is read.</summary>
public enum SmartUnit
{
    Count,
    Total,
    Hours,
    Celsius,
    Written,
    Read,
    Life
}

/// <summary>A S.M.A.R.T. value in plain words: its name and what it means for whoever owns the drive.</summary>
public sealed record SmartTopic(string Name, SmartGroup Group, string Meaning, SmartUnit Unit = SmartUnit.Count);

/// <summary>
/// What each S.M.A.R.T. value means. The same ATA number means different things from brand to brand, so the values are looked
/// up by the name DiskInfoToolkit gives them for the brand of the drive; the few numbers the verdict uses go first, because
/// those mean the same everywhere.
/// </summary>
internal static class DiskSmartGuide
{
    private static readonly Dictionary<byte, string> SameEverywhere = new()
    {
        [0x05] = "ReallocatedSectorsCount",
        [0x0A] = "SpinRetryCount",
        [0xBB] = "UncorrectableErrors",
        [0xC5] = "PendingSectorCount",
        [0xC6] = "UncorrectableSectorCount",
        [0xC7] = "CRCErrorCount"
    };

    // Names of the library for what is, for the user, the same thing.
    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["GrownBadBlocks"] = "ReallocatedSectorsCount",
        ["RuntimeBadBlock"] = "ReallocatedSectorsCount",
        ["OfflineUncorrectableErrors"] = "UncorrectableSectorCount",
        ["SATAPhysicalErrorCount"] = "CRCErrorCount",
        ["ErrorDetection"] = "EndToEndError",
        ["ProgramFailureBlockCount"] = "ProgramFailCount",
        ["EraseFailureBlockCount"] = "EraseFailCount",
        ["LifetimeUsed"] = "RemainingLife",
        ["MediaWearoutIndicator"] = "RemainingLife",
        ["AvailableReservedSpace"] = "SpareBlocks",
        ["SpareBlocksAvailable"] = "SpareBlocks",
        ["RemainingSpareBlocks"] = "SpareBlocks",
        ["UnusedReservedBlockCount"] = "SpareBlocks",
        ["UnusedSpareNANDBlocks"] = "SpareBlocks",
        ["ReserveBlockCount"] = "SpareBlocks",
        ["UsedReservedBlockCountWorstCase"] = "UsedReservedBlockCount",
        ["AirflowTemperature"] = "Temperature",
        ["AveragePECycles"] = "AverageEraseCount",
        ["PECycles"] = "AverageEraseCount",
        ["WearLevelingCount"] = "AverageEraseCount",
        ["UnsafeShutdownCount"] = "UnexpectedPowerLoss",
        ["PowerOffRetractCount"] = "UnexpectedPowerLoss",
        ["NandDataWritten"] = "InternalWrites",
        ["CumulativeProgramNANDPages"] = "InternalWrites",
        ["HostProgramPageCount"] = "InternalWrites",
        ["BackgroundProgramPageCount"] = "InternalWrites",
        ["TotalNANDEraseCount"] = "TotalEraseCount",
        ["TotalBlocksErased"] = "TotalEraseCount",
        ["RawDataErrorRate"] = "ReadErrorRate",
        ["SoftReadErrorRate"] = "ReadErrorRate",
        ["ReadErrorRetryRate"] = "ReadRetries",
        ["NandReadRetryCount"] = "ReadRetries",
        ["HardwareECCRecovered"] = "ErrorCorrectionCount",
        ["ECCErrorRate"] = "ErrorCorrectionCount",
        ["ECCBitCorrectionCount"] = "ErrorCorrectionCount",
        ["EndToEndErrorsCorrected"] = "ErrorCorrectionCount",
        ["GSenseErrorRate"] = "ShockEventCount",
        ["ShockDuringWrite"] = "ShockEventCount",
        ["VibrationDuringWrite"] = "ShockEventCount",
        ["Non4KAlignedAccess"] = "UnalignedAccessCount"
    };

    private static readonly Dictionary<string, SmartTopic> Topics = CreateTopics();

    /// <summary>The topic of an ATA attribute; <paramref name="key" /> is the one of the library, for example "Smart.Attribute.PowerOnHours".</summary>
    public static SmartTopic Of(byte id, string key, string originalName)
    {
        key = key?.Substring(key.LastIndexOf('.') + 1) ?? string.Empty;
        if (SameEverywhere.TryGetValue(id, out string same))
            return Topics[same];

        if (Topics.TryGetValue(Aliases.GetValueOrDefault(key, key), out SmartTopic topic))
            return topic;

        // Without a name in the library the number is private to the manufacturer.
        return key.Length == 0 || key.StartsWith("Vendor") || key.StartsWith("Reserved") || originalName.StartsWith("Unknown")
            ? new SmartTopic(L($"Contador interno {id:X2}"), SmartGroup.Other, L("O fabricante não publica o que este número mede. Não entra na avaliação do disco."), SmartUnit.Total)
            : new SmartTopic(originalName, SmartGroup.Other, L("Contador técnico do fabricante, com o nome original. Não entra na avaliação do disco."), SmartUnit.Total);
    }

    /// <summary>The topic with a known key.</summary>
    public static SmartTopic Get(string key) => Topics[key];

    private static Dictionary<string, SmartTopic> CreateTopics()
    {
        const SmartGroup Health = SmartGroup.Health, Usage = SmartGroup.Usage, Other = SmartGroup.Other;
        return new Dictionary<string, SmartTopic>
        {
            // ---- Health ----
            ["RemainingLife"] = new(L("Vida restante"), Health, L("Quanto falta para o disco chegar às escritas previstas pelo fabricante. Não é uma data de avaria: muitos discos passam desse ponto e continuam a funcionar. Abaixo de 10 %, planeie a substituição."), SmartUnit.Life),
            ["ReallocatedSectorsCount"] = new(L("Zonas estragadas já substituídas"), Health, L("O disco encontrou zonas que já não guardam bem os dados e passou a usar outras de reserva. O ideal é 0. Um número pequeno e parado não é grave; se continuar a subir, o disco está a degradar-se.")),
            ["ReallocationEventCount"] = new(L("Vezes que substituiu zonas"), Health, L("Quantas vezes o disco teve de passar dados de uma zona estragada para a reserva. O ideal é 0.")),
            ["PendingSectorCount"] = new(L("Zonas em dúvida"), Health, L("Zonas que falharam a leitura e que o disco ainda não decidiu se substitui. O ideal é 0; acima disso, pode haver ficheiros que não abrem.")),
            ["UncorrectableSectorCount"] = new(L("Zonas que não se conseguem ler"), Health, L("Zonas que continuaram ilegíveis quando o disco se verificou a si próprio. O ideal é 0; acima disso, há dados que se podem ter perdido.")),
            ["UncorrectableErrors"] = new(L("Erros que o disco não corrigiu"), Health, L("Vezes em que a correção automática não chegou e a leitura falhou. O ideal é 0.")),
            ["CRCErrorCount"] = new(L("Erros no cabo ou na ligação"), Health, L("Dados que chegaram trocados entre o disco e o PC e foram enviados outra vez. Quase sempre é o cabo SATA ou a ficha, não o disco. O número nunca volta a zero: só preocupa se continuar a subir, e nesse caso troque o cabo.")),
            ["SpinRetryCount"] = new(L("Arranques do motor repetidos"), Health, L("Vezes em que o motor do disco não arrancou à primeira. O ideal é 0; pode ser falta de energia ou desgaste do motor.")),
            ["EndToEndError"] = new(L("Dados trocados dentro do disco"), Health, L("Dados que mudaram no caminho entre a memória interna do disco e o PC. O ideal é 0.")),
            ["ProgramFailCount"] = new(L("Falhas a gravar"), Health, L("Vezes em que uma zona da memória não aceitou a gravação. O disco grava noutra zona e nada se perde, mas o número deve ficar parado.")),
            ["EraseFailCount"] = new(L("Falhas a apagar"), Health, L("Vezes em que uma zona da memória não se deixou apagar para ser usada de novo. O disco usa outra zona, mas o número deve ficar parado.")),
            ["SpareBlocks"] = new(L("Zonas de reserva livres"), Health, L("Espaço extra que o disco guarda para substituir zonas que se estraguem. Só preocupa quando desce muito; cada marca conta à sua maneira, por isso compare com os valores anteriores do mesmo disco.")),
            ["UsedReservedBlockCount"] = new(L("Zonas de reserva já usadas"), Health, L("Quantas zonas de reserva já foram precisas para substituir outras. O ideal é 0 ou um número parado.")),
            ["CriticalWarning"] = new(L("Avisos críticos"), Health, L("Alarmes que o próprio disco levanta: reserva a acabar, temperatura, erros de memória ou modo só de leitura. Deve dizer sempre \"Nenhum\".")),
            ["AvailableSpare"] = new(L("Reserva disponível"), Health, L("Percentagem do espaço extra que ainda está livre para substituir zonas estragadas. Começa em 100 %.")),
            ["MediaErrors"] = new(L("Erros de integridade de dados"), Health, L("Vezes em que o disco leu dados e percebeu que não estavam certos, sem os conseguir corrigir. O ideal é 0.")),
            ["CurrentHeliumLevel"] = new(L("Nível de hélio"), Health, L("Alguns discos grandes são selados com hélio. O valor começa em 100 e deve ficar aí; se descer, há uma fuga.")),

            // ---- Use and wear ----
            ["PowerOnHours"] = new(L("Tempo ligado"), Usage, L("Total de horas em que o disco esteve ligado desde novo. Serve para saber a idade real do disco; por si só não indica avaria."), SmartUnit.Hours),
            ["PowerCycleCount"] = new(L("Vezes que foi ligado"), Usage, L("Quantas vezes o disco recebeu energia desde novo, normalmente uma por cada arranque do PC.")),
            ["HostDataWritten"] = new(L("Dados escritos"), Usage, L("Tudo o que o PC gravou no disco desde novo. É o que mais gasta um SSD; compare com o valor TBW que o fabricante anuncia para o modelo."), SmartUnit.Written),
            ["HostDataRead"] = new(L("Dados lidos"), Usage, L("Tudo o que o PC leu do disco desde novo. Ler praticamente não gasta o disco."), SmartUnit.Read),
            ["PercentageUsed"] = new(L("Percentagem usada"), Usage, L("Parte das escritas previstas pelo fabricante que já foi gasta. Pode passar dos 100 % e o disco continuar a funcionar, mas a partir de 90 % planeie a substituição.")),
            ["AverageEraseCount"] = new(L("Vezes que cada zona foi reescrita"), Usage, L("Em média, quantas vezes cada zona da memória já foi apagada e escrita de novo. É o que gasta um SSD: a maioria aguenta várias centenas ou milhares.")),
            ["TotalEraseCount"] = new(L("Total de zonas apagadas"), Usage, L("Soma de todas as vezes que o disco apagou zonas da memória para as voltar a usar. Sobe sempre com o uso."), SmartUnit.Total),
            ["InternalWrites"] = new(L("Escritas internas"), Usage, L("O que o SSD escreveu na memória por dentro, incluindo a arrumação que faz sozinho. É normal ser maior do que o que o PC gravou."), SmartUnit.Total),
            ["UnexpectedPowerLoss"] = new(L("Vezes que perdeu a energia de repente"), Usage, L("O disco ficou sem energia antes de se poder preparar: falhas de luz, PC desligado à força ou bloqueado. Não estraga o disco por si só, mas pode danificar ficheiros abertos.")),
            ["Temperature"] = new(L("Temperatura"), Usage, L("Temperatura do disco agora. Até cerca de 50 °C num disco rígido e 70 °C num SSD é normal."), SmartUnit.Celsius),
            ["StartStopCount"] = new(L("Vezes que o motor arrancou"), Usage, L("Quantas vezes o motor do disco começou a rodar. Os discos rígidos aguentam dezenas de milhares.")),
            ["LoadUnloadCycleCount"] = new(L("Vezes que recolheu as cabeças"), Usage, L("Quantas vezes as cabeças de leitura foram estacionadas para poupar energia. Os discos rígidos costumam aguentar 300 000 ou mais.")),
            ["HeadFlyingHours"] = new(L("Horas a trabalhar"), Usage, L("Tempo em que as cabeças de leitura estiveram em uso, sem contar o repouso."), SmartUnit.Hours),

            // ---- Everything else ----
            ["ReadErrorRate"] = new(L("Taxa de erros de leitura"), Other, L("Cada marca mede isto à sua maneira. Nos discos Seagate o número é enorme e é normal. Só conta se o valor atual descer até ao limite do fabricante."), SmartUnit.Total),
            ["SeekErrorRate"] = new(L("Taxa de erros de posicionamento"), Other, L("Falhas a colocar as cabeças no sítio certo, medidas à maneira de cada marca. Nos discos Seagate o número é enorme e é normal. Só conta se o valor atual descer até ao limite do fabricante."), SmartUnit.Total),
            ["WriteErrorRate"] = new(L("Taxa de erros de escrita"), Other, L("Erros ao gravar, medidos à maneira de cada marca. Só conta se o valor atual descer até ao limite do fabricante."), SmartUnit.Total),
            ["ReadRetries"] = new(L("Leituras repetidas"), Other, L("Vezes em que o disco teve de ler outra vez para ter a certeza. Acontece com o uso normal e não se perde nada."), SmartUnit.Total),
            ["ErrorCorrectionCount"] = new(L("Erros corrigidos"), Other, L("Pequenos erros que o disco apanhou e corrigiu sozinho. É o funcionamento normal; não se perde nada."), SmartUnit.Total),
            ["SuccessfulRAINRecoveryCount"] = new(L("Dados recuperados pela proteção interna"), Other, L("Vezes em que o SSD reconstruiu dados a partir da cópia de segurança que guarda por dentro. O ideal é 0, mas quando conta é porque a proteção funcionou.")),
            ["SATADownshiftCount"] = new(L("Vezes que a ligação ficou mais lenta"), Other, L("O disco e o PC baixaram a velocidade da ligação por causa de erros. Se subir, verifique o cabo SATA.")),
            ["CommandTimeout"] = new(L("Pedidos sem resposta a tempo"), Other, L("Pedidos que o disco não conseguiu terminar a tempo. Costuma ser falta de energia ou um cabo mal ligado."), SmartUnit.Total),
            ["BadBlockCount"] = new(L("Zonas estragadas de origem"), Other, L("Zonas da memória que já vinham marcadas de fábrica. Todos os SSD têm algumas e não são usadas.")),
            ["SpinUpTime"] = new(L("Tempo de arranque do motor"), Other, L("Quanto o motor demora a chegar à velocidade certa. Cada marca usa uma unidade diferente; só conta se o valor atual descer até ao limite do fabricante."), SmartUnit.Total),
            ["ShockEventCount"] = new(L("Pancadas ou vibrações"), Other, L("Vezes em que o disco sentiu um abanão enquanto trabalhava. Se subir, veja se está bem preso na caixa.")),
            ["UnalignedAccessCount"] = new(L("Escritas desalinhadas"), Other, L("Gravações que não encaixam nas divisões internas do disco e dão mais trabalho. Afeta um pouco a velocidade, não a saúde."), SmartUnit.Total),
            ["ThermalThrottleStatus"] = new(L("Travagens por calor"), Other, L("Indica se o disco teve de abrandar para arrefecer. Se subir, melhore a ventilação."), SmartUnit.Total),
            ["SpareThreshold"] = new(L("Limite da reserva"), Other, L("Quando a reserva disponível descer até este valor, o fabricante considera que o disco está a chegar ao fim.")),
            ["ReadCommands"] = new(L("Comandos de leitura"), Other, L("Quantos pedidos de leitura o PC já fez ao disco.")),
            ["WriteCommands"] = new(L("Comandos de escrita"), Other, L("Quantos pedidos de gravação o PC já fez ao disco.")),
            ["ControllerBusyTime"] = new(L("Tempo ocupado do controlador"), Other, L("Minutos em que o disco esteve a tratar pedidos, desde novo.")),
            ["ErrorLogEntries"] = new(L("Entradas no registo de erros"), Other, L("Pedidos que o disco recusou ou não entendeu. Muitos programas fazem subir este número sem haver avaria.")),
            ["WarningTemperatureTime"] = new(L("Tempo acima da temperatura de aviso"), Other, L("Minutos em que o disco esteve mais quente do que o fabricante recomenda. Se subir, melhore a ventilação.")),
            ["CriticalTemperatureTime"] = new(L("Tempo acima da temperatura crítica"), Other, L("Minutos em que o disco esteve quente demais. Deve ser 0; se subir, o disco precisa de um dissipador ou de mais ar."))
        };
    }
}
