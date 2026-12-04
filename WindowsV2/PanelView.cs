using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;

internal sealed class PanelView : Control
{
    readonly Circuit model;
    readonly Bitmap plate;
    readonly ToolTip tip = new ToolTip();
    internal event Action Changed;
    internal event Action<string> Notice;
    internal bool ShowWires { get; set; }
    internal bool CanSwitch = true;
    internal string SelectedPort { get; private set; }
    static readonly string[] Buttons = {"START", "STOP", "S1", "S2", "SW1", "SW2"};
    static readonly string[] Dark = {"#39684b", "#997e39", "#81463e", "#35434b"};
    static readonly string[] Lit = {"#73f49c", "#ffdb62", "#ff7268", "#51c8b7"};
    readonly HashSet<string> keyboard = new HashSet<string>();
    string held, hover;
    int dial = -1;
    double lastAngle, unwrappedAngle;
    internal bool CpuRun;
    readonly Font reading = new Font("Segoe UI", 6.6f, FontStyle.Bold, GraphicsUnit.Pixel);
    readonly StringFormat centered = new StringFormat { Alignment = StringAlignment.Center };

    internal PanelView(Circuit model)
    {
        this.model = model;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Plate"))
        using (var image = Image.FromStream(stream)) plate = new Bitmap(image);
        DoubleBuffered = true; ResizeRedraw = true; TabStop = true;
        SetStyle(ControlStyles.Selectable, true);
        AccessibleName = "Prednja ploča PLC-700 R5";
        BackColor = Color.FromArgb(229, 235, 233);
    }

    RectangleF PlateBounds()
    {
        float s = Math.Max(0.01f, Math.Min((ClientSize.Width - 16) / 700f, (ClientSize.Height - 12) / 500f));
        return new RectangleF((ClientSize.Width - 700*s)/2, (ClientSize.Height - 500*s)/2, 700*s, 500*s);
    }

    internal PointF ToPanel(Point location)
    {
        var b = PlateBounds(); float s = b.Width / 700;
        return new PointF((location.X - b.X)/s, (location.Y - b.Y)/s);
    }

    static Color C(string value) { return ColorTranslator.FromHtml(value); }
    static void Circle(Graphics g, float x, float y, float r, string color)
    {
        using (var b = new SolidBrush(C(color))) g.FillEllipse(b, x-r, y-r, 2*r, 2*r);
    }
    static void Line(Graphics g, string color, float width, float x, float y, float u, float v)
    {
        using (var p = new Pen(C(color), width) { StartCap=LineCap.Round, EndCap=LineCap.Round })
            g.DrawLine(p, x,y,u,v);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        RectangleF box = PlateBounds();
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(plate, box);
        g.TranslateTransform(box.X, box.Y); g.ScaleTransform(box.Width/700, box.Height/500);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (ShowWires) DrawWires(g);
        for (int i=0; i<4; i++)
        {
            bool on=(model.Loads & (1<<i)) != 0;
            Circle(g,415+i*70,285,9.9f,on ? Lit[i] : Dark[i]);
            if(i<3 && on)Circle(g,412+i*70,282,2.1f,"#fff9e6");
        }
        for(int x=621;x<=629;x+=4)Line(g,"#919d9e",1.3f,x,281,x,289);
        Circle(g,209,126.5f,1.35f,!model.Main?"#55615e":CpuRun?"#79ef98":"#e6ae58");
        var save = g.Save();
        g.TranslateTransform(612,82); g.RotateTransform(model.S0?40:-40);
        using (var b = new SolidBrush(C("#24383e"))) g.FillRectangle(b,-5.4f,-16,10.8f,32);
        Line(g,"#f1f5ee",2.8f,0,-12.4f,0,-3.4f); g.Restore(save);
        for (int i=0;i<2;i++)
        {
            float x=285+i*60; bool on=model.Keys.Contains(Buttons[i+4]);
            Line(g,"#d4dbd8",2.5f,x-6,285+(on?-6:6),x+6,285+(on?6:-6));
            float k=578+i*68;
            float radians=(float)((model.Pots[i]*2.7-135)*Math.PI/180.0);
            float dx=(float)Math.Sin(radians), dy=-(float)Math.Cos(radians);
            Line(g,"#baf4e5",2.8f,k+dx*8,179+dy*8,k+dx*20,179+dy*20);
            string voltage=(model.Raw(i)*10.0/27648).ToString("0.0", CultureInfo.GetCultureInfo("hr-HR")) + " V";
            g.DrawString(voltage,reading,Brushes.DarkSlateGray,new PointF(k,211),centered);
            Circle(g,420+i*190,397,3.2f,(model.Relays & (1<<i))!=0?"#76e791":"#63716b");
        }
        for (int i=0;i<4;i++) if (model.Keys.Contains(Buttons[i]))
        {
            using (var p = new Pen(Color.White,2)) g.DrawEllipse(p,45+i*60-8.5f,276.5f,17,17);
        }
        save=g.Save(); g.TranslateTransform(83,408); if(model.Keys.Contains("LS")) g.RotateTransform(26);
        Line(g,"#354f58",2,0,0,26,-10); Circle(g,30,-11,5.1f,"#667c83"); g.Restore(save);
        float tx=253+model.Gap*1.35f;
        using(var material=new SolidBrush(C(model.Metal?"#778c97":"#ba8b5a")))g.FillRectangle(material,tx,409,10,14);
        Line(g,"#d7e3e5",1.3f,tx+1,420,tx+8,412);
        if(SelectedPort!=null)
        {
            PointF p=model.Ports[SelectedPort];
            using(var pen=new Pen(C("#009484"),2))g.DrawEllipse(pen,p.X-8,p.Y-8,16,16);
        }
    }

    static bool Rail(string id, char initial) { return id.Length>1 && id[0]==initial && Char.IsDigit(id[1]); }
    void DrawWires(Graphics g)
    {
        int index=0;
        foreach(var wire in model.Wires)
        {
            PointF a=model.Ports[wire.A], b=model.Ports[wire.B];
            string color=Rail(wire.A,'M')||Rail(wire.B,'M')?"#364958":
                         Rail(wire.A,'L')||Rail(wire.B,'L')?"#b84640":
                         Rail(wire.A,'I')||Rail(wire.B,'I')?"#27669c":"#985d2c";
            using(var path=new GraphicsPath())
            {
                if(Math.Min(a.Y,b.Y)<200 && Math.Max(a.X,b.X)>300)
                {
                    PointF low=a.Y<b.Y?a:b, high=a.Y<b.Y?b:a;
                    float lane=224+(index%5)*1.8f;
                    path.AddBezier(low,new PointF(low.X,lane),new PointF(low.X+4,lane),new PointF(low.X+16,lane));
                    path.AddLine(low.X+16,lane,high.X-18,lane);
                    path.AddBezier(high.X-18,lane,high.X+4,lane,high.X+9,lane,high.X,high.Y);
                }
                else
                {
                    float bow=Math.Min(38,Math.Abs(a.X-b.X)/4+10)*(index%2==0?-1:1);
                    path.AddBezier(a,new PointF(a.X+bow,a.Y+12),new PointF(b.X+bow,b.Y+18),b);
                }
                using(var halo=new Pen(Color.FromArgb(195,Color.White),3.1f))g.DrawPath(halo,path);
                using(var pen=new Pen(C(color),1.6f))g.DrawPath(pen,path);
            }
            Circle(g,a.X,a.Y,2.4f,color); Circle(g,b.X,b.Y,2.4f,color); index++;
        }
    }

    internal string Hit(PointF p)
    {
        double best=7.6*7.6; string nearest=null;
        foreach(var jack in model.Ports)
        {
            float x=p.X-jack.Value.X,y=p.Y-jack.Value.Y; double d=x*x+y*y;
            if(d<best){best=d;nearest=jack.Key;}
        }
        if(nearest!=null)return "J:"+nearest;
        if(Math.Abs(p.X-612)<28 && Math.Abs(p.Y-82)<24)return "S0";
        for(int i=0;i<2;i++)if(Math.Pow(p.X-(578+i*68),2)+Math.Pow(p.Y-179,2)<33*33)return "P"+(i+1);
        for(int i=0;i<6;i++)if(Math.Pow(p.X-(45+i*60),2)+Math.Pow(p.Y-285,2)<15*15)return Buttons[i];
        if(new RectangleF(62,390,60,35).Contains(p))return "LS";
        if(new RectangleF(197,400,85,32).Contains(p))return "B1";
        return null;
    }

    void ChangedNow() { if(Changed!=null)Changed(); Invalidate(); }
    void Tell(string s) { if(Notice!=null)Notice(s); }
    internal void CancelPort(){SelectedPort=null; Invalidate();}
    internal void PickPort(string port)
    {
        if(model.S0){Tell("Za prespajanje postavi S0 na 0.");return;}
        if(SelectedPort==null){SelectedPort=port;Tell(port+" • Odaberi drugi kraj vodiča.");}
        else if(SelectedPort==port){CancelPort();Tell("Odabir priključnice je poništen.");}
        else
        {
            string first=SelectedPort; bool removed=model.Wires.Exists(w=>w.Matches(first,port));
            model.ChangeWire(first,port);SelectedPort=null;ShowWires=true;
            Tell((removed?"Odspojeno ":"Spojeno ")+first+" – "+port+".");
        }
        ChangedNow();
    }
    internal void SwitchS0()
    {
        if(!CanSwitch){Tell("Pričekaj završetak povezivanja ili odspajanja.");return;}
        if(!model.Main){Tell("Prvo uključi napajanje panela.");return;}
        model.S0=!model.S0; CancelPort(); ChangedNow();
    }

    static double Angle(PointF p,int i){return Math.Atan2(p.X-(578+i*68),179-p.Y)*180/Math.PI;}
    void SetPot(int index,int percent)
    {
        percent=Math.Max(0,Math.Min(100,percent)); if(model.Pots[index]==percent)return;
        model.Pots[index]=percent; ChangedNow();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus(); if(e.Button!=MouseButtons.Left)return;
        PointF p=ToPanel(e.Location);string key=Hit(p);if(key==null)return;
        if(key.StartsWith("J:")){PickPort(key.Substring(2));return;}
        if(key=="S0"){SwitchS0();return;}
        if(key=="P1"||key=="P2")
        {
            int idx=key=="P1"?0:1; double angle=Angle(p,idx);
            if(Math.Abs(angle)>138 || Math.Abs(p.X-(578+idx*68))+Math.Abs(179-p.Y)<4)return;
            dial=idx;lastAngle=unwrappedAngle=angle;Capture=true;SetPot(dial,(int)Math.Round((angle+135)/2.7));return;
        }
        if(key=="B1")model.Gap=model.Gap<=4?12:2;
        else if(key=="SW1"||key=="SW2"){if(!model.Keys.Remove(key))model.Keys.Add(key);}
        else {held=key;model.Keys.Add(key);Capture=true;}
        ChangedNow();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);PointF p=ToPanel(e.Location);
        if(dial>=0 && Capture)
        {
            if(Math.Abs(p.X-(578+dial*68))+Math.Abs(179-p.Y)<4)return;
            double angle=Angle(p,dial);unwrappedAngle+=(angle-lastAngle+540)%360-180;lastAngle=angle;
            SetPot(dial,(int)Math.Round((unwrappedAngle+135)/2.7));return;
        }
        string key=Hit(p);if(key==hover)return;hover=key;Cursor=key==null?Cursors.Default:Cursors.Hand;
        string label=key==null?"":key.StartsWith("J:")?key.Substring(2)+" · odaberi dva kraja vodiča":
            key=="LS"?"LS · drži polugu":key=="B1"?"B1 · približi ili udalji metal":
            key=="P1"||key=="P2"?key+" · zakreni ili ugodi kotačićem miša":key;
        tip.SetToolTip(this,label);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);string key=Hit(ToPanel(e.Location));
        if(key=="P1"||key=="P2"){int n=key=="P1"?0:1;SetPot(n,model.Pots[n]+Math.Sign(e.Delta));}
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);if(e.Button==MouseButtons.Left){Capture=false;ReleaseMouse();}
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);if(!Capture)ReleaseMouse();
    }
    void ReleaseMouse()
    {
        dial=-1;if(held==null)return;string key=held;held=null;
        if(!keyboard.Contains(key))model.Keys.Remove(key);ChangedNow();
    }
    internal void Keyboard(string key,bool down)
    {
        if(down){if(!keyboard.Add(key))return;model.Keys.Add(key);}
        else{if(!keyboard.Remove(key))return;if(held!=key)model.Keys.Remove(key);}
        ChangedNow();
    }
    internal void ReleaseMomentary()
    {
        Capture=false;
        foreach(string key in keyboard)model.Keys.Remove(key);
        keyboard.Clear();ReleaseMouse();ChangedNow();
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing){plate.Dispose();reading.Dispose();tip.Dispose();centered.Dispose();}
        base.Dispose(disposing);
    }
}
