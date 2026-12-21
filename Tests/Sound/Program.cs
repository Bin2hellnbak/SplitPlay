using SplitPlay;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using System.Runtime.InteropServices;
using var e=new MMDeviceEnumerator();
using var d=e.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
if(args.Length>0 && args[0]=="source") {
    using var player=new WasapiOut(d,AudioClientShareMode.Shared,true,60);
    player.Init(new SignalGenerator(48000,2){Gain=.00025, Frequency=320}.ToWaveProvider());
    player.Play();Console.ReadLine();return;
}
using var src=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!,"source"){UseShellExecute=false,RedirectStandardInput=true})!;
using var src2=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!,"source"){UseShellExecute=false,RedirectStandardInput=true})!;
Thread.Sleep(1200);
using var tv=e.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active).First(x=>x.ID!=d.ID);
Console.WriteLine($"Checking {d.FriendlyName} to {tv.FriendlyName}");
var sessions=d.AudioSessionManager.Sessions;
using var s=Enumerable.Range(0,sessions.Count).Select(i=>sessions[i]).First(x=>x.GetProcessID==src.Id);
using var s2=Enumerable.Range(0,sessions.Count).Select(i=>sessions[i]).First(x=>x.GetProcessID==src2.Id);
var volume=s.SimpleAudioVolume;
float initial=volume.Volume,other=s2.SimpleAudioVolume.Volume;
var info=new System.Diagnostics.ProcessStartInfo(Path.GetFullPath(args.Length>0?args[0]:@"TaskbarGuard\bin\Release\net10.0-windows\win-x64\SplitPlay.Taskbar.exe")){
    UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,CreateNoWindow=true,
    ArgumentList={"--audio",src.Id.ToString(),src.StartTime.Ticks.ToString(),tv.ID}
};
using var helper=System.Diagnostics.Process.Start(info)!;
try {
    var line=helper.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(9)).GetAwaiter().GetResult();
    Console.WriteLine($"Relay {line} original={volume.Volume} sibling={s2.SimpleAudioVolume.Volume}");
    if(line!="Routed" || volume.Volume>0.000002f || s2.SimpleAudioVolume.Volume!=other) throw new Exception("routing failed");
    using var c=ProcessAudio.Open(helper.Id);
    using var ev=new AutoResetEvent(false);
    c.SetEventHandle(ev.SafeWaitHandle.DangerousGetHandle());
    var cap=c.AudioCaptureClient;
    c.Start();
    float max=0;
    var start=Environment.TickCount64;
    while(Environment.TickCount64-start<850){
        ev.WaitOne(25);
        while(cap.GetNextPacketSize()>0){
            var ptr=cap.GetBuffer(out int frames,out var flags);
            if(!flags.HasFlag(AudioClientBufferFlags.Silent)){
                var buf=new float[frames*2];
                Marshal.Copy(ptr,buf,0,buf.Length);
                max=Math.Max(max,buf.Max(v=>Math.Abs(v)));
            }
            cap.ReleaseBuffer(frames);
        }
    }
    c.Stop();
    var targets=tv.AudioSessionManager.Sessions;
    if(!Enumerable.Range(0,targets.Count).Select(i=>targets[i]).Any(x=>x.GetProcessID==helper.Id)) throw new Exception("missing target session");
    Console.WriteLine($"Destination signal {max}");
    if(max<0.00015 || max>0.0004) throw new Exception("Output signal incorrect");
    info.ArgumentList[1]=src2.Id.ToString();
    info.ArgumentList[2]=src2.StartTime.Ticks.ToString();
    using var second=System.Diagnostics.Process.Start(info)!;
    try {
        var status=second.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(9)).GetAwaiter().GetResult();
        if(status!="Routed" || s2.SimpleAudioVolume.Volume>0.000002f || helper.HasExited || volume.Volume>0.000002f) throw new Exception($"Shared output failed {status}");
        using var enum2=new MMDeviceEnumerator();
        using var endpoint=enum2.GetDevice(tv.ID);
        var sinks=endpoint.AudioSessionManager.Sessions;
        var ids=Enumerable.Range(0,sinks.Count).Select(i=>sinks[i].GetProcessID).ToArray();
        if(!ids.Contains((uint)helper.Id)||!ids.Contains((uint)second.Id)) throw new Exception("Missing one of the two simultaneous routes");
        Console.WriteLine("PASS two copies routed simultaneously to the same device");
    } finally {
        second.StandardInput.Close(); second.WaitForExit(4000);
        if(s2.SimpleAudioVolume.Volume!=other) throw new Exception("Second volume not restored");
    }
} finally {
    helper.StandardInput.Close();
    helper.WaitForExit(4000);
    Console.WriteLine($"Restored session {volume.Volume} expected {initial}");
    src.StandardInput.Close();src2.StandardInput.Close();
    if(volume.Volume!=initial) throw new Exception("Volume not restored");
}

