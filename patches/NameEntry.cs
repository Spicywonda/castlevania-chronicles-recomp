using System.Collections.Concurrent;
using System.Numerics;
using ImGuiNET;
using RecompOne.Runtime.Host;
using RecompOne.Runtime.Memory;
using Pad = RecompOne.Runtime.Hardware.Controller;
using Page = Chronicles.DesktopMenus.Page;

namespace Chronicles;

public static partial class DesktopMenus
{
    const uint NameIndex=0x8010F9A8, Preview=NameIndex+1;
    const int Space=26, Erase=27, Done=28;
    static readonly ConcurrentQueue<int> typing=new();
    static bool Naming => screen==(int)Page.Letters && Environment.TickCount64-Volatile.Read(ref lastScreen)<100;
    static int keyIndex, held, nameLength;
    static bool showKeys, lastUsedPad;
    static float reveal;
    static long repeatAt;

    static void BeginName(IMemory m,int confirm)
    {
        if (!Naming)
        {
            typing.Clear();
            Interlocked.Exchange(ref activation,-1);
        }
        Focus(Page.Letters);
        confirmAt=0;
        selectedPage=Page.Letters;
        int n=m.ReadU8(NameIndex);
        Volatile.Write(ref nameLength,n);
        int slot=m.ReadU8(Cursor), mode=m.ReadU8(0x80059243);
        if (n>7 || slot>2 || mode>1) return;
        uint start=0x8006E46Au+(uint)(mode*3+slot)*16;
        m.WriteU8(Preview,Space);
        if (!typing.TryDequeue(out int action)) return;
        if (action==Erase)
        {
            if (n>0) m.WriteU8(NameIndex,(byte)(n-1));
            return;
        }
        if (action==Done)
        {
            if (n==0) return;
            for (int i=n;i<8;i++) m.WriteU8(start+(uint)i,0x41+Space);
            m.WriteU8(NameIndex,7);
        }
        else m.WriteU8(start+(uint)n,(byte)(0x41+action));
        confirmAt=confirm;
        if (action==Done || n==7)
        {
            typing.Clear();
            screen=(int)Page.Other;
        }
    }

    static int NameHit(float x,float y)
    {
        if (x<34 || x>=286 || y<139 || y>=211) return -1;
        if (y>=193) return x<160 ? Erase : Done;
        return (int)((y-139)/18)*9+(int)((x-34)/28);
    }

    static void DrawName(Vector2 mouse,bool entering)
    {
        var io=ImGui.GetIO();
        int buttons=~Pad.State & (Pad.Up|Pad.Down|Pad.Left|Pad.Right|Pad.Cross|Pad.Circle|Pad.Start);
        if (entering)
        {
            held=buttons;
            keyIndex=0;
            reveal=0;
            showKeys=(lastUsedPad && InputManager.IsConnected) || buttons!=0;
            repeatAt=Environment.TickCount64+350;
        }
        void Send(int action)
        {
            if (typing.Count<32) typing.Enqueue(action);
        }
        for(int i=0;i<io.InputQueueCharacters.Size;i++)
        {
            char c=char.ToUpperInvariant((char)io.InputQueueCharacters[i]);
            if (entering && c==' ') continue;
            if (c!=' ' && c is not (>= 'A' and <= 'Z')) continue;
            showKeys=false;
            Send(c==' ' ? Space : c-'A');
        }
        if (ImGui.IsKeyPressed(ImGuiKey.Backspace)) { showKeys=false; Send(Erase); }
        if (!entering && (ImGui.IsKeyPressed(ImGuiKey.Enter,false) || ImGui.IsKeyPressed(ImGuiKey.KeypadEnter,false)))
        { showKeys=false; Send(Done); }
        long now=Environment.TickCount64;
        int edge=buttons & ~held;
        if (buttons!=held) repeatAt=now+350;
        else if (now>=repeatAt)
        {
            edge|=buttons & (Pad.Up|Pad.Down|Pad.Left|Pad.Right);
            repeatAt=now+115;
        }
        held=buttons;
        if (lastUsedPad && !InputManager.IsConnected) lastUsedPad=showKeys=false;
        if (edge!=0)
        {
            showKeys=true;
            int dx=(edge&Pad.Left)!=0 ? -1 : (edge&Pad.Right)!=0 ? 1 : 0;
            int dy=(edge&Pad.Up)!=0 ? -1 : (edge&Pad.Down)!=0 ? 1 : 0;
            if (dy!=0)
            {
                int col=keyIndex<27 ? keyIndex%9 : keyIndex==Erase ? 2 : 6;
                int row=(keyIndex/9+dy+4)%4;
                keyIndex=row==3 ? (col<4 ? Erase : Done) : row*9+col;
            }
            else if (dx!=0) keyIndex=keyIndex>=27 ? 55-keyIndex : keyIndex/9*9+(keyIndex%9+dx+9)%9;
            else if ((edge&Pad.Circle)!=0) Send(Erase);
            else if ((edge&Pad.Start)!=0) Send(Done);
            else if ((edge&Pad.Cross)!=0) Send(keyIndex);
        }
        reveal=Math.Clamp(reveal+(showKeys?1:-1)*io.DeltaTime*5.5f,0,1);
        var draw=ImGui.GetForegroundDrawList();
        var scale=InputManager.OutputSize/new Vector2(320,240);
        if (scale.X<=0 || scale.Y<=0) return;
        float offset=showKeys || reveal>0 ? 110*MathF.Pow(1-reveal,3) : 0;
        Vector2 P(float x,float y)=>InputManager.OutputPosition+new Vector2(x,y+offset)*scale;
        const uint gold=0xff95c9ee, white=0xffeeeefa;
        void Label(float x,float y,string text,float h,uint color)
        {
            float font=h*Math.Min(scale.X,scale.Y);
            draw.AddText(ImGui.GetFont(),font,P(x,y)-ImGui.CalcTextSize(text)*(font/ImGui.GetFontSize()/2),color,text);
        }
        draw.PushClipRect(InputManager.OutputPosition,InputManager.OutputPosition+InputManager.OutputSize,true);
        float top=reveal>0 ? 122 : 175;
        draw.AddRectFilled(P(29,top),P(291,216),0xf9181016,4);
        draw.AddRect(P(30,top+1),P(290,215),0xff56799d,4);
        Label(160,top+9,$"P L A Y E R   N A M E     {Volatile.Read(ref nameLength)} / 8",9,gold);
        if (reveal==0)
        {
            Label(160,196,"Type A-Z or Space",10,white);
            Label(160,207,"Backspace   Delete          Enter   Finish",8,gold);
        }
        else
        {
            int hover=NameHit(mouse.X,mouse.Y-offset);
            if (hover>=0 && showKeys)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) Send(keyIndex=hover);
            }
            for(int i=0;i<=Done;i++)
            {
                float w=i<27 ? 28 : 126, x=34+(i<27 ? i%9 : i-27)*w,y=139+i/9*18;
                bool active=i==keyIndex;
                draw.AddRectFilled(P(x+1,y+1),P(x+w-1,y+17),active?0xff321d96:0xff30222b,3);
                if (active || hover==i) draw.AddRect(P(x+1,y+1),P(x+w-1,y+17),gold,3);
                string text=i switch { Space=>"Space",Erase=>"Delete",Done=>"Finish",_=>((char)('A'+i)).ToString() };
                Label(x+w/2,y+9,text,i==Space?8:10,active?gold:white);
            }
        }
        draw.PopClipRect();
    }
}
