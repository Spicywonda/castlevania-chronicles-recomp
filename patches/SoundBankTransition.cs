using RecompOne.Runtime.Memory;
namespace Chronicles;

public static class SoundBankTransition
{
    public static uint WaitMode(IMemory memory)
    {
        var state = memory.ReadU8(0x80059286);
        return memory.ReadU8(0x800592C4) < 8 && (state == 15 || state == 20) ? 0u : 3u;
    }
}
