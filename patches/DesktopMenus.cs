using System.Numerics;
using ImGuiNET;
using RecompOne.Runtime.Host;
using RecompOne.Runtime.Memory;
using Silk.NET.Input;
using Pad = RecompOne.Runtime.Hardware.Controller;

namespace Chronicles;

public static partial class DesktopMenus
{
    public enum Page { Other, Title, Options, Recomp, Cheats, Special, Arrange,
        SaveList, EmptySlot, DeleteSlot, TimeAttack, LoadDialog, LoadLower,
        SaveDialog, SaveLower, Overwrite, Continue, Mode, TwoChoices, Settings,
        Extras, Artwork, Bonus, Choices, Letters, Records, Position }
    static volatile int state = -1;
    static volatile int screen;
    static long lastScreen;
    static int pending = -1;
    static Vector2 lastMouse;
    static Page previous;
    static int wheel;
    static long wheelEnd, nextWheel;
    static bool inside, clickable;
    static int clickButton;
    static int pauseClick=-1;
    static ushort blockedLeft, blockedRight, blockedMiddle;

    internal static void ResetPausePointer()
    {
        Interlocked.Exchange(ref pauseClick,-1);
        Interlocked.Exchange(ref pending,-1);
        wheelEnd=0;
    }

    internal static (int row, int choice) PauseClick()
    {
        int click=Interlocked.Exchange(ref pauseClick,-1);
        Page page=GameOptions.InCheats ? Page.Cheats : Page.Recomp;
        if (click<0 || click/256!=(int)page) return (-1,-1);
        return (click&15, ((click>>4)&15)-1);
    }
    static int deleteCandidate=-1;
    static bool Active => GameOptions.Paused || state is >=0 and <15 or >=23 and <=31 ||
        (screen>=(int)Page.SaveList && Environment.TickCount64-Volatile.Read(ref lastScreen)<100);
    public static void Frame(IMemory m) => state = m.ReadU8(0x80059286);

    public static int Hit(Page page,float x,float y)
    {
        if (page>=Page.SaveList) return ListHit(page,x,y);
        if (page==Page.Title)
            return x>=82 && x<242 && y>=144 && y<192 ? (int)((y-144)/16) : -1;
        if (x<28 || x>=295) return -1;
        if (page is Page.Arrange or Page.Special)
            return y>=60 && y<108 ? (int)((y-60)/16) : -1;
        if (page==Page.Options)
            return y>=48 && y<112 ? (int)((y-48)/8) : y>=120 && y<128 ? 8 : -1;
        if (page is Page.Cheats or Page.Recomp)
            return y>=54 && y<114 ? (int)((y-54)/12) : y>=118 && y<130 ? 5 : -1;
        return -1;
    }

    static int Focus(Page page)
    {
        screen=(int)page;
        Volatile.Write(ref lastScreen,Environment.TickCount64);
        int request=Interlocked.Exchange(ref pending,-1);
        return request>=0 && request/256==(int)page ? request%256 : -1;
    }

    public static void Title(IMemory m) => Submenu(m,Page.Title);
    public static void Submenu(IMemory m,Page page)
    {
        int row=Focus(page);
        if (row is >=0 and <3) m.WriteU8(0x80059287,(byte)row);
    }

    public static int OptionsFocus(bool open) =>
        Focus(!open ? Page.Options : GameOptions.InCheats ? Page.Cheats : Page.Recomp);

    public static void Pointer()
    {
        if (!Active || BindingMenu.Visible)
        {
            inside=clickable=false;
            Interlocked.Exchange(ref activation,-1);
            Interlocked.Exchange(ref pending,-1);
            previous=Page.Other;
            wheel=0;
            return;
        }
        long now=Environment.TickCount64;
        Page page=GameOptions.Paused ? (GameOptions.InCheats ? Page.Cheats : Page.Recomp) :
            now-Volatile.Read(ref lastScreen)<100 ? (Page)screen : Page.Other;
        Vector2 mouse=ImGui.GetMousePos();
        bool moved=mouse!=lastMouse;
        lastMouse=mouse;
        Vector2 p;
        if (GameOptions.Paused)
        {
            var vp=ImGui.GetMainViewport();
            float scale=MathF.Min(vp.Size.X/320,vp.Size.Y/240);
            if (scale<=0) return;
            p=(mouse-vp.Pos-vp.Size/2)/scale+new Vector2(160,108);
            inside=p.X>=20 && p.X<300 && p.Y>=29 && p.Y<193;
        }
        else
        {
            inside=InputManager.OutputHovered && InputManager.OutputSize.X>0 && InputManager.OutputSize.Y>0;
            p=inside ? (mouse-InputManager.OutputPosition)/InputManager.OutputSize*new Vector2(320,240) : new Vector2(-1);
        }
        bool direct=page>=Page.SaveList;
        if (page==Page.Letters)
        {
            clickable=false;
            DrawName(p,previous!=page);
            previous=page;
            return;
        }
        if (page is Page.Records or Page.Position or Page.DeleteSlot)
            DrawTools(page,p);
        int row=Hit(page,p.X,p.Y);
        if (direct && row>=0 && (Volatile.Read(ref allowed)&(1<<row))==0) row=-1;
        if (previous!=page)
        {
            Interlocked.Exchange(ref activation,-1);
            deleteCandidate=-1;
        }
        clickButton=page==Page.Arrange || (page==Page.Options && row is 0 or 1) ? Pad.Right : Pad.Cross;
        clickable=!GameOptions.Paused && !direct && inside && (page==Page.Other || row>=0);
        if (inside && row>=0)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if ((moved && previous==page) || ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                Interlocked.Exchange(ref pending,Token(page,row));
            if (GameOptions.Paused && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            {
                blockedLeft=BindingMenu.MouseMask("Mouse:Left");
                int choice=row<(page==Page.Cheats ? 4 : 3) && p.X>=180 && p.X<272
                    ? (p.X<228 ? 1 : 2) : 0;
                Interlocked.Exchange(ref pauseClick,Token(page,row|(choice<<4)));
            }
            if (direct && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            {
                if (page!=Page.DeleteSlot || (deleteCandidate==row && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left)))
                    Interlocked.Exchange(ref activation,Token(page,row));
                deleteCandidate=row;
            }
        }
        previous=page;
        var io=ImGui.GetIO();
        if (inside && now>=nextWheel && (io.MouseWheel!=0 || io.MouseWheelH!=0))
        {
            if (GameOptions.Paused && !io.KeyShift && io.MouseWheel==0) return;
            bool horizontal=io.KeyShift || (!GameOptions.Paused && Math.Abs(io.MouseWheelH)>Math.Abs(io.MouseWheel));
            float direction=Math.Abs(io.MouseWheelH)>Math.Abs(io.MouseWheel) ? -io.MouseWheelH : io.MouseWheel;
            wheel=horizontal ? (direction>0 ? Pad.Left : Pad.Right) : (direction>0 ? Pad.Up : Pad.Down);
            wheelEnd=now+42;
            nextWheel=now+105;
        }
    }

    public static ushort Filter(ushort original)
    {
        bool left=InputManager.MouseDown(MouseButton.Left), right=InputManager.MouseDown(MouseButton.Right);
        bool paused=GameOptions.Paused;
        if (!left) blockedLeft=0;
        else if (paused && blockedLeft==0) blockedLeft=BindingMenu.MouseMask("Mouse:Left");
        if (!right) blockedRight=0;
        else if (paused && blockedRight==0) blockedRight=BindingMenu.MouseMask("Mouse:Right");
        bool middle=InputManager.MouseDown(MouseButton.Middle);
        if (!middle) blockedMiddle=0;
        else if (paused && blockedMiddle==0) blockedMiddle=BindingMenu.MouseMask("Mouse:Middle");
        original|=(ushort)(blockedLeft|blockedRight|blockedMiddle);
        if (BindingMenu.Visible) return ushort.MaxValue;
        if (!Active) return original;
        if (Naming) return ushort.MaxValue;
        if (paused && (original & Pad.Start)==0) return unchecked((ushort)~Pad.Start);
        if (screen is (int)Page.SaveList or (int)Page.EmptySlot)
        {
            if (InputManager.GetFirstPressedPadButton()!=null) lastUsedPad=true;
            else if (original!=ushort.MaxValue || InputManager.IsKeyDown(Key.Enter) ||
                InputManager.MouseDown(MouseButton.Left)) lastUsedPad=false;
        }
        int pressed=0;
        bool Down(Key k)=>InputManager.IsKeyDown(k);
        if (Down(Key.Up)) pressed|=Pad.Up;
        if (Down(Key.Down)) pressed|=Pad.Down;
        if (Down(Key.Left)) pressed|=Pad.Left;
        if (Down(Key.Right)) pressed|=Pad.Right;
        if (Down(Key.Enter) || Down(Key.Space)) pressed|=Pad.Cross;
        if (Down(Key.Escape) || Down(Key.Backspace)) pressed|=Pad.Circle;
        if (inside && right) pressed|=Pad.Circle;
        if (!paused && clickable && left) pressed|=clickButton;
        if (inside && middle) pressed|=Pad.Start;
        if (inside && Environment.TickCount64< wheelEnd) pressed|=wheel;
        return pressed!=0 || left || right ? unchecked((ushort)~pressed) : original;
    }
}
