namespace LibreHardwareMonitor.PawnIo;

public class LpcAcpiEc
{
    private readonly PawnIo _pawnIO = PawnIo. LoadModuleFromResource(typeof(AmdFamily0F).Assembly, $"{nameof(LibreHardwareMonitor)}.Resources.PawnIo.LpcACPIEC.bin");

    public byte ReadPort(byte port)
    {
        return (byte)_pawnIO.ExecuteSingle("ioctl_pio_read", [port]);
    }

    public void WritePort(byte port, byte value)
    {
        _pawnIO.ExecuteVoid("ioctl_pio_write", [port, value]);
    }

    public void Close() => _pawnIO.Close();
}
