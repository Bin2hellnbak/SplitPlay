using System.Runtime.InteropServices;

namespace SplitPlay;

// XInput slots are also the device identifiers shown by the native mapping UI.
static class Routing
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct State
    {
        public uint Packet;
        public ushort Buttons;
        public byte LT,RT;
        public short LX,LY,RX,RY;
    }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(int slot,out State state);
    [DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool Post(nint h,uint message,nint wparam,nint lparam);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code,uint type);
    internal static bool Read(int slot,out State state)=>XInputGetState(slot,out state)==0;
    internal static IEnumerable<int> Slots()=>Enumerable.Range(0,4).Where(i=>Read(i,out _));
    static readonly Dictionary<int,Channel> channels=[];
    static Game[] group=[];
    public static bool Active=>channels.Count>0;

    public static void Start(Game[] games,IEnumerable<(int Slot,Game Game,Box Area)> assignments)
    {
        Stop();
        group=games;
        foreach(var a in assignments) channels.Add(a.Slot,new Channel(a.Game,a.Area));
    }
    public static void Stop()
    {
        foreach(var c in channels.Values) c.Release();
        channels.Clear();
        group=[];
    }
    public static bool Tick()
    {
        var fg=Desktop.GetForegroundWindow();
        bool playing=group.Any(g=>g.Handle==fg && Desktop.Valid(g));
        bool ok=true;
        foreach(var (slot,c) in channels) {
            if(!playing) {c.Release();continue;}
            if(!Read(slot,out var state)){c.Release();ok=false;continue;}
            ok&=c.Update(state);
        }
        return ok;
    }

    internal sealed class Channel(Game target,Box box)
    {
        readonly HashSet<int> held=[];
        int x=box.Width/2,y=box.Height/2;
        bool left,right;
        bool ok;
        void Send(uint message,int key,int data) => ok &= Post(target.Handle,message,key,data);
        void Key(int vk,bool down)
        {
            if(down?!held.Add(vk):!held.Remove(vk)) return;
            int scan=(int)MapVirtualKey((uint)vk,0);
            Send(down?0x100u:0x101u,vk,1|(scan<<16)|(down?0:unchecked((int)0xC0000000)));
        }
        int Buttons=>(left?1:0)|(right?2:0);
        int Position=>(y<<16)|(x&65535);
        void Mouse(bool l,bool r)
        {
            if(l!=left){left=l;Send(l?0x201u:0x202u,Buttons,Position);}
            if(r!=right){right=r;Send(r?0x204u:0x205u,Buttons,Position);}
        }
        static int Speed(int stick)=>Math.Abs(stick)<8500?0:Math.Sign(stick)*(1+(Math.Abs(stick)-8500)/1300);
        public bool Update(State state)
        {
            if(!Desktop.Valid(target)) return false;
            ok=true;
            bool Press(int mask)=>(state.Buttons&mask)!=0;
            Key('W',state.LY>10500); Key('S',state.LY< -10500);
            Key('A',state.LX< -10500); Key('D',state.LX>10500);
            Key(32,Press(0x1000)); Key(16,Press(0x2000)); Key('Q',Press(0x4000)); Key('E',Press(0x8000));
            Key(17,Press(64)); Key(27,Press(16)); Key(9,Press(32)); Key('F',Press(128));
            Key('1',Press(1)); Key('2',Press(2)); Key('3',Press(4)); Key('4',Press(8));
            Key('5',Press(256)); Key('6',Press(512));
            int dx=Speed(state.RX),dy=Speed(state.RY);
            if(dx!=0 || dy!=0){
                x=Math.Clamp(x+dx,0,box.Width-1);
                y=Math.Clamp(y-dy,0,box.Height-1);
                Send(0x200,Buttons,Position);
            }
            Mouse(state.RT>45,state.LT>45);
            return ok;
        }
        public void Release()
        {
            if(!Desktop.Valid(target)) return;
            foreach(var k in held.ToArray()) Key(k,false);
            Mouse(false,false);
        }
    }
}
