using System.Runtime.InteropServices;
using System.Text;

// The parent owns the pipe. End-of-file also restores the shell if SplitPlay crashes.
internal static class Program
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint hwnd,StringBuilder name,int length);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint hwnd,int cmd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint hwnd);
    static bool Taskbar(nint h) {
        var name=new StringBuilder(64);
        GetClassName(h,name,64);
        return name.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    }
    static void Main(string[] args)
    {
        if(args is ["--audio",var process,var start,var output] && int.TryParse(process,out int pid) && long.TryParse(start,out long stamp)) {
            SplitPlay.SoundRelay.Run(pid,stamp,output); return;
        }
        if(args is ["--restore-windows"]) { SplitPlay.RecoveryWindow.Watch(Console.In); return; }
        HashSet<nint> hidden=[];
        void Restore(nint h){
            if(Taskbar(h)) ShowWindowAsync(h,4);
            hidden.Remove(h);
        }
        try {
            while(Console.ReadLine() is string data) {
                var targets=data.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(nint.Parse).ToHashSet();
                foreach(var old in hidden.Except(targets).ToArray()) Restore(old);
                foreach(var h in targets)
                    if(Taskbar(h) && IsWindowVisible(h) && ShowWindowAsync(h,0)) hidden.Add(h);
            }
        } finally {foreach(var old in hidden.ToArray()) Restore(old);}
    }
}


