using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

internal static class PanelChecks
{
    static int checks;
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
    static T Field<T>(object target,string name){return (T)target.GetType().GetField(name,Private).GetValue(target);}
    static void Until(Func<bool> done,string reason)
    {
        var clock=Stopwatch.StartNew();
        while(!done()&&clock.ElapsedMilliseconds<6000){Application.DoEvents();Thread.Sleep(10);}
        Check(done(),reason);
    }
    static void Mouse(PanelView view,string method,float x,float y,int wheel=0)
    {
        float s=Math.Max(.01f,Math.Min((view.ClientSize.Width-16)/700f,(view.ClientSize.Height-12)/500f));
        int px=(int)Math.Round((view.ClientSize.Width-700*s)/2+s*x),py=(int)Math.Round((view.ClientSize.Height-500*s)/2+s*y);
        var e=new MouseEventArgs(wheel==0?MouseButtons.Left:MouseButtons.None,1,px,py,wheel);
        typeof(PanelView).GetMethod(method,Private).Invoke(view,new object[]{e});
    }
    static void Press(PanelView v,float x,float y){Mouse(v,"OnMouseDown",x,y);Mouse(v,"OnMouseUp",x,y);}
    static LocalRuntime NewStation(out dynamic cpu)
    {
        var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SiemensFixture.dll");
        var runtime=new LocalRuntime(path);
        var manager=runtime.Api.GetType(LocalRuntime.Namespace+"SimulationRuntimeManager",true);
        cpu=manager.GetMethod("Reset").Invoke(null,null);
        Check(Object.ReferenceEquals((object)cpu,runtime.Create("PLC_1")),"test runtime instance identity");
        return runtime;
    }
    static void Electrical()
    {
        var m=new Circuit();
        Check(m.Ports.Count==76&&m.Wires.Count==29 && !m.Main && !m.S0,"R5 and default harness");
        m.Resolve();Check(m.Inputs==0&&m.Loads==0,"cold start");
        m.Main=true;m.S0=true;m.Resolve();Check(m.Inputs==2 && m.Loads==0,"normally closed STOP, no local program");
        foreach(string key in new[]{"START","S1","S2","SW1","SW2","LS"})m.Keys.Add(key);
        m.Gap=4;m.Resolve();Check(m.Inputs==255,"eight digital inputs");
        m.Keys.Add("STOP");m.Gap=5;m.Resolve();Check(m.Inputs==125,"STOP pressed, metal out of range");
        m.Gap=0;m.Metal=false;m.Resolve();Check(m.Inputs==125,"plastic target");m.Metal=true;
        m.Pots[0]=50;m.Pots[1]=100;Check(m.Raw(0)==13824&&m.Raw(1)==27648,"analog scale");
        m.Commands=15;m.Resolve();Check(m.Loads==15&&!m.ChangeWire("L1","M1"),"four contact outputs and wiring lock");
        m.S0=false;m.ChangeWire("M4","H1-");m.S0=true;m.Resolve();Check(m.Commands==15&&m.Loads==14,"command without load return");
        m.S0=false;m.ChangeWire("L1","M1");m.S0=true;m.Resolve();Check(m.Tripped&&!m.Branch&&m.Loads==0&&m.Raw(0)==0&&m.Inputs==0,"fuse");
        m.S0=false;m.Tripped=false;m.Restore();m.ChangeWire("L12","R1-A1");m.ChangeWire("M8","R1-A2");
        m.ChangeWire("L12","R1-11");m.ChangeWire("R1-14","I7");m.Keys.Remove("LS");m.S0=true;m.Resolve();
        Check(m.Relays==1 && (m.Inputs&64)!=0,"auxiliary relay");
    }
    static void ManualWindow()
    {
        using(var form=new PanelWindow())
        {
            form.Show();Application.DoEvents();
            var model=Field<Circuit>(form,"model");
            var view=Field<PanelView>(form,"face");
            var run=Field<CheckBox>(form,"manualRun");
            var q=Field<CheckBox[]>(form,"manualQ")[0];
            var snapshot=Field<TextBox>(form,"snapshot");
            var capture=Field<FlowLayoutPanel>(form,"rail").Controls.OfType<Button>()
                .Single(b=>b.Text=="Snimi ulaze za SIM tablicu");
            Action<bool> supply=on=>{if(model.S0!=on)Press(view,612,82);Check(model.S0==on,"manual S0");};
            Action<bool> returnQ=on=>{
                if(model.Branch)q.Checked=on;
                else Check(!q.Enabled && !q.Checked,"manual output cleared with S0 off");
                Check(((model.Commands & 1)!=0)==on && ((model.Loads & 1)!=0)==on,"manual Q / physical H1");
            };
            Field<Button>(form,"power").PerformClick();
            Press(view,612,82);
            Check(!model.S0 && !run.Checked,"manual RUN must be confirmed before S0");
            run.Checked=true;
            Action<bool,bool,bool,bool> digital=(on,start,stop,command)=>{
                supply(on);view.Keyboard("START",start);view.Keyboard("STOP",stop);
                capture.PerformClick();
                string bits=(on&&start?"1":"0")+(on&&!stop?"1":"0")+"000000";
                Check(snapshot.Text.Contains("%I0.0–7 = "+bits),"manual snapshot of START/STOP: "+bits);
                returnQ(command);
            };
            digital(false,false,false,false);  // D1, no working supply
            digital(true,false,false,false);
            Check(!q.Checked,"no local digital program");
            digital(true,true,false,true);
            digital(true,false,false,true);     // D4, hold
            digital(true,false,true,false);
            digital(true,true,true,false);
            digital(true,true,false,false);     // D7, STOP released with START held
            digital(true,false,false,false);
            digital(true,true,false,true);
            view.Keyboard("START",false);
            Check(snapshot.Text.Contains("%I0.0–7 = 11000000") && model.Inputs==2,"captured pulse survives button release");
            supply(false);returnQ(false);supply(true);
            Press(view,578,155);
            Action<int,int,bool> analog=(percent,word,command)=>{
                int steps=percent-model.Pots[0];
                for(int i=0;i<Math.Abs(steps);i++)Mouse(view,"OnMouseWheel",578,155,Math.Sign(steps)*120);
                capture.PerformClick();
                Check(snapshot.Text.Contains("%IW64 = "+word+"\r\n"),"manual analog word: "+word);
                Check(snapshot.Text.Contains("%IW66 = 0") && snapshot.Text.EndsWith("%I1.4 = "+(model.Branch?"1":"0")),
                    "manual second channel and S0 enable");
                returnQ(command);
            };
            analog(49,13548,false);analog(50,13824,true);analog(51,14100,true);
            // The operator enters the Q obtained with enable=0 in the SIM table, while S0 remains on.
            analog(51,14100,false);analog(51,14100,true);analog(49,13548,false);
            supply(false);analog(49,0,false);
            supply(true);returnQ(true);run.Checked=false;
            Check(!model.S0 && !q.Checked && model.Loads==0,"withdrawn manual RUN releases outputs");
            form.Close();
        }
    }

    static void Window(bool withAnalog)
    {
        dynamic cpu;var runtime=NewStation(out cpu);
        cpu.InputArea.Bytes[1]=0x85;
        using(var form=new PanelWindow(name=>Plc.Open(runtime,name,false)))
        {
            form.Show();Application.DoEvents();
            var m=Field<Circuit>(form,"model");var view=Field<PanelView>(form,"face");
            var connect=Field<Button>(form,"connect");var power=Field<Button>(form,"power");
            var analog=Field<CheckBox>(form,"analog");
            Check(!connect.Enabled&&!m.Main&&!view.ShowWires,"real initial window");
            Check(view.Hit(new PointF(30,80))=="J:L1"&&view.Hit(new PointF(612,82))=="S0","R5 geometry");
            power.PerformClick();analog.Checked=withAnalog;
            Check(m.Main && connect.Enabled,"powered panel must enable the connection button");
            connect.PerformClick();
            try{Until(()=>Field<bool>(form,"running"),"connect to adapter");}
            catch{Console.Error.WriteLine("Panel status: "+Field<Label>(form,"state").Text+" | "+Field<Label>(form,"note").Text+
                " | control visible="+connect.Visible+" | window handle="+form.IsHandleCreated+" | analog="+withAnalog);throw;}
            Check(m.Commands==0&&m.Loads==0,"no output program in panel");
            Press(view,612,82);
            Until(()=>cpu.InputArea.ReadByte(0)==2 && (!withAnalog || (cpu.InputArea.ReadByte(1)&16)!=0),"S0 and NC stop enabled");
            Mouse(view,"OnMouseDown",45,285);
            Until(()=>cpu.InputArea.ReadByte(0)==3,"START reaches process image");
            Check(m.Loads==0,"START alone cannot light H1");
            cpu.OutputArea.WriteBit(0,0,true);Until(()=>m.Loads==1,"only CPU output drives H1");
            Mouse(view,"OnMouseUp",45,285);Until(()=>cpu.InputArea.ReadByte(0)==2,"START released");
            view.Keyboard("S1",true);view.Keyboard("S2",true);Until(()=>cpu.InputArea.ReadByte(0)==14,"simultaneous contacts");
            view.ReleaseMomentary();Until(()=>cpu.InputArea.ReadByte(0)==2,"release contacts on deactivation");
            Press(view,578,158);Press(view,661,194);
            if(withAnalog)
            {
                Until(()=>cpu.InputArea.ReadByte(64)==0x36 && cpu.InputArea.ReadByte(66)==0x6c,"5 V and 10 V");
                Check(cpu.InputArea.ReadByte(65)==0 && cpu.InputArea.ReadByte(67)==0 && cpu.InputArea.ReadByte(1)==0x95,"word order and preserved neighbouring bits");
            }
            else Check(cpu.InputArea.AnalogWrites==0 && cpu.InputArea.ReadByte(1)==0x85,"digital-only project");
            Press(view,612,82);Until(()=>cpu.InputArea.ReadByte(0)==0&&(!withAnalog||cpu.InputArea.ReadByte(64)==0),"S0 cuts inputs");
            Check(m.Commands==1 && m.Loads==0,"branch off leaves observed CPU command");
            Press(view,30,80);Press(view,126,80);Check(m.Wires.Count==30&&view.ShowWires,"visible patch operation");
            Press(view,30,80);Press(view,126,80);Check(m.Wires.Count==29,"remove same lead");
            Press(view,612,82);cpu.Mode="Stop";
            Until(()=>!m.S0&&m.Commands==0&&!Field<bool>(form,"running"),"CPU STOP drops working supply");
            cpu.Mode="Run";Until(()=>Field<bool>(form,"running"),"CPU RUN without stale inputs");
            Check(!m.S0 && cpu.InputArea.ReadByte(0)==0,"requires S0 re-arm");
            var full=Field<Button>(form,"full");full.PerformClick();
            Check(form.FormBorderStyle==FormBorderStyle.None && !Field<Panel>(form,"right").Visible,"fullscreen front plate");
            typeof(PanelWindow).GetMethod("OnKeyDown",Private).Invoke(form,new object[]{new KeyEventArgs(Keys.Escape)});
            Check(form.FormBorderStyle==FormBorderStyle.Sizable,"escape restores window");
            Press(view,612,82);Until(()=>cpu.InputArea.ReadByte(0)==2,"rearmed");
            if(withAnalog)
            {
                cpu.OutputArea.Fail=true;
                Until(()=>cpu.Released&&Field<PanelSession>(form,"session")==null,"loss releases interface");
                Check(!m.S0&&m.Commands==0&&m.Loads==0,"no stale output after link loss");
                form.Close();
            }
            else form.Close();
            Until(()=>form.IsDisposed&&cpu.Released,"normal close cleans session");
            Check(cpu.InputArea.ReadByte(0)==0&&cpu.InputArea.ReadByte(1)==0x85,"owned inputs released");
            if(withAnalog)Check(cpu.InputArea.ReadByte(64)==0&&cpu.InputArea.ReadByte(66)==0,"owned words released");
        }
    }
    [STAThread] static int Main()
    {
        try
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Electrical();
            ManualWindow();
            dynamic cpu;var runtime=NewStation(out cpu);
            using(var probe=Plc.Open(runtime,"PLC_1",false))
                Check(probe.Exchange("00000000").outputBits=="000000","direct I/Q adapter access");
            Window(false);Window(true);
            using(var form=new PanelWindow(s=>{throw new FileNotFoundException("Lokalni API nije instaliran.");}))
            {
                form.Show();Field<Button>(form,"power").PerformClick();Field<Button>(form,"connect").PerformClick();
                Until(()=>Field<PanelSession>(form,"session")==null,"unavailable SDK");
                Check(Field<Label>(form,"note").Text.Contains("API"),"actionable SDK error");form.Close();
            }
            Console.WriteLine(checks+" assertions passed; native manual V14 panel, R5 circuits and a test double of the Siemens API.");return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
