using System.Runtime.InteropServices;
using System.Text.Json;

namespace SplitPlay;

internal sealed record RecoveryWindow(long Handle,int Pid,long Start,int Frame,bool Topmost,int Show,int Flags,
    int MinX,int MinY,int MaxX,int MaxY,int Left,int Top,int Right,int Bottom)
{
    [StructLayout(LayoutKind.Sequential)]
    struct Placement {
        public int Size,Flags,Show,MinX,MinY,MaxX,MaxY,Left,Top,Right,Bottom;
    }
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out int pid);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(nint h,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(nint h,int index,int bits);
    [DllImport("user32.dll")] static extern bool SetWindowPlacement(nint h,ref Placement p);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(nint context);

    void Restore()
    {
        nint h=(nint)Handle;
        if(GetWindowThreadProcessId(h,out int pid)==0 || pid!=Pid) return;
        using var process=System.Diagnostics.Process.GetProcessById(pid);
        if(process.StartTime.Ticks!=Start) return;
        const int frameMask=0x00CF0000;
        SetStyle(h,-16,(GetStyle(h,-16)&~frameMask)|(Frame&frameMask));
        var p=new Placement{Size=Marshal.SizeOf<Placement>(),Flags=Flags,Show=Show,MinX=MinX,MinY=MinY,
            MaxX=MaxX,MaxY=MaxY,Left=Left,Top=Top,Right=Right,Bottom=Bottom};
        SetWindowPlacement(h,ref p);
        SetWindowPos(h,Topmost?-1:-2,0,0,0,0,0x233);
    }

    // Snapshots live only in the child until a clean release or a broken parent pipe.
    public static void Watch(TextReader pipe)
    {
        SetProcessDpiAwarenessContext(-4);
        var originals=new List<RecoveryWindow>();
        try {
            while(pipe.ReadLine() is string line){
                if(line=="released"){ originals.Clear(); return; }
                if(JsonSerializer.Deserialize<RecoveryWindow>(line) is { } window) originals.Add(window);
            }
        } finally {
            foreach(var window in originals) try{window.Restore();}catch{}
        }
    }
}
