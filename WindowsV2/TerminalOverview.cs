using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

// The same physical pin map is embedded from TIA/PLC700_R5/CPU1214C_stezaljke.csv.
internal sealed class TerminalOverview : Panel
{
    internal sealed class Pin
    {
        internal readonly string Bank, Number, Name, Address, Jack;
        internal Pin(string[] x){Bank=x[0];Number=x[1];Name=x[2];Address=x[3];Jack=x[4];}
        internal string Key {get{return Bank+"."+Number;}}
    }
    readonly Circuit model;
    readonly FlowLayoutPanel rows=new FlowLayoutPanel();
    readonly Dictionary<string,Label> labels=new Dictionary<string,Label>();
    internal static readonly List<Pin> Pins=ReadPins();
    static List<Pin> ReadPins(){
        var result=new List<Pin>();
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("CpuTerminals"))){
            reader.ReadLine();string line;
            while((line=reader.ReadLine())!=null){if(line.Length==0)continue;string[] x=line.Split(';');if(x.Length!=5)throw new FormatException("CPU terminal profile");result.Add(new Pin(x));}
        }
        if(result.Count!=35)throw new FormatException("Expected 35 CPU terminals");
        return result;
    }
    internal static string Status(Circuit m,Pin p)
    {
        if(p.Bank=="X10"&&Int32.Parse(p.Number)<=3)return "SIMBOLIČKI";
        if(p.Key=="X10.6"||p.Bank=="X11"||p.Key=="X12.1")return "UGRAĐENO";
        if(p.Jack.Length==0)return "REZERVA";
        Func<string,bool> connected=k=>m.Wires.Exists(w=>w.A==k||w.B==k);
        if(p.Bank=="X10")return connected(p.Jack)?"SPOJENO":"SLOBODNO";
        int n=(connected(p.Jack+".1")?1:0)+(connected(p.Jack+".2")?1:0);
        return n==2?"SPOJENO":n==1?"1/2 VODA":"SLOBODNO";
    }
    internal TerminalOverview(Circuit model){
        this.model=model;Dock=DockStyle.Fill;AutoScroll=true;BackColor=Color.FromArgb(245,249,247);
        rows.FlowDirection=FlowDirection.TopDown;rows.WrapContents=false;rows.AutoSize=true;
        rows.AutoSizeMode=AutoSizeMode.GrowAndShrink;rows.Padding=new Padding(8);rows.Location=new Point(0,0);
        rows.Controls.Add(new Label{Text="CPU 1214C AC/DC/RLY · 35 stezaljki",AutoSize=true,Font=new Font("Segoe UI",12,FontStyle.Bold)});
        rows.Controls.Add(new Label{Text="Boja označava vodiče, ne bit. 1/2 VODA = jedan kraj suhog kontakta; SPOJENO ne dokazuje zatvoren krug.",AutoSize=true});
        AddStrip("X10 · napajanje i digitalni ulazi",0,10);
        AddStrip("X10 · nastavak",10,10);
        AddStrip("X11 · integrirani analogni ulazi",20,3);
        AddStrip("X12 · relejni izlazi",23,12);
        Controls.Add(rows);UpdatePins();
    }
    void AddStrip(string title,int start,int count)
    {
        rows.Controls.Add(new Label{Text=title,AutoSize=true,Margin=new Padding(3,5,3,1),Font=new Font("Segoe UI",9,FontStyle.Bold)});
        var strip=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=Padding.Empty,Padding=Padding.Empty};
        for(int i=start;i<start+count;i++){
            var p=Pins[i];
            var l=new Label{Size=new Size(90,47),Margin=new Padding(2),TextAlign=ContentAlignment.MiddleCenter,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Segoe UI",8)};
            l.AccessibleName=p.Bank+":"+p.Number+" "+p.Name+" "+p.Address;
            labels.Add(p.Key,l);strip.Controls.Add(l);
        }
        rows.Controls.Add(strip);
    }
    internal void UpdatePins()
    {
        foreach(var p in Pins){
            string status=Status(model,p);var l=labels[p.Key];
            l.Text=p.Bank+":"+p.Number+"\n"+(p.Address.StartsWith("%")?p.Address:p.Name)+"\n"+status;
            l.ForeColor=Color.FromArgb(34,57,48);
            l.BackColor=status=="SPOJENO"?Color.FromArgb(214,234,220):
                status=="1/2 VODA"?Color.FromArgb(255,240,212):
                status=="UGRAĐENO"||status=="SIMBOLIČKI"?Color.FromArgb(226,237,241):
                status=="REZERVA"?Color.FromArgb(228,233,231):Color.WhiteSmoke;
        }
    }
}
