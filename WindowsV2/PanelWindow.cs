using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Media;
using System.Reflection;
using System.Windows.Forms;

internal sealed class PanelWindow : Form
{
    readonly Circuit model=new Circuit();
    readonly PanelView face;
    readonly Panel right=new Panel();
    readonly FlowLayoutPanel rail=new FlowLayoutPanel(), bar=new FlowLayoutPanel();
    readonly TextBox name=new TextBox {Text="PLC_1",Width=180,MaxLength=80};
    readonly CheckBox analog=new CheckBox {Text="Poveži i analogne ulaze",AutoSize=true};
    readonly CheckBox sound=new CheckBox {Text="Zvuk zujalice BZ",AutoSize=true};
    readonly NumericUpDown gap=new NumericUpDown {Minimum=0,Maximum=12,Value=12,Width=48};
    readonly ComboBox material=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=165};
    readonly Stream tone=Assembly.GetExecutingAssembly().GetManifestResourceStream("Buzzer");
    readonly SoundPlayer buzzer;
    bool sounding;
    readonly Label state=Style.Label("Odspojeno",true), note=new Label(), powerInfo=Style.Label("");
    readonly Label cpuI=Style.Label(""),cpuQ=Style.Label(""),field=Style.Label(""),ai=Style.Label("");
    readonly Button power,connect,wireToggle,full,fuse;
    readonly CheckBox manualRun=new CheckBox {Text="CPU u RUN-u (ručna potvrda)",AutoSize=true};
    readonly CheckBox[] manualQ=new CheckBox[4];
    readonly TextBox snapshot=new TextBox {Multiline=true,ReadOnly=true,Width=190,Height=88,ScrollBars=ScrollBars.Vertical};
    bool adjustingManual;
    PanelSession session;
    bool running,ready,stopping,closing,fullMode;
    string readI,readQ,detail;
    FormWindowState previousState; Rectangle previousBounds;
    readonly Func<string,Plc> attach;

    internal PanelWindow() : this(null) {}
    internal PanelWindow(Func<string,Plc> attach)
    {
        this.attach=attach;
        buzzer=new SoundPlayer(tone);
        Text="PLC-700 R5 · CPU 1214C · TIA V14 | Windows v2.2"; StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",9); AutoScaleMode=AutoScaleMode.Dpi;
        var available=Screen.FromPoint(Cursor.Position).WorkingArea;
        Size=new Size(Math.Min(1300,available.Width),Math.Min(830,available.Height));
        MinimumSize=new Size(780,480); KeyPreview=true;BackColor=Style.Paper;
        face=new PanelView(model){Dock=DockStyle.Fill};
        face.Changed+=RefreshModel;face.Notice+=Message;
        bar.Dock=DockStyle.Top;bar.AutoSize=true;bar.WrapContents=true;
        bar.Padding=new Padding(8,6,8,5);bar.BackColor=Color.White;
        var brand=Style.Label("PLC-700 R5",true);brand.Margin=new Padding(6,9,16,4);
        bar.Controls.Add(brand);
        power=Style.Button("Uključi panel",delegate{TogglePower();});bar.Controls.Add(power);
        wireToggle=Style.Button("Prikaži vodiče",delegate{face.ShowWires=!face.ShowWires;RefreshModel();});bar.Controls.Add(wireToggle);
        bar.Controls.Add(Style.Button("Ožičenje…",delegate{OpenWiring();}));
        bar.Controls.Add(Style.Button("Sve stezaljke CPU-a",delegate{OpenTerminals();}));
        full=Style.Button("Cijeli zaslon",delegate{Fullscreen(!fullMode);});bar.Controls.Add(full);
        bar.Controls.Add(Style.Button("Upute za TIA",delegate{OpenGuide();}));
        right.Dock=DockStyle.Right;right.Width=219;right.BackColor=Style.Paper;
        rail.Dock=DockStyle.Fill;rail.FlowDirection=FlowDirection.TopDown;rail.WrapContents=false;rail.AutoScroll=true;
        rail.Padding=new Padding(9,8,4,8);right.Controls.Add(rail);
        Group(attach==null?"PLCSIM V14 · ručna SIM tablica":"API testni adapter");rail.Controls.Add(state);
        var label=Style.Label("Naziv lokalne instance");if(attach!=null)rail.Controls.Add(label);
        name.AccessibleName=label.Text;if(attach!=null)rail.Controls.Add(name);
        analog.Margin=new Padding(3,6,0,4);if(attach!=null)rail.Controls.Add(analog);
        connect=Style.Button("Poveži",delegate{if(session==null)Connect();else Disconnect();});
        Style.Primary(connect);if(attach!=null)rail.Controls.Add(connect);
        if(attach==null){
            rail.Controls.Add(manualRun);
            manualRun.CheckedChanged+=delegate{if(adjustingManual)return;if(!manualRun.Checked)model.S0=false;RefreshModel();};
            rail.Controls.Add(Style.Label("Očitani izlazi (ručni unos)",true));
            for(int i=0;i<4;i++){var q=new CheckBox{Text="%Q0."+i,AutoSize=true};manualQ[i]=q;rail.Controls.Add(q);q.CheckedChanged+=delegate{if(!adjustingManual)RefreshModel();};}
            rail.Controls.Add(Style.Button("Snimi ulaze za SIM tablicu",delegate{snapshot.Text=ManualInputText();}));
            rail.Controls.Add(snapshot);
        }
        Group("Napajanje");rail.Controls.Add(powerInfo);
        fuse=Style.Button("Vrati F3",delegate{
            if(!model.S0){model.Tripped=false;RefreshModel();Message("F3 je vraćen. Sada možeš uključiti S0.");}
        });rail.Controls.Add(fuse);
        Group(attach==null?"Vrijednosti za SIM tablicu":"Procesna slika CPU");rail.Controls.Add(cpuI);rail.Controls.Add(cpuQ);
        Group("Stanje na panelu");rail.Controls.Add(field);rail.Controls.Add(ai);
        rail.Controls.Add(sound);sound.CheckedChanged+=delegate{UpdateSound();};
        Group("Senzor B1");material.Items.AddRange(new string[]{"Metalna meta","Plastična meta"});
        material.AccessibleName="Materijal mete B1";material.SelectedIndex=0;rail.Controls.Add(material);
        var distance=new FlowLayoutPanel {AutoSize=true,Margin=Padding.Empty};
        distance.Controls.Add(Style.Label("Razmak (mm)"));distance.Controls.Add(gap);
        gap.AccessibleName="Razmak mete B1 u milimetrima";rail.Controls.Add(distance);
        material.SelectedIndexChanged+=delegate{model.Metal=material.SelectedIndex==0;RefreshModel();};
        gap.ValueChanged+=delegate{if(model.Gap!=(int)gap.Value){model.Gap=(int)gap.Value;RefreshModel();}};
        note.Dock=DockStyle.Bottom;note.AutoSize=false;note.Height=40;note.Padding=new Padding(12,3,10,3);
        note.TextAlign=ContentAlignment.MiddleLeft;note.BackColor=Color.FromArgb(220,232,228);note.ForeColor=Style.Ink;
        Controls.Add(face);Controls.Add(right);Controls.Add(note);Controls.Add(bar);
        name.TextChanged+=delegate{UpdateControls();};
        Message(attach==null?"TIA V14: uključi panel i potvrdi RUN nakon pokretanja standardnog PLCSIM-a.":"Testna veza s instancom.");
        RefreshModel();
    }

    void Group(string title)
    {
        var label=Style.Label(title,true);label.ForeColor=Style.Teal;label.Margin=new Padding(3,11,0,3);rail.Controls.Add(label);
    }
    void Message(string value){note.Text=value;}
    void TogglePower()
    {
        model.Main=!model.Main;model.S0=false;face.CancelPort();
        if(!model.Main)
        {
            model.Commands=0; face.ReleaseMomentary();
            if(session!=null)Disconnect();else Message("Napajanje panela je isključeno.");
        }
        else Message(attach==null?"Panel uključen. Potvrdi RUN ručno i uključi S0.":"Panel je uključen. Ostavi S0 na 0 i poveži lokalnu instancu.");
        RefreshModel();
    }

    static string Levels(int bits,int count)
    {
        char[] chars=new char[count];
        for(int i=0;i<count;i++)chars[i]=(bits & (1<<i))!=0?'1':'0';
        return new string(chars);
    }
    static string Display(string bits)
    {
        if(bits==null)return "—";
        return bits.Length==8?bits.Substring(0,4)+" "+bits.Substring(4):bits;
    }
    string ManualInputText()
    {
        return "%I0.0–7 = "+Levels(model.Inputs,8)+"\r\n%IW64 = "+model.Raw(0)+"\r\n%IW66 = "+model.Raw(1)+"\r\n%I1.4 = "+(model.Branch?"1":"0");
    }
    void UpdateManual()
    {
        if(attach!=null)return;
        adjustingManual=true;
        try{
            if(!model.Main)manualRun.Checked=false;
            running=manualRun.Checked&&model.Main;manualRun.Enabled=model.Main;
            model.Commands=0;bool enabled=model.Branch&&running;
            for(int i=0;i<4;i++){if(!enabled)manualQ[i].Checked=false;manualQ[i].Enabled=enabled;if(enabled&&manualQ[i].Checked)model.Commands|=1<<i;}
            state.Text=running?"RUN · ručna potvrda":"STOP / nije potvrđen RUN";
        }finally{adjustingManual=false;}
    }
    internal void RefreshModel()
    {
        bool wasTripped=model.Tripped, wasUnstable=model.Unstable;
        UpdateManual();model.Resolve();if(attach==null){UpdateManual();model.Resolve();readI=Levels(model.Inputs,8);readQ=Levels(model.Commands,4);}face.CpuRun=running&&model.Main;
        if(!wasTripped&&model.Tripped)Message("F3 je prekinuo +24L zbog kratkog spoja. Postavi S0 na 0, ukloni kratki spoj i vrati F3.");
        else if(!wasUnstable&&model.Unstable)Message("Nestalna povratna veza releja. Provjeri radne i mirne kontakte.");
        if(session!=null && ready && running && !stopping)session.SetFrame(model.Capture());
        if((int)gap.Value!=model.Gap)gap.Value=model.Gap;
        UpdateReadouts();UpdateControls();UpdateSound();face.Invalidate();
    }
    void UpdateSound()
    {
        bool on=sound.Checked && (model.Loads & 8)!=0;
        if(on==sounding)return;
        sounding=on;
        try{if(on)buzzer.PlayLooping();else buzzer.Stop();}
        catch(InvalidOperationException){Message("Audioizlaz je nedostupan. Aktivnost BZ prikazana je na panelu.");}
    }
    void UpdateReadouts()
    {
        powerInfo.Text=!model.Main?"Panel isključen":model.Tripped?"F3 isključen  ·  S0 = "+(model.S0?"1":"0"):
            model.S0?"S0 = 1   ·   +24L aktivan":"S0 = 0   ·   +24L isključen";
        cpuI.Text="%I0.0–7    "+Display(readI);cpuQ.Text="%Q0.0–3    "+Display(readQ);
        field.Text="I1–I8    "+Display(Levels(model.Inputs,8))+"\nH1  H2  H3  BZ    "+Levels(model.Loads,4);
        ai.Text="P1   "+(model.Raw(0)*10.0/27648).ToString("0.0",System.Globalization.CultureInfo.GetCultureInfo("hr-HR"))+" V    ("+model.Raw(0)+")\n"+
            "P2   "+(model.Raw(1)*10.0/27648).ToString("0.0",System.Globalization.CultureInfo.GetCultureInfo("hr-HR"))+" V    ("+model.Raw(1)+")";
    }
    void UpdateControls()
    {
        name.Enabled=analog.Enabled=session==null;
        connect.Enabled=session==null?model.Main&&!model.S0&&!String.IsNullOrWhiteSpace(name.Text):!stopping;
        connect.Text=session==null?"Poveži":"Odspoji";
        power.Text=model.Main?"Isključi panel":"Uključi panel";fuse.Visible=model.Tripped;fuse.Enabled=!model.S0;
        wireToggle.Text=face.ShowWires?"Sakrij vodiče":"Prikaži vodiče";
        face.CanSwitch=attach==null?running:session==null || ready&&running&&!stopping;
    }
    void Connect()
    {
        if(attach==null || session!=null || !model.Main || model.S0)return;
        string instance=name.Text.Trim();if(instance.Length==0)return;
        ready=running=stopping=false; state.Text="Povezivanje…";detail=null;
        Message("Povezivanje s lokalnom instancom "+instance+"…");
        PanelSession link=null;
        link=new PanelSession(()=>attach(instance),analog.Checked,
            sample=>Post(delegate{if(session==link&&!stopping)Sample(sample);}),
            error=>Post(delegate{if(session==link)Ended(error);}));
        session=link;UpdateControls();link.Start();
    }
    void Post(Action callback)
    {
        try{BeginInvoke(callback);}catch(InvalidOperationException){/* Window already destroyed. */}
    }
    void Sample(PlcSample sample)
    {
        bool nextRun=sample.outputBits!=null && String.Equals(sample.state,"Run",StringComparison.OrdinalIgnoreCase);
        string nextI=nextRun?sample.inputByteBits:null,nextQ=nextRun?sample.outputBits.Substring(0,4):null;
        if(ready&&detail==sample.state&&nextI==readI&&nextQ==readQ)return;
        bool first=!ready,previouslyRunning=running;ready=true;running=nextRun;
        detail=sample.state;readI=nextI;readQ=nextQ;
        model.Commands=0;if(nextQ!=null)for(int i=0;i<4;i++)if(nextQ[i]=='1')model.Commands|=1<<i;
        state.Text="CPU "+(detail??"—").ToUpperInvariant();
        if(!running)
        {
            model.S0=false;face.ReleaseMomentary();Message("Veza je otvorena. Postavi virtualnu CPU u RUN.");
        }
        else if(first||!previouslyRunning)Message("CPU je u RUN-u. Uključi S0 na prednjoj ploči.");
        RefreshModel();
    }
    void Disconnect()
    {
        if(session==null||stopping)return;
        stopping=true;ready=running=false;readI=readQ=null;model.Commands=0;model.S0=false;
        face.ReleaseMomentary();state.Text="Odspajanje…";session.Stop();RefreshModel();
    }
    void Ended(string error)
    {
        session=null;stopping=ready=running=false;detail=null;readI=readQ=null;
        model.Commands=0;model.S0=false;face.ReleaseMomentary();
        state.Text=error==null?"Odspojeno":"Veza prekinuta";
        Message(error??"Instanca je odspojena.");RefreshModel();
        if(closing)Close();
    }
    void Fullscreen(bool on)
    {
        if(on==fullMode)return;
        if(on)
        {
            previousState=WindowState;previousBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
            Rectangle screen=Screen.FromControl(this).Bounds;WindowState=FormWindowState.Normal;
            FormBorderStyle=FormBorderStyle.None;Bounds=screen;
        }
        else{FormBorderStyle=FormBorderStyle.Sizable;WindowState=FormWindowState.Normal;Bounds=previousBounds;WindowState=previousState;}
        fullMode=on;right.Visible=!on;bar.Visible=!on;note.Visible=!on;face.Focus();
        if(on)face.ContextMenuStrip=ExitMenu();else if(face.ContextMenuStrip!=null){face.ContextMenuStrip.Dispose();face.ContextMenuStrip=null;}
    }
    ContextMenuStrip ExitMenu()
    {
        var m=new ContextMenuStrip();
        m.Items.Add("Vrati radni prikaz (Esc)",null,delegate{Fullscreen(false);});
        m.Items.Add("Prikaži / sakrij vodiče",null,delegate{face.ShowWires=!face.ShowWires;RefreshModel();});
        return m;
    }
    void OpenTerminals()
    {
        using(var dialog=new Form{Text="CPU 1214C · sve stezaljke",StartPosition=FormStartPosition.CenterParent,Size=new Size(Math.Min(1180,Screen.FromControl(this).WorkingArea.Width-30),Math.Min(460,Screen.FromControl(this).WorkingArea.Height-30)),MinimizeBox=false,ShowInTaskbar=false})
        {dialog.Controls.Add(new TerminalOverview(model));dialog.ShowDialog(this);}
    }
    void OpenWiring()
    {
        if(model.S0){Message("Za uređivanje ožičenja postavi S0 na 0.");return;}
        face.CancelPort();
        using(var dialog=new WiringDialog(model,delegate{face.ShowWires=true;RefreshModel();}))dialog.ShowDialog(this);
    }
    void OpenGuide()
    {
        using(var dialog=new Form{Text="PLC-700 R5 · Upute za TIA",StartPosition=FormStartPosition.CenterParent,
                                  Size=new Size(700,560),MinimizeBox=false,ShowInTaskbar=false})
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Guide"))
        using(var reader=new StreamReader(stream))
        {
            var text=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,
                BackColor=Style.Paper,ForeColor=Style.Ink,Font=new Font("Segoe UI",10.5f),
                Text=reader.ReadToEnd().Replace("\r\n","\n").Replace("\n",Environment.NewLine)};
            dialog.Controls.Add(text);text.Select(0,0);dialog.ShowDialog(this);
        }
    }
    static readonly Dictionary<Keys,string> Shortcuts=new Dictionary<Keys,string>
        {{Keys.A,"START"},{Keys.S,"STOP"},{Keys.D,"S1"},{Keys.F,"S2"},{Keys.L,"LS"}};
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if(e.KeyCode==Keys.F11 || (fullMode&&e.KeyCode==Keys.Escape)){Fullscreen(!fullMode);e.SuppressKeyPress=true;return;}
        if(e.KeyCode==Keys.Escape){face.CancelPort();return;}
        if(name.Focused || e.Control || e.Alt)return;
        string key;if(Shortcuts.TryGetValue(e.KeyCode,out key)){face.Keyboard(key,true);e.SuppressKeyPress=true;}
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);string key;if(Shortcuts.TryGetValue(e.KeyCode,out key))face.Keyboard(key,false);
    }
    protected override void OnDeactivate(EventArgs e){base.OnDeactivate(e);if(face!=null)face.ReleaseMomentary();}
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if(session!=null){e.Cancel=true;closing=true;Disconnect();}
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing && buzzer!=null){if(sounding)buzzer.Stop();buzzer.Dispose();tone.Dispose();}
        base.Dispose(disposing);
    }
}
