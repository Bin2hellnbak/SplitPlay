using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wasapi.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace SplitPlay;
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public sealed class ProcessAudio : IActivateAudioInterfaceCompletionHandler
{
    [StructLayout(LayoutKind.Explicit,Size=24)]
    struct Variant {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public int Size;
        [FieldOffset(16)] public nint Data;
    }
    [DllImport("mmdevapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int ActivateAudioInterfaceAsync(string path,ref Guid iid,ref Variant parameters,
        IActivateAudioInterfaceCompletionHandler completion,out IActivateAudioInterfaceAsyncOperation op);
    readonly TaskCompletionSource<AudioClient> result=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public void ActivateCompleted(IActivateAudioInterfaceAsyncOperation operation)
    {
        try {
            operation.GetActivateResult(out int hr,out object instance);
            Marshal.ThrowExceptionForHR(hr);
            result.TrySetResult(new AudioClient((IAudioClient)instance));
        } catch(Exception e) {result.TrySetException(e);}
    }
    public static AudioClient Open(int pid)
    {
        var guid=typeof(IAudioClient).GUID;
        var completion=new ProcessAudio();
        var v=new Variant{Type=65,Size=12,Data=Marshal.AllocHGlobal(12)};
        try {
            Marshal.Copy(new int[]{1,pid,0},0,v.Data,3);
            Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync(@"VAD\Process_Loopback",ref guid,ref v,completion,out var op));
            var client=completion.result.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            GC.KeepAlive(op);
            try {
                client.Initialize(AudioClientShareMode.Shared,AudioClientStreamFlags.Loopback|AudioClientStreamFlags.EventCallback,0,0,WaveFormat.CreateIeeeFloatWaveFormat(48000,2),Guid.Empty);
                return client;
            } catch {client.Dispose();throw;}
        } finally { Marshal.FreeHGlobal(v.Data); }
    }
}


internal static class SoundRelay
{
    // On Windows the process tap is post-session-volume. Keep the source at
    // -120 dB and restore its original level in a guarded floating-point path.
    const float Floor=0.000001f;
    static readonly WaveFormat Format=WaveFormat.CreateIeeeFloatWaveFormat(48000,2);

    static void Send(string message) {
        try {Console.WriteLine(message);Console.Out.Flush();} catch(IOException){}
    }

    internal static void Run(int pid,long started,string endpoint)
    {
        using var stop=new ManualResetEvent(false);
        var pipe=new Thread(()=>{try{Console.ReadLine();}catch{}finally{try{stop.Set();}catch{}}}){IsBackground=true};
        pipe.Start();
        try {
            using var process=System.Diagnostics.Process.GetProcessById(pid);
            if(process.StartTime.Ticks!=started) return;
            string status="";
            void Report(string value){if(value!=status){Send(value);status=value;}}
            while(!stop.WaitOne(0) && !process.HasExited) {
                using var devices=new MMDeviceEnumerator();
                using var target=devices.GetDevice(endpoint);
                if(target.State!=DeviceState.Active) {Report("Output offline");break;}
                using var session=FindSession(devices,pid,out var original);
                if(session==null) Report("Waiting for game audio");
                else if(original==endpoint) Report("Direct");
                else if(session.SimpleAudioVolume.Mute || session.SimpleAudioVolume.Volume<=Floor) Report("Game muted");
                else {
                    Relay(process,session,target,stop,Report);
                    if(stop.WaitOne(0) || process.HasExited) break;
                }
                stop.WaitOne(700);
            }
        } catch(Exception ex) {Send($"Audio unavailable (0x{ex.HResult:X8})");}
    }

    static AudioSessionControl? FindSession(MMDeviceEnumerator devices,int pid,out string original)
    {
        original="";
        AudioSessionControl? found=null;
        foreach(var device in devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active)) {
            using(device) {
                var sessions=device.AudioSessionManager.Sessions;
                for(int i=0;i<sessions.Count;i++) {
                    var s=sessions[i];
                    if(s.GetProcessID!=pid || s.State!=AudioSessionState.AudioSessionStateActive){s.Dispose();continue;}
                    if(found!=null) {
                        found.Dispose();s.Dispose();
                        throw new InvalidOperationException("Multiple source sessions");
                    }
                    original=device.ID;
                    found=s;
                }
            }
        }
        return found;
    }

    static void Relay(System.Diagnostics.Process process,AudioSessionControl session,MMDevice target,
                      WaitHandle stop,Action<string> report)
    {
        using var signal=new AutoResetEvent(false);
        using var input=ProcessAudio.Open(process.Id);
        input.SetEventHandle(signal.SafeWaitHandle.DangerousGetHandle());
        var capture=input.AudioCaptureClient;
        var buffer=new BufferedWaveProvider(Format){BufferDuration=TimeSpan.FromMilliseconds(125),DiscardOnBufferOverflow=true};
        using var output=new WasapiOut(target,AudioClientShareMode.Shared,true,35);
        output.Init(buffer);
        var samples=new float[16384];
        var data=new byte[samples.Length*4];
        var volume=session.SimpleAudioVolume;
        float initial=volume.Volume;
        if(initial<=Floor || volume.Mute || stop.WaitOne(0)) return;
        input.Start();
        output.Play();
        try {
            volume.Volume=Floor;
            long start=Environment.TickCount64;
            var handles=new WaitHandle[]{stop,signal};
            bool ready=false;
            while(WaitHandle.WaitAny(handles,100)!=0 && !process.HasExited) {
                if(session.State!=AudioSessionState.AudioSessionStateActive) break;
                if(target.State!=DeviceState.Active || output.PlaybackState!=PlaybackState.Playing)
                    throw new IOException("Output disconnected");
                if(volume.Volume!=Floor) throw new InvalidOperationException("Session changed");
                while(capture.GetNextPacketSize()>0) {
                    var ptr=capture.GetBuffer(out var frames,out var flags);
                    try {
                        int count=frames*2;
                        if(frames==0 || count>samples.Length || (flags&AudioClientBufferFlags.Silent)!=0 ||
                           Environment.TickCount64-start<220) continue;
                        Marshal.Copy(ptr,samples,0,count);
                        // Drop whole packets during a mixer change. Never amplify full-level data.
                        bool safe=true;
                        for(int i=0;i<count;i++){
                            float value=samples[i];
                            if(!float.IsFinite(value) || Math.Abs(value)>Floor*1.01f){safe=false;break;}
                            samples[i]=Math.Clamp(value*(initial/Floor),-initial,initial);
                        }
                        if(!safe || volume.Volume!=Floor || volume.Mute) continue;
                        Buffer.BlockCopy(samples,0,data,0,count*4);
                        buffer.AddSamples(data,0,count*4);
                        if(!ready){report("Routed");ready=true;}
                    } finally {capture.ReleaseBuffer(frames);}
                }
            }
        } finally {
            try {if(volume.Volume==Floor) volume.Volume=initial;}
            finally {input.Stop();output.Stop();}
        }
    }
}
