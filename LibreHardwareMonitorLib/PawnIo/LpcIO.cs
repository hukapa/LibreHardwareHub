namespace LibreHardwareMonitor.PawnIo;

internal class LpcIo
{
    private readonly PawnIo _pawnIO = PawnIo.LoadModuleFromResource(typeof(LpcIo).Assembly, $"{nameof(LibreHardwareMonitor)}.Resources.PawnIo.LpcIO.bin");

    public void SelectSlot(int slot)
    {
        _pawnIO.ExecuteVoid("ioctl_select_slot", [slot]);
    }

    public void FindBars()
    {
        _pawnIO.ExecuteVoid("ioctl_find_bars", []);
    }

    public byte ReadPort(ushort port)
    {
        return (byte)_pawnIO.ExecuteSingle("ioctl_pio_inb", [port]);
    }

    public void WritePort(ushort port, byte value)
    {
        _pawnIO.ExecuteVoid("ioctl_pio_outb", [port, value]);
    }

    public byte ReadByte(byte register)
    {
        return (byte)_pawnIO.ExecuteSingle("ioctl_superio_inb", [register]);
    }

    public ushort ReadWord(byte register)
    {
        return (ushort)_pawnIO.ExecuteSingle("ioctl_superio_inw", [register]);
    }

    public void WriteByte(byte register, byte value)
    {
        _pawnIO.ExecuteVoid("ioctl_superio_outb", [register, value]);
    }

    public void Close() => _pawnIO.Close();
}
