using System.Numerics;
using ImGuiNET;

namespace Chronicles;

public static class PauseMenu
{
    const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789:-";
    static readonly byte[] Font = Convert.FromHexString(
        "7E1111117E7F494949363E414141227F4141221C7F494949417F09090901" +
        "3E4141497A7F0808087F00417F41002040403F017F081422417F40404040" +
        "7F020C027F7F0408107F3E4141413E7F090909063E4151215E7F09192946" +
        "464949493101017F01013F4040403F1F2040201F7F2018207F6314081463" +
        "030478040361514945433E5149453E00427F400042615149462141454B31" +
        "1814127F1027454545393C4A49493001710905033649494936064949291E" +
        "00363600000808080808");

    public static void Draw()
    {
        DesktopMenus.Pointer();
        if (BindingMenu.Draw() || !GameOptions.Paused) return;
        var vp = ImGui.GetMainViewport();
        var list = ImGui.GetForegroundDrawList();
        float s = MathF.Min(vp.Size.X / 320f, vp.Size.Y / 240f);
        var origin = vp.Pos + vp.Size / 2 - new Vector2(160, 108) * s;
        void Box(float x, float y, float w, float h, uint color) =>
            list.AddRectFilled(origin + new Vector2(x,y)*s, origin + new Vector2(x+w,y+h)*s, color);
        list.AddRectFilled(vp.Pos, vp.Pos + vp.Size, 0x99000000);
        Box(20, 29, 280, 164, 0xd810090d);
        Box(32, 143, 256, 40, 0xff64585a);
        Box(34, 145, 252, 36, 0xff211b20);
        GameOptions.Layout((str,x,y,red) =>
        {
            foreach (char ch in str)
            {
                int glyph = Alphabet.IndexOf(ch);
                if (glyph >= 0)
                    for (int col = 0; col < 5; col++)
                    for (int bit = 0; bit < 7; bit++)
                        if ((Font[glyph*5+col] & (1<<bit)) != 0)
                            Box(x + col*1.25f, y + bit, 1.35f, 1.1f, red ? 0xff2525ff : 0xffe5efff);
                x += 8;
            }
        }, true);
    }
}
