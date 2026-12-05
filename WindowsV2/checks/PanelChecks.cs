using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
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
    static void Mode(string value)
    {
        File.WriteAllText("test-mode.txt", value);
    }
    static void Window(int port)
    {
        using (var probe = new S7.Net.Plc(S7.Net.CpuType.S71200, "127.0.0.1", port, 0, 1))
        using (var form = new PanelWindow(port))
        {
            probe.Open();
            Func<int,int,byte[]> read = (offset,count) => probe.ReadBytes(S7.Net.DataType.DataBlock,100,offset,count);
            form.Show(); Application.DoEvents();
            var model=Field<Circuit>(form,"model"); var view=Field<PanelView>(form,"face");
            var connect=Field<Button>(form,"connect"); var power=Field<Button>(form,"power");
            var address=Field<TextBox>(form,"name"); var note=Field<Label>(form,"note");
            Check(!connect.Enabled && !model.Main && !view.ShowWires, "initial panel");
            Check(view.Hit(new PointF(30,80))=="J:L1" && view.Hit(new PointF(612,82))=="S0", "R5 geometry");
            Check(address.Text=="127.0.0.1" && form.Text.Contains("Basic V14"), "default Basic profile");
            power.PerformClick();
            address.Text="invalid"; connect.PerformClick();
            Until(()=>Field<PanelSession>(form,"session")==null && note.Text.Contains("IPv4"), "invalid address");
            address.Text="127.0.0.1"; Mode("wrong-db");
            Until(()=>read(0,1)[0]=='F', "incorrect target ready");
            var before=read(4,8);
            connect.PerformClick();
            Until(()=>Field<PanelSession>(form,"session")==null && note.Text.Contains("R5B1"), "wrong DB rejected");
            Check(BitConverter.ToString(before)==BitConverter.ToString(read(4,8)), "no writes to wrong DB");

            Mode("empty"); Until(()=>read(0,1)[0]=='R', "expected signature");
            connect.PerformClick();
            Until(()=>Field<bool>(form,"running"), "OB1 acknowledgement: "+note.Text);
            Check(!model.S0 && model.Commands==0, "neutral after connecting");
            Press(view,612,82);
            Until(()=>read(14,1)[0]==2, "S0 supplies normally closed STOP");
            Mouse(view,"OnMouseDown",45,285);
            Until(()=>read(14,1)[0]==3, "START in virtual process image");
            Check(model.Loads==0, "empty PLC program does not drive H1");
            Mode("program"); Until(()=>model.Loads==1, "PLC output only drives H1");
            Mouse(view,"OnMouseUp",45,285); Until(()=>model.Loads==0, "START/H1 released");
            var edges=read(18,1)[0]; Press(view,45,285);
            Until(()=>read(18,1)[0]!=edges && read(14,1)[0]==2, "quick press reaches at least one PLC cycle");
            view.Keyboard("S1",true); view.Keyboard("S2",true); Until(()=>read(14,1)[0]==14, "parallel inputs");
            view.ReleaseMomentary(); Until(()=>read(14,1)[0]==2, "release momentary controls");
            Press(view,578,158); Press(view,661,194);
            Until(()=>BitConverter.ToString(read(8,4))=="36-00-6C-00" && model.Loads==2, "two words and analog threshold");
            model.Pots[0]=49; form.RefreshModel();
            Until(()=>BitConverter.ToString(read(8,4))=="34-EC-6C-00" && model.Loads==0, "4.9 V below threshold");

            using(var other = new PanelWindow(port))
            {
                other.Show(); Field<Button>(other,"power").PerformClick(); Field<Button>(other,"connect").PerformClick();
                Until(()=>Field<PanelSession>(other,"session")==null
                    && Field<Label>(other,"note").Text.Contains("Drugi panel"), "second panel cannot take active DB");
                other.Close();
            }
            Check(Field<bool>(form,"running"), "active session retained");
            Press(view,612,82); Until(()=>BitConverter.ToString(read(6,6))=="00-00-00-00-00-00", "supply off clears digital and analog");
            Press(view,30,80);Press(view,126,80);Check(model.Wires.Count==30&&view.ShowWires,"visible patch operation");
            Press(view,30,80);Press(view,126,80);Check(model.Wires.Count==29,"remove same lead");
            Field<Button>(form,"full").PerformClick(); Check(form.FormBorderStyle==FormBorderStyle.None && !Field<Panel>(form,"right").Visible,"fullscreen front plate");
            typeof(PanelWindow).GetMethod("OnKeyDown",Private).Invoke(form,new object[]{new KeyEventArgs(Keys.Escape)});
            Check(form.FormBorderStyle==FormBorderStyle.Sizable, "escape restores window");

            Press(view,612,82); Mouse(view,"OnMouseDown",45,285); Until(()=>model.Loads==1,"energized before STOP");
            Mode("stop");
            Until(()=>Field<PanelSession>(form,"session")==null && note.Text.Contains("OB1"), "stale acknowledgement disconnects");
            Check(!model.S0 && model.Loads==0 && model.Commands==0, "no stale outputs");
            Check(BitConverter.ToString(read(6,6))=="00-00-00-00-00-00", "disconnect releases inputs");
            Mode("program"); connect.PerformClick(); Until(()=>Field<bool>(form,"running"), "reconnect");
            Check(!model.S0 && model.Loads==0, "requires rearming");
            Press(view,612,82); Until(()=>read(14,1)[0]==2,"rearmed after restart");
            form.Close(); Until(()=>form.IsDisposed,"window closes during active session");
            Check(BitConverter.ToString(read(6,6))=="00-00-00-00-00-00","window close releases owned inputs");
        }
    }

    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Electrical(); Window(int.Parse(args[0]));
            Console.WriteLine(checks+" assertions passed: native panel, electrical model and loopback S7 server.");
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
