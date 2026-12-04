using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Siemens.Simatic.Simulation.Runtime;

// This test fixture is never included in the application or its ZIP.
namespace Siemens.Simatic.Simulation.Runtime
{
    public sealed class ImageArea
    {
        public readonly byte[] Bytes=new byte[68];
        public int AnalogWrites; public bool Fail;
        public byte ReadByte(uint n){if(Fail)throw new IOException("test loss");lock(Bytes)return Bytes[n];}
        public void WriteBit(uint n,byte bit,bool value)
        {lock(Bytes){int mask=1<<bit;Bytes[n]=(byte)(value?(Bytes[n]|mask):(Bytes[n]&~mask));}}
        public uint WriteBytes(uint start,byte[] values)
        {lock(Bytes){Array.Copy(values,0,Bytes,start,values.Length);AnalogWrites++;return (uint)values.Length;}}
    }
    public interface IInstance : IDisposable
    {
        string OperatingState{get;} ImageArea InputArea{get;} ImageArea OutputArea{get;}
    }
    public sealed class VirtualCpu:IInstance
    {
        public volatile string Mode="Run"; public volatile bool Released;
        readonly ImageArea ins=new ImageArea(),outs=new ImageArea();
        public string OperatingState{get{return Mode;}}
        public ImageArea InputArea{get{return ins;}}
        public ImageArea OutputArea{get{return outs;}}
        public void Dispose(){Released=true;}
    }
    public static class SimulationRuntimeManager
    {
        public static VirtualCpu Cpu;
        public static IInstance CreateInterface(string name)
        {if(name!="PLC_1")throw new ArgumentException("Pogrešan naziv");return Cpu;}
    }
}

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
    static void Mouse(PanelView view,string method,float x,float y)
    {
        float s=Math.Max(.01f,Math.Min((view.ClientSize.Width-16)/700f,(view.ClientSize.Height-12)/500f));
        int px=(int)Math.Round((view.ClientSize.Width-700*s)/2+s*x),py=(int)Math.Round((view.ClientSize.Height-500*s)/2+s*y);
        var e=new MouseEventArgs(MouseButtons.Left,1,px,py,0);
        typeof(PanelView).GetMethod(method,Private).Invoke(view,new object[]{e});
    }
    static void Press(PanelView v,float x,float y){Mouse(v,"OnMouseDown",x,y);Mouse(v,"OnMouseUp",x,y);}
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
    static void Window(bool withAnalog)
    {
        var cpu=new VirtualCpu();SimulationRuntimeManager.Cpu=cpu;
        cpu.InputArea.Bytes[1]=0x85;
        var runtime=new LocalRuntime(Assembly.GetExecutingAssembly().Location);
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
            SimulationRuntimeManager.Cpu=new VirtualCpu();
            using(var probe=Plc.Open(new LocalRuntime(Assembly.GetExecutingAssembly().Location),"PLC_1",false))
                Check(probe.Exchange("00000000").outputBits=="000000","direct I/Q adapter access");
            Window(false);Window(true);
            using(var form=new PanelWindow(s=>{throw new FileNotFoundException("Lokalni API nije instaliran.");}))
            {
                form.Show();Field<Button>(form,"power").PerformClick();Field<Button>(form,"connect").PerformClick();
                Until(()=>Field<PanelSession>(form,"session")==null,"unavailable SDK");
                Check(Field<Label>(form,"note").Text.Contains("API"),"actionable SDK error");form.Close();
            }
            Console.WriteLine(checks+" assertions passed; native UI, R5 circuits and a test double of the Siemens API.");return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
