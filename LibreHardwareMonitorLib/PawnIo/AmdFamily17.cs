namespace LibreHardwareMonitor.PawnIo;

public class AmdFamily17
{
    private readonly PawnIo _pawnIo = PawnIo.LoadModuleFromResource(typeof(AmdFamily0F).Assembly, $"{nameof(LibreHardwareMonitor)}.Resources.PawnIo.AMDFamily17.bin");

    public uint ReadSmn(uint offset)
    {
        return (uint)_pawnIo.ExecuteSingle("ioctl_read_smn", [offset]);
    }

    public bool ReadMsr(uint index, out uint eax, out uint edx)
    {
        long value = _pawnIo.ExecuteSingle("ioctl_read_msr", [index]);
        eax = (uint)value;
        edx = (uint)(value >> 32);
        return true;
    }

    public bool ReadMsr(uint index, out ulong eaxedx)
    {
        eaxedx = (ulong)_pawnIo.ExecuteSingle("ioctl_read_msr", [index]);
        return true;
    }

    public bool WriteMsr(uint index, ulong value)
    {
        _pawnIo.ExecuteVoid("ioctl_write_msr", [index, (long)value]);
        return true;
    }

    public bool WriteMsr(uint index, uint eax, uint edx)
    {
        ulong value = ((ulong)edx << 32) | eax;
        return WriteMsr(index, value);
    }

    public bool IsLoaded => _pawnIo.IsLoaded;

    public void Close() => _pawnIo.Close();
}
