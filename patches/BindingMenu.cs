using System.Numerics;
using ImGuiNET;
using RecompOne.Runtime.Config;
using RecompOne.Runtime.Host;
using Silk.NET.Input;

namespace Chronicles;

public static class BindingMenu
{
    static readonly string[] Fields = ["Cross","Circle","Square","Triangle","Up","Down","Left","Right",
        "L1","R1","L2","R2","L3","R3","Start","Select"];
    static readonly string[] Actions = ["Cross","Circle","Square","Triangle","Move up","Move down","Move left","Move right",
        "L1","R1","L2","R2","L3","R3","Start / Pause","Select"];
    static readonly string[] PadNames = ["A","B","X","Y","View","Guide","Menu","LS","RS","LB","RB","D-Up","D-Down","D-Left","D-Right","Share","P1","P2","P3","P4","Touch"];
    static readonly string[] SonyNames = ["Cross","Circle","Square","Triangle","Create","PS","Options","L3","R3","L1","R1"];
    static readonly string[] Axes = ["LT","RT","LS Left","LS Right","LS Up","LS Down","RS Left","RS Right","RS Up","RS Down"];
    static readonly System.Reflection.PropertyInfo[] Keys = Fields.Select(f => typeof(KeyBindings).GetProperty(f)!).ToArray();
    static readonly System.Reflection.PropertyInfo[] Buttons = Fields.Select(f => typeof(GamepadBindings).GetProperty(f)!).ToArray();
    static string KeyAt(int i) => (string)Keys[i].GetValue(ConfigManager.Game.Keys)!;
    static readonly ushort[] KeyBits=Fields.Select(name =>
        (ushort)typeof(RecompOne.Runtime.Hardware.Controller).GetField(name)!.GetRawConstantValue()!).ToArray();
    internal static ushort MouseMask(string binding)
    {
        ushort mask=0;
        for (int i=0;i<Fields.Length;i++)
            if (KeyAt(i)==binding)
                mask|=KeyBits[i];
        return mask;
    }
    static int[] PadAt(int i) => (int[])Buttons[i].GetValue(ConfigManager.Game.PadFor(0))!;
    public static bool Sony(string name) => new[]{"dualsense","dualshock","playstation","ps5","ps4","wireless controller"}
        .Any(s => name.Contains(s, StringComparison.OrdinalIgnoreCase));
    public static string Label(int b, bool sony) => b switch {
        >=0 and <11 when sony => SonyNames[b],
        100 or 101 when sony => b==100 ? "L2" : "R2",
        >=100 and <=109 => Axes[b-100],
        _ => (uint)b < PadNames.Length ? PadNames[b] : $"Btn {b}"
    };
    public static bool Assign(int index, string? key, int? button)
    {
        bool swapped = false;
        if (button is int b)
        {
            var map = ConfigManager.Game.PadFor(0);
            var previous = PadAt(index);
            if (previous.Contains(b)) return false;
            for(int j=0;j<Fields.Length;j++)
            {
                int[] other = PadAt(j);
                if (!other.Contains(b)) continue;
                Buttons[j].SetValue(map,other.Select(x => x==b ? previous.FirstOrDefault(-1) : x).Where(x=>x>=0).Distinct().ToArray());
                swapped = true;
            }
            Buttons[index].SetValue(map,new[]{b}.Concat(previous.Skip(1)).Distinct().ToArray());
        }
        else if (!string.IsNullOrEmpty(key))
        {
            var map = ConfigManager.Game.Keys;
            string old = KeyAt(index);
            if (old == key) return false;
            for(int j=0;j<Fields.Length;j++)
                if (KeyAt(j)==key) { Keys[j].SetValue(map,old); swapped=true; }
            Keys[index].SetValue(map,key);
        }
        ConfigManager.SaveGame();
        return swapped;
    }

    static volatile bool visible;
    static bool capture, release, closing, padMode, sony;
    static int row;
    static long deadline;
    static string notice = "";
    public static bool Visible => visible;
    public static void Open()
    {
        InputManager.EditingBindings=true;
        row=0; capture=closing=false; release=true; notice=""; visible=true;
    }

    public static void Close()
    {
        InputManager.EditingBindings=false;
        visible=false;
    }

    public static bool Draw()
    {
        if (!visible && !GameOptions.Open && !GameOptions.Paused) return false;
        int? pad=InputManager.GetFirstPressedPadButton();
        if (pad!=null) { padMode=true; sony=Sony(InputManager.PlayerOneName); }
        if (!InputManager.IsConnected) padMode=false;
        Key? key=InputManager.PressedKey();
        string? mouse=InputManager.MouseDown(MouseButton.Left) ? "Mouse:Left" :
            InputManager.MouseDown(MouseButton.Right) ? "Mouse:Right" :
            InputManager.MouseDown(MouseButton.Middle) ? "Mouse:Middle" : null;
        if (key!=null || mouse!=null) padMode=false;
        if (!visible) return false;
        bool active=pad!=null || key!=null || mouse!=null;
        if (!active) {
            release=false;
            if (closing) { Close(); return false; }
        }
        var vp=ImGui.GetMainViewport();
        float scale=MathF.Min(vp.Size.X/800, vp.Size.Y/540);
        if (scale<=0) return true;
        var origin=vp.Pos+(vp.Size-new Vector2(760,500)*scale)/2;
        var cursor=(ImGui.GetMousePos()-origin)/scale;
        int hover=-1;
        if (cursor.Y>=102 && cursor.Y<422 && cursor.X>=24 && cursor.X<736)
            hover=(int)((cursor.Y-102)/40)+(cursor.X>=380?8:0);
        if (cursor.Y>=444 && cursor.Y<=482 && cursor.X>=634 && cursor.X<=736) hover=16;
        if (capture && Environment.TickCount64>=deadline) { capture=false; notice="No change"; release=active; }
        if (active && !release)
        {
            release=true; notice="";
            if (capture)
            {
                if (key==Key.Escape) capture=false;
                else if (key is Key.F1 or Key.F8 or Key.F11) notice="Reserved shortcut";
                else {
                    notice=Assign(row,mouse ?? key?.ToString(),pad) ? "Swapped and saved" : "Saved";
                    capture=false;
                }
            }
            else if (key==Key.Escape || (key!=null && key.ToString()==KeyAt(1)) || pad==1 || mouse=="Mouse:Right") closing=true;
            else if (key==Key.Up || pad is 11 or 104) row=(row+16)%17;
            else if (key==Key.Down || pad is 12 or 105) row=(row+1)%17;
            else if (key is Key.Left or Key.Right || pad is 13 or 14 or 102 or 103) row=row==16 ? 0 : row^8;
            else if (key is Key.Enter or Key.Space || key?.ToString()==KeyAt(0) || pad==0 || (mouse=="Mouse:Left" && hover>=0))
            {
                if (mouse!=null) row=hover;
                if (row==16) closing=true;
                else { capture=true; deadline=Environment.TickCount64+10000; }
            }
        }
        Paint(origin,scale,hover);
        return true;
    }

    static void Paint(Vector2 origin, float s, int hover)
    {
        var list=ImGui.GetForegroundDrawList();
        var vp=ImGui.GetMainViewport();
        list.AddRectFilled(vp.Pos,vp.Pos+vp.Size,0xe309060b);
        const uint gold=0xff90c3ed, ivory=0xffe7eff9, muted=0xffb3a4ac;
        Vector2 P(float x,float y)=>origin+new Vector2(x,y)*s;
        void Box(float x,float y,float w,float h,uint color,float radius=0) =>
            list.AddRectFilled(P(x,y),P(x+w,y+h),color,radius*s);
        void Text(string str,float x,float y,float size,uint color,float limit=350,bool center=false)
        {
            var f=ImGui.GetFont();
            float width=ImGui.CalcTextSize(str).X*size/ImGui.GetFontSize();
            if(width>limit) { size*=limit/width; width=limit; }
            list.AddText(f,size*s,P(center?x-width/2:x,y-size/2),color,str);
        }
        void Badge(int b,float x,float y)
        {
            if (b is <0 or >3) {
                Box(x-35,y-12,70,24,0xff44323a,5);
                Text(Label(b,sony),x,y,15,ivory,64,true);
                return;
            }
            var color=sony ? ivory : b switch {0=>0xff77db70u,1=>0xff696bffu,2=>0xffffae65u,_=>0xff54dcffu};
            list.AddCircleFilled(P(x,y),13*s,0xff181219,28);
            list.AddCircle(P(x,y),13*s,sony ? 0xff85747c : color,28,1.4f*s);
            if(!sony) { Text(Label(b,false),x,y,18,color,20,true); return; }
            float t=1.8f*s;
            if (b==0) {
                list.AddLine(P(x-5,y-5),P(x+5,y+5),color,t);
                list.AddLine(P(x+5,y-5),P(x-5,y+5),color,t);
            }
            if (b==1) list.AddCircle(P(x,y),6*s,color,20,t);
            if (b==2) list.AddRect(P(x-5,y-5),P(x+5,y+5),color,0,ImDrawFlags.None,t);
            if (b==3) list.AddTriangle(P(x,y-7),P(x-7,y+5),P(x+7,y+5),color,t);
        }
        Box(0,0,760,500,0xff584450,12);
        Box(1,1,758,498,0xff1c141b,11);
        Box(26,23,4,32,0xff3937d5,2);
        Text("CONTROLS",44,39,28,ivory);
        Text(padMode ? sony ? "PLAYSTATION" : "XBOX" : "KEYBOARD  /  MOUSE",615,39,17,gold,218,true);
        Box(24,70,712,1,0xff503945);
        Text("FACE  /  MOVEMENT",36,86,14,gold);
        Text("SHOULDERS  /  SYSTEM",398,86,14,gold);
        for (int i=0;i<16;i++)
        {
            float x=i<8?24:386,y=102+40*(i%8);
            bool focus=i==row;
            Box(x,y,350,37,focus ? 0xff352271u : i==hover ? 0xff40303bu : 0xff29202au,5);
            if(focus) Box(x,y+4,3,29,gold,1);
            Text(Actions[i],x+14,y+18,17,ivory);
            if(focus && capture) Text("Press a button...",x+178,y+18,16,gold);
            else if(padMode)
            {
                int[] bindings=PadAt(i);
                if (bindings.Length==0) Text("Unbound",x+260,y+18,15,muted);
                for(int j=0;j<Math.Min(2,bindings.Length);j++) Badge(bindings[j],x+298-78*j,y+18);
            }
            else
            {
                string label=KeyAt(i).Replace("Mouse:","Mouse ").Replace("ShiftRight","Right Shift").Replace("ShiftLeft","Left Shift");
                Box(x+207,y+6,129,26,0xff594651,5);
                Box(x+208,y+6,127,23,0xff382c36,4);
                bool mouse=label.StartsWith("Mouse ");
                if (mouse)
                {
                    list.AddRect(P(x+217,y+9),P(x+229,y+27),ivory,5*s,ImDrawFlags.None,1.3f*s);
                    list.AddLine(P(x+223,y+9),P(x+223,y+17),ivory,s);
                    list.AddLine(P(x+217,y+17),P(x+229,y+17),ivory,s);
                    Box(x+(label=="Mouse Left"?218:label=="Mouse Right"?224:221),y+11,4,5,gold,1);
                }
                Text(label.Length==0?"Unbound":label,x+(mouse?281:271),y+17,16,ivory,mouse?98:118,true);
            }
        }
        Box(24,433,712,1,0xff503945);
        if (capture) Text("Press a key, mouse button or gamepad button.  Esc cancels.",27,462,16,gold,465);
        else if (padMode) {
            Badge(0,42,462); Text("Change",64,462,16,ivory);
            Badge(1,159,462); Text("Back",181,462,16,ivory);
        }
        else Text("Enter  /  Click to change      Esc  /  Right-click to go back",27,462,16,muted,416);
        Text(notice,547,462,15,gold,154,true);
        Box(634,444,102,38,row==16 || hover==16 ? 0xff352271u : 0xff382c36u,6);
        Text("Back",685,463,17,ivory,82,true);
    }
}
