using System.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using NAudio.CoreAudioApi;

namespace SplitPlay;

public sealed partial class MainWindow
{
    readonly List<(int Player,Process Host)> audioHosts=[];
    readonly Dictionary<int,string> soundStatus=[];
    List<InputChoice> outputs=[];
    bool loadingAudio;
    int generation;
    int soundTick;
    static readonly InputChoice DefaultAudio=new("","Game default");

    void RefreshOutputs(bool force)
    {
        var next=new List<InputChoice>{DefaultAudio};
        try {
            using var enumerator=new MMDeviceEnumerator();
            foreach(var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active)){
                using(device) next.Add(new(device.ID,device.FriendlyName));
            }
        } catch { AudioStatus.Text="Could not list audio outputs. Check Windows sound settings."; }
        if(!force && outputs.SequenceEqual(next)) return;
        loadingAudio=true;
        try {
            outputs=next;
            AllAudio.ItemsSource=outputs.Select(o=>o.Label).ToArray();
            AllAudio.SelectedIndex=-1;
            foreach(var s in seats) FillAudio(s);
        } finally {loadingAudio=false;}
    }
    void FillAudio(Seat s)
    {
        var choice=s.Saved.Audio??DefaultAudio;
        var labels=outputs.Select(o=>o.Label).ToList();
        int index=outputs.FindIndex(o=>o.Id==choice.Id);
        if(index<0){index=labels.Count;labels.Add("Offline · "+choice.Label);}
        s.Audio.ItemsSource=labels.ToArray();
        s.Audio.SelectedIndex=index;
        ToolTipService.SetToolTip(s.Audio,labels[index]);
    }
    void SelectAllAudio(object sender,SelectionChangedEventArgs e)
    {
        if(loadingAudio || updating || AllAudio.SelectedIndex<0) return;
        var choice=outputs[AllAudio.SelectedIndex];
        loadingAudio=true;
        try {
            foreach(var s in seats){
                s.Saved.Audio=choice;
                FillAudio(s);
            }
            AllAudio.SelectedIndex=-1;
        } finally {loadingAudio=false;}
        AudioChanged();
    }
    void SelectAudio(Seat s)
    {
        int index=s.Audio.SelectedIndex;
        if(loadingAudio || updating || index<0 || index>=outputs.Count) return;
        s.Saved.Audio=outputs[index];
        ToolTipService.SetToolTip(s.Audio,outputs[index].Label);
        AudioChanged();
    }
    void AudioChanged()
    {
        Remember();
        AudioStatus.Text="Select Apply layout to use the new audio outputs.";
    }
    void StopAudio()
    {
        generation++;
        foreach(var (_,host) in audioHosts) try{host.StandardInput.Close();}catch{}
        var deadline=Environment.TickCount64+1800;
        foreach(var (_,host) in audioHosts) {
            try{host.WaitForExit((int)Math.Max(0,deadline-Environment.TickCount64));}catch{}
            host.Dispose();
        }
        audioHosts.Clear();
        soundStatus.Clear();
        AudioStatus.Text="";
    }
    void ShowAudioStatus()
    {
        if(audioHosts.Count==0) return;
        foreach(var (i,p) in audioHosts)
            if(p.HasExited && !soundStatus[i].StartsWith("Audio unavailable"))
                soundStatus[i]="Stopped · check device and reapply";
        AudioStatus.Text=string.Join("     ",soundStatus.OrderBy(x=>x.Key).Select(x=>$"P{x.Key+1}  {x.Value}"));
    }
    void StartAudio(Game[] players)
    {
        int session=generation;
        for(int i=0;i<players.Length;i++){
            var selectedOutput=seats[i].Saved.Audio;
            if(string.IsNullOrEmpty(selectedOutput?.Id)) continue;
            var game=players[i];
            int player=i;
            var info=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"SplitPlay.Taskbar.exe")){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
                ArgumentList={"--audio",game.Pid.ToString(),game.Started.ToString(),selectedOutput.Id}
            };
            var host=Process.Start(info)??throw new Exception("Audio routing could not start.");
            audioHosts.Add((i,host));
            soundStatus[i]="Connecting…";
            var queue=DispatcherQueue;
            host.OutputDataReceived+=(_,e)=>{
                if(e.Data is string message) queue.TryEnqueue(()=>{
                    if(session!=generation) return;
                    soundStatus[player]=message;
                    ShowAudioStatus();
                });
            };
            host.BeginOutputReadLine();
        }
        ShowAudioStatus();
    }
}
