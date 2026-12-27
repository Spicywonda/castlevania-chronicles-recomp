using RecompOne.Runtime.Context;
using RecompOne.Runtime.Memory;
using RecompOne.Runtime.Sdk;

namespace Chronicles;

public static class Extras
{
    private static bool _waitForMovieRelease;

    public static void BeginMovie(uint index) => _waitForMovieRelease = index == 2;

    public static uint FilterMovieButtons(uint buttons)
    {
        if (!_waitForMovieRelease) return buttons;
        if ((buttons & 0x60) == 0) _waitForMovieRelease = false;
        return buttons & ~0x60u;
    }

    public static void WaitForMovieFrame()
    {
        Thread.Sleep(1);
    }

    public static void PresentGallery(CpuContext cpu, IMemory memory)
    {
        var saved = cpu.Snapshot();
        try { cpu.A0 = 0; LibEtc.VSync(cpu, memory); }
        finally { cpu.Restore(saved); }
    }
}
