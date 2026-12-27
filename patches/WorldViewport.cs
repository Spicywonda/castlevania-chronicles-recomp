using RecompOne.Runtime.Memory;

namespace Chronicles;

public static class WorldViewport
{
    public static int Shift(IMemory memory)
    {
        return Widescreen.CanExtend(memory) ? ShiftAt(memory, (short)memory.ReadU16(0x80059248)) : 0;
    }

    public static int ShiftAt(IMemory memory, int camera)
    {
        int left = (int)memory.ReadU32(0x80059300);
        int right = (int)memory.ReadU32(0x80059308);
        if (left == 0 && right == 0 && memory.ReadU8(0x800592C4) == 0 &&
            memory.ReadU8(0x800592D0) == 0 && memory.ReadU32(0x8010AC44) == 0x8010AC54 &&
            memory.ReadU16(0x8010AC56) == 32)
            right = 1024;
        if (left < 0 || right < 256 || right > 32768 || left > camera || camera > right - 256) return 0;
        if (right - left < 342) return camera - (left + (right - left - 256) / 2);
        return camera - Math.Clamp(camera, left + 43, right - 299);
    }

    [ThreadStatic] private static int depth;
    public static Scope Begin(IMemory memory) => new(memory, depth == 0 ? Shift(memory) : 0);
    public readonly struct Scope : IDisposable
    {
        private readonly IMemory _memory;
        private readonly uint _start;
        private readonly int _shift;
        public Scope(IMemory memory, int shift)
        {
            _memory = memory; _shift = shift;
            if (shift != 0) depth++;
            _start = shift == 0 ? 0 : memory.ReadU32(0x80097CA8);
        }
        public void Dispose()
        {
            if (_shift == 0) return;
            depth--;
            uint end = _memory.ReadU32(0x80097CA8);
            if (end < _start || end - _start > 0x20000) return;
            for (uint p = _start; p < end;)
            {
                uint words = _memory.ReadU32(p) >> 24;
                uint next = p + (words + 1) * 4;
                if (next > end || words == 0) return;
                Translate(_memory, p + 4, next, _shift);
                p = next;
            }
        }
    }

    private static void Translate(IMemory memory, uint command, uint end, int shift)
    {
        Span<uint> coordinates = stackalloc uint[64];
        int count = 0;
        while (command < end)
        {
            uint opcode = memory.ReadU32(command) >> 24;
            if (opcode is >= 0xE1 and <= 0xE6 || opcode == 0)
            {
                command += 4; continue;
            }
            if (opcode is >= 0x20 and <= 0x3F)
            {
                int vertices = (opcode & 8) != 0 ? 4 : 3;
                bool textured = (opcode & 4) != 0, shaded = (opcode & 16) != 0;
                uint cursor = command + 4;
                for (int i = 0; i < vertices; i++)
                {
                    if (count == coordinates.Length || cursor + 4 > end) return;
                    coordinates[count++] = cursor;
                    cursor += 4 + (textured ? 4u : 0u) + (shaded && i + 1 < vertices ? 4u : 0u);
                }
                command = cursor;
            }
            else if (opcode is >= 0x60 and <= 0x7F)
            {
                if (count == coordinates.Length) return;
                coordinates[count++] = command + 4;
                command += 8 + ((opcode & 4) != 0 ? 4u : 0u) + ((opcode & 0x18) == 0 ? 4u : 0u);
            }
            else return;
        }
        if (command != end) return;
        for (int i = 0; i < count; i++)
        {
            uint p = coordinates[i];
            memory.WriteU16(p, unchecked((ushort)((short)memory.ReadU16(p) + shift)));
            RecompOne.Runtime.Pgxp.PgxpCpu.InvalidateMem(p, memory.ReadU32(p));
        }
    }
}
