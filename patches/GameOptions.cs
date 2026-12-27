using Recompiled;
using RecompOne.Runtime.Config;
using RecompOne.Runtime.Context;
using RecompOne.Runtime.Host;
using RecompOne.Runtime.Host.Window;
using RecompOne.Runtime.Memory;

namespace Chronicles;

public static class GameOptions
{
    const uint Cursor = 0x80059287, Pad = 0x80059270, Phase = 0x8010F9EC;
    const uint Up = 0x1000, Down = 0x4000, Left = 0x8000, Right = 0x2000,
        Confirm = 0x840, Back = 0x20;
    public static bool Selected { get; private set; }
    public static bool Open { get; private set; }
    public static int Row { get; private set; }
    public static bool InCheats { get; private set; }
    static uint held;
    static bool waitRelease;

    public static bool Handle(IMemory m)
    {
        uint pad = m.ReadU32(Pad) & (Up | Down | Left | Right | Confirm | Back);
        uint pressed = pad & ~held;
        held = pad;
        byte cursor = m.ReadU8(Cursor);
        if (m.ReadU32(Phase) != 1)
        {
            if (BindingMenu.Visible) BindingMenu.Close();
            InCheats = Open = Selected = waitRelease = false;
            Row = 0;
            return false;
        }
        if (BindingMenu.Visible) return true;
        if (waitRelease)
        {
            waitRelease = pad != 0;
            return waitRelease;
        }
        int focus = DesktopMenus.OptionsFocus(Open);
        if (focus >= 0)
        {
            if (Open) Row = focus;
            else
            {
                Selected = focus == 6;
                cursor = (byte)(focus < 6 ? focus : focus - 1);
                m.WriteU8(Cursor, cursor);
            }
        }
        if (!Selected)
        {
            if ((cursor == 5 && (pressed & Down) != 0) ||
                (cursor == 6 && (pressed & Up) != 0))
            {
                Selected = true;
                m.WriteU8(Cursor, 5);
                return true;
            }
            return false;
        }
        if (!Open)
        {
            if ((pressed & Confirm) != 0) { Open = true; Row = 0; }
            else if ((pressed & (Up | Down | Back)) != 0)
            {
                m.WriteU8(Cursor, (byte)((pressed & Down) != 0 ? 6 : 5));
                Selected = false;
                waitRelease = true;
            }
            return true;
        }
        if (Navigate(pressed)) Open = false;
        return true;
    }

    static int pauseVisible;
    public static bool Paused => Volatile.Read(ref pauseVisible) != 0;
    public static void BeginPause()
    {
        Row = 0;
        InCheats = false;
        held = uint.MaxValue;
        DesktopMenus.ResetPausePointer();
        Volatile.Write(ref pauseVisible, 1);
    }
    public static void EndPause()
    {
        BindingMenu.Close();
        Volatile.Write(ref pauseVisible, 0);
        DesktopMenus.ResetPausePointer();
        InCheats = false;
        Row = 0;
    }
    public static uint PauseInput(uint pad)
    {
        if (BindingMenu.Visible) { held = pad; return 0; }
        int focus = DesktopMenus.OptionsFocus(true);
        if (focus >= 0) Row = focus;
        var pressed = pad & ~held & (Up | Down | Left | Right | 0x40 | Back);
        held = pad;
        var (click,choice)=DesktopMenus.PauseClick();
        if (click>=0)
        {
            Row=click;
            pressed=0x40;
            if (choice>=0 && ChoiceEnabled(click)==(choice==1)) pressed=0;
        }
        if ((pad & 0x800) == 0 && Navigate(pressed)) return 0x800;
        return pad & 0x800;
    }

    static bool ChoiceEnabled(int row) => InCheats
        ? row switch { 0=>Cheats.InfiniteHealth, 1=>Cheats.InfiniteHearts, 2=>Cheats.InfiniteLives, _=>Cheats.Invincibility }
        : row switch { 0=>Widescreen.Enabled, 1=>ConfigManager.View.Fullscreen, _=>ConfigManager.View.VSync };

    private static bool Navigate(uint pressed)
    {
        const int last = 5;
        bool confirm = (pressed & Confirm) != 0;
        if ((pressed & Back) != 0 || (Row == last && confirm))
        {
            if (!InCheats) return true;
            InCheats = false;
            Row = 3;
        }
        else if ((pressed & Up) != 0) Row = Row == 0 ? last : Row - 1;
        else if ((pressed & Down) != 0) Row = Row == last ? 0 : Row + 1;
        else if (confirm || (pressed & (Left | Right)) != 0)
        {
            if (InCheats)
            {
                switch (Row)
                {
                    case 0: Cheats.InfiniteHealth = !Cheats.InfiniteHealth; break;
                    case 1: Cheats.InfiniteHearts = !Cheats.InfiniteHearts; break;
                    case 2: Cheats.InfiniteLives = !Cheats.InfiniteLives; break;
                    case 3: Cheats.Invincibility = !Cheats.Invincibility; break;
                    case 4 when confirm: Cheats.DisableAll(); break;
                }
            }
            else if (Row == 3 && confirm) { InCheats = true; Row = 0; }
            else if (Row == 4 && confirm) BindingMenu.Open();
            else if (Row < 3)
            {
                int setting=Row;
                GpuJobs.Run(()=>Change(setting));
            }
        }
        return false;
    }

    public static void Layout(Action<string,uint,uint,bool> text, bool pause)
    {
        text(InCheats ? "CHEATS" : pause ? "PAUSE" : "RECOMP OPTION", 32, 40, false);
        void Choice(int index, string label, bool enabled, string first = "OFF", string second = "ON")
        {
            uint y = (uint)(56 + 12 * index);
            text(label, 32, y, Row == index);
            text(first, 184, y, !enabled);
            text(second, 232, y, enabled);
        }
        if (InCheats)
        {
            Choice(0, "INFINITE HEALTH", Cheats.InfiniteHealth);
            Choice(1, "INFINITE HEARTS", Cheats.InfiniteHearts);
            Choice(2, "INFINITE LIVES", Cheats.InfiniteLives);
            Choice(3, "INVINCIBILITY", Cheats.Invincibility);
            text("DISABLE ALL", 32, 104, Row == 4);
            text("BACK", 32, 120, Row == 5);
            text(Row == 3 ? "FALLS STILL CAUSE DEATH" : "CHEATS LAST THIS SESSION", 40, 152, false);
            return;
        }
        Choice(0, "ASPECT RATIO", Widescreen.Enabled, "4:3", "16:9");
        Choice(1, "FULL SCREEN", ConfigManager.View.Fullscreen);
        Choice(2, "VSYNC", ConfigManager.View.VSync);
        text("CHEATS", 32, 92, Row == 3);
        text("CONTROLS", 32, 104, Row == 4);
        text(pause ? "RESUME" : "EXIT", 32, 120, Row == 5);
        text(Row switch {
            0 => "16:9  STAGES 1-8",
            1 => "TOGGLE FULL SCREEN",
            2 => "VERTICAL SYNC",
            3 => "CHANGE CHEAT SETTINGS",
            4 => "CONFIGURE BUTTONS",
            _ => pause ? "RESUME GAME" : "RETURN TO OPTIONS"
        }, 40, 152, false);
        if (Row == 0) text("EXPERIMENTAL", 40, 164, false);
    }

    static void Change(int setting)
    {
        var view = ConfigManager.View;
        switch (setting)
        {
            case 0: Widescreen.SetPreference(!Widescreen.Enabled); return;
            case 1: HostWindow.SetFullscreen(view.Fullscreen = !view.Fullscreen); break;
            case 2: HostWindow.SetVSync(view.VSync = !view.VSync); break;
        }
        ConfigManager.SaveView(PanelManager.Panels);
    }

    public static void Draw(CpuContext c, IMemory m)
    {
        uint sp = c.SP, ra = c.RA;
        c.SP -= 64;
        try
        {
            void Text(string text, uint x, uint y, bool red = false)
            {
                uint ptr = c.SP + 24;
                for (int i = 0; i < text.Length; i++) m.WriteU8(ptr + (uint)i, (byte)text[i]);
                m.WriteU8(ptr + (uint)text.Length, 0);
                m.WriteU32(c.SP + 16, c.S4);
                c.A0 = ptr; c.A1 = x; c.A2 = y; c.A3 = red ? 1u : 0u;
                CastlevaniaChronicles_boot.func_8010C4D8(c, m);
            }
            if (!Open)
            {
                Text("RECOMP OPTION", 32, 96, Selected);
                if (Selected) Text("CHANGE RECOMP SETTINGS", 40, 152);
                return;
            }
            Layout(Text, false);
        }
        finally { c.SP = sp; c.RA = ra; }
    }
}
