namespace SplitPlay;

public sealed partial class MainWindow
{
    readonly SharedSetup preferences=SharedSetup.Load();
    bool setupReady;

    void Remember()
    {
        if(!setupReady || updating || selected==null) return;
        preferences.Count=Players;
        preferences.Mode=Mode.SelectedIndex;
        preferences.Preset=Preset.SelectedIndex;
        preferences.CoverTaskbar=Full.IsChecked==true;
        foreach(var s in seats) {
            s.Saved.Region=s.Part.SelectedIndex;
            if(s.Input.SelectedIndex>0 && !Missing(s))
                s.Saved.Assign(preferences.Mode,Choice(s.Input.SelectedIndex));
        }
        if(!preferences.Save()) Status.Text="Could not save shared settings. Check write access to LocalAppData.";
    }

    InputChoice Choice(int index)=>index switch {
        0=>new("none","Unassigned"),
        1=>new("keyboard","Keyboard + mouse"),
        _=>new(pads[index-2].Id,pads[index-2].Label)
    };
    bool Missing(Seat s)=>s.Input.SelectedIndex>=pads.Count+2;

    void FillInputs()
    {
        var mode=Mode.SelectedIndex;
        var reserved=seats.Select(s=>s.Saved.Input(mode)?.Id).ToHashSet();
        for(int i=0;i<seats.Count;i++){
            var s=seats[i];
            var choice=s.Saved.Input(mode);
            if(choice==null){
                var other=s.Saved.Input(1-mode);
                if(other?.Id is "none" or "keyboard") choice=other;
                else if(i==0 && other==null && !reserved.Contains("keyboard")) choice=Choice(1);
                else {
                    var available=pads.FindIndex(p=>!reserved.Contains(p.Id));
                    if(available>=0) choice=Choice(available+2);
                }
                if(choice!=null){
                    reserved.Add(choice.Id);
                    s.Saved.Assign(mode,choice);
                }
            }
            var labels=new List<string>{"Unassigned","Keyboard + mouse"};
            labels.AddRange(pads.Select(p=>p.Label));
            int index=0;
            if(choice?.Id=="keyboard") index=1;
            else if(choice!=null && choice.Id!="none"){
                int found=pads.FindIndex(p=>p.Id==choice.Id);
                if(found>=0) index=found+2;
                else {
                    index=labels.Count;
                    labels.Add("Offline · "+choice.Label);
                }
            }
            s.Input.ItemsSource=labels.ToArray();
            s.Input.SelectedIndex=index;
        }
    }

    void RestoreLayout()
    {
        if(displays.Count==0) return;
        if(preferences.Preset==4){
            updating=true;
            foreach(var s in seats) s.Part.SelectedIndex=s.Saved.Region;
            updating=false;
        }
        SetPreset(preferences.Preset);
        setupReady=true;
        if(seats.Any(Missing)) Status.Text="A saved controller is offline. Reconnect it or choose another input.";
        else if(seats.Any(s=>s.Saved.Display!=null && !displays.Any(d=>d.Name==s.Saved.Display)))
            Status.Text="A saved monitor is offline. Reconnect it or choose a new layout.";
    }
}

