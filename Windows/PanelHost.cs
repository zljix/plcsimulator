using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("PLC panel · S7-1200 CPU 1214C")]
[assembly: AssemblyDescription("Nastavni panel za lokalni LAD/FBD i ručnu SIM tablicu V14")]

internal sealed class AnalogRequest
{
    public string bits {get;set;}
    public int? ai0 {get;set;}
    public int? ai1 {get;set;}
    public bool? aiEnable {get;set;}
}
internal sealed class PanelHost : ApplicationContext
{
    readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
    readonly string path = "/" + Guid.NewGuid().ToString("N") + "/";
    readonly string origin;
    readonly byte[] page;
    readonly NotifyIcon tray;
    readonly System.Windows.Forms.Timer upkeep;
    readonly object sync = new object();
    readonly EventWaitHandle activate;
    readonly AppSession session;
    readonly Queue<PanelLaunch> requested = new Queue<PanelLaunch>();
    readonly Dictionary<Guid,DateTime> accepted = new Dictionary<Guid,DateTime>();
    sealed class Launch { internal PanelLaunch Request; internal DateTime Seen; internal bool Forwarded; }
    readonly Dictionary<string,Launch> documents = new Dictionary<string,Launch>();
    readonly Dictionary<string,string> viewerDocuments = new Dictionary<string,string>();
    readonly Dictionary<string,DateTime> viewers = new Dictionary<string,DateTime>();
    readonly Dictionary<string,int> viewRevisions = new Dictionary<string,int>();
    DateTime closeAfter = DateTime.UtcNow.AddMinutes(3), lastIO;
    volatile bool stopping;
    Plc plc;
    WorksPair works;
    string owner;

    public PanelHost(EventWaitHandle notification, AppSession appSession, IList<PanelLaunch> initial)
    {
        activate = notification;
        session = appSession;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PanelHTML"))
        using (var reader = new StreamReader(stream, Encoding.UTF8))
            page = Encoding.UTF8.GetBytes(reader.ReadToEnd().Replace("const WINDOWS_HOST = false; /* host-switch */",
                                                                       "const WINDOWS_HOST = true; /* host-switch */")
                .Replace("const CLASSROOM_ONLY = false;", appSession==null?"const CLASSROOM_ONLY = true;":"const CLASSROOM_ONLY = false;"));
        listener.Start(12);
        origin = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
        var menu = new ContextMenuStrip();
        menu.Items.Add(appSession==null?"Otvori provjeru":"Otvori panel", null, delegate { OpenWindow(); });
        menu.Items.Add("Zatvori aplikaciju", null, delegate { ExitThread(); });
        tray = new NotifyIcon {Icon=SystemIcons.Application, Text="PLC panel · S7-1200 CPU 1214C", ContextMenuStrip=menu, Visible=true};
        tray.DoubleClick += delegate { OpenWindow(); };
        var thread = new Thread(Listen) { IsBackground=true }; thread.Start();
        if(session!=null) session.Publish(((IPEndPoint)listener.LocalEndpoint).Port);
        upkeep = new System.Windows.Forms.Timer { Interval=2000 };
        upkeep.Tick += delegate { Housekeeping(); }; upkeep.Start();
        if (initial.Count == 0) OpenWindow();
        else foreach (var doc in initial) OpenWindow(doc);
    }

    void OpenWindow(PanelLaunch request=null,bool forwarded=false)
    {
        string url = origin + path;
        lock (sync)
        {
            closeAfter=DateTime.UtcNow.AddMinutes(4);
            bool classroom=session==null;
            if (classroom) url+="#provjera";
            if (request!=null && (request.Document!=null || request.OpenError!=null))
            {
                var token=Guid.NewGuid().ToString("N");
                documents.Add(token,new Launch {Request=request,Seen=DateTime.UtcNow,Forwarded=forwarded});
                url += (classroom?"&lad=":"#lad=") + token;
            }
        }
        foreach (var slot in new []{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles,
                                    Environment.SpecialFolder.LocalApplicationData})
        {
            var edge = Path.Combine(Environment.GetFolderPath(slot), @"Microsoft\Edge\Application\msedge.exe");
            if (File.Exists(edge))
            {
                try { Process.Start(new ProcessStartInfo(edge,"--app=" + url) {UseShellExecute=false}); return; }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }
        Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
    }

    void Listen()
    {
        while (!stopping)
        {
            try
            {
                var client = listener.AcceptTcpClient();
                ThreadPool.QueueUserWorkItem(delegate(object value) { Serve((TcpClient)value); },client);
            }
            catch (SocketException) { if (stopping) return; }
            catch (ObjectDisposedException) { return; }
        }
    }

    static string ReadHeaders(Stream s)
    {
        byte[] bytes = new byte[8192];
        for (int n=0; n<bytes.Length; ++n)
        {
            int c=s.ReadByte(); if(c<0) throw new EndOfStreamException();
            bytes[n]=(byte)c;
            if(n>=3 && bytes[n-3]==13 && bytes[n-2]==10 && bytes[n-1]==13 && c==10)
                return Encoding.ASCII.GetString(bytes,0,n-3);
        }
        throw new InvalidDataException("Predugo HTTP zaglavlje.");
    }

    static void Reply(Stream s, string status, string mime, byte[] data)
    {
        string headers = "HTTP/1.1 "+status+"\r\nContent-Type: "+mime+"; charset=utf-8\r\nContent-Length: "+
                          data.Length.ToString(CultureInfo.InvariantCulture)+"\r\nCache-Control: no-store\r\n"+
                          "X-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\n"+
                          "Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'; form-action 'none'; base-uri 'none'\r\n"+
                          "Connection: close\r\n\r\n";
        byte[] head = Encoding.ASCII.GetBytes(headers); s.Write(head,0,head.Length); s.Write(data,0,data.Length);
    }

    static int BodyLength(Dictionary<string,string> headers,int limit)
    {
        string value;int n;
        if(headers.ContainsKey("Transfer-Encoding") || !headers.TryGetValue("Content-Length",out value) ||
           !Int32.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out n) || n<0 || n>limit)return -1;
        return n;
    }

    static byte[] ReadBody(Stream stream,int length)
    {
        var data=new byte[length];
        for(int offset=0;offset<data.Length;)
        {
            int n=stream.Read(data,offset,data.Length-offset);
            if(n<=0)throw new EndOfStreamException();
            offset+=n;
        }
        return data;
    }

    void ReceiveLaunch(Stream stream,Dictionary<string,string> headers)
    {
        string id, filename;Guid key;
        if(headers.ContainsKey("Origin") || !headers.TryGetValue("X-PLC-Launcher",out id) || !Guid.TryParseExact(id,"N",out key))
        { Reply(stream,"403 Forbidden","text/plain",new byte[0]);return; }
        int n=BodyLength(headers,LadDocument.Limit);
        bool hasFile=headers.TryGetValue("X-PLC-Filename",out filename);
        if(n<0 || (!hasFile && n!=0) || (hasFile && filename.Length>1400))
        { Reply(stream,"400 Bad Request","text/plain",new byte[0]);return; }
        LadDocument doc=null;
        if(hasFile)
        {
            try { doc=new LadDocument(LadDocument.Utf8.GetString(Convert.FromBase64String(filename)),ReadBody(stream,n)); }
            catch(FormatException) {Reply(stream,"400 Bad Request","text/plain",new byte[0]);return;}
            catch(InvalidDataException) {Reply(stream,"400 Bad Request","text/plain",new byte[0]);return;}
        }
        lock(sync)
        {
            if(stopping) {Reply(stream,"503 Service Unavailable","text/plain",new byte[0]);return;}
            if(!accepted.ContainsKey(key))
            {
                accepted.Add(key,DateTime.UtcNow);
                requested.Enqueue(new PanelLaunch(doc));
            }
        }
        Reply(stream,"204 No Content","text/plain",new byte[0]);
    }

    void Serve(TcpClient client)
    {
        using (client)
        {
            client.ReceiveTimeout=2500; client.SendTimeout=2500;
            try
            {
                using (var s=client.GetStream())
                {
                    var lines=ReadHeaders(s).Split(new[]{"\r\n"},StringSplitOptions.None);
                    var request=lines[0].Split(' ');
                    var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                    for(int n=1;n<lines.Length;n++)
                    {
                        int k=lines[n].IndexOf(':');
                        if(k<1) throw new InvalidDataException();
                        headers.Add(lines[n].Substring(0,k),lines[n].Substring(k+1).Trim());
                    }
                    string host, source, marker, viewer;
                    if(request.Length!=3 || !headers.TryGetValue("Host",out host) || "http://"+host!=origin)
                    { Reply(s,"400 Bad Request","text/plain",new byte[0]); return; }
                    if(request[0]=="GET" && request[1]==path) { Reply(s,"200 OK","text/html",page); return; }
                    if(session!=null && request[0]=="POST" && request[1]=="/open/"+session.Key)
                    { ReceiveLaunch(s,headers);return; }
                    if(request[0]!="POST" || !request[1].StartsWith(path+"api/",StringComparison.Ordinal)
                       || !headers.TryGetValue("Origin",out source) || source!=origin
                       || !headers.TryGetValue("X-Panel-Request",out marker) || marker!="1"
                       || !headers.TryGetValue("X-Panel-Client",out viewer) || !IsClient(viewer))
                    { Reply(s,"403 Forbidden","text/plain",new byte[0]); return; }
                    int count=BodyLength(headers,512);
                    if(count<0)
                    { Reply(s,"400 Bad Request","text/plain",new byte[0]); return; }
                    var data=ReadBody(s,count);
                    object result;
                    try { result=Handle(request[1].Substring((path+"api/").Length),viewer,Encoding.UTF8.GetString(data)); }
                    catch (Exception error) { result=new {ok=false,message=error.GetBaseException().Message}; }
                    string json = new JavaScriptSerializer { MaxJsonLength=ClassroomPackage.MaximumJsonLength }.Serialize(result);
                    Reply(s,"200 OK","application/json",Encoding.UTF8.GetBytes(json));
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ArgumentException) { }
            catch (ObjectDisposedException) { }
        }
    }

    static bool IsClient(string text) { Guid parsed; return Guid.TryParseExact(text,"D",out parsed); }

    void Release()
    {
        var old=plc; var pair=works; plc=null; works=null; owner=null;
        try { if(old!=null) old.Dispose(); }
        finally { if(pair!=null) pair.Dispose(); }
    }

    DateTime TrackViewer(string viewer)
    {
        if(stopping) throw new InvalidOperationException("Aplikacija se zatvara.");
        var now=DateTime.UtcNow;
        viewers[viewer]=now; closeAfter=now.AddMinutes(4);
        string token; Launch launch;
        if(viewerDocuments.TryGetValue(viewer,out token) && documents.TryGetValue(token,out launch)) launch.Seen=now;
        return now;
    }

    object Handle(string command,string viewer,string body)
    {
        if(session==null && command!="classroom" && command!="ping" && command!="open-lad" && command!="depart")
            throw new InvalidOperationException("Ovaj prozor izvodi lokalnu provjeru računala.");
        if(command=="classroom")
        {
            lock(sync) TrackViewer(viewer);
            return ClassroomPackage.Read();
        }
        if(command=="station" || command=="connect" || command=="connect-ai" || command=="connect-works") throw new InvalidOperationException("Profil TIA V14 koristi standardni PLCSIM i ručnu SIM tablicu; Advanced API nije dostupan.");
        if(command=="station")
        {
            lock(sync) TrackViewer(viewer);
            // Discovery may wait for Runtime Manager. Keep existing panel exchanges available.
            var report=StationReport.Discover(body);
            lock(sync)
            {
                if(stopping) throw new InvalidOperationException("Aplikacija se zatvara.");
                report.ReadCpu(plc);
            }
            return report;
        }
        lock(sync)
        {
            var now=TrackViewer(viewer);
            if(command=="ping")return new {ok=true};
            if(command=="panel-view")
            {
                if(body.Length>0)
                {
                    string[] parts=body.Split(' ');
                    int revision, previous;
                    if(parts.Length!=2 || (parts[1]!="1" && parts[1]!="0") ||
                       !Int32.TryParse(parts[0],NumberStyles.None,CultureInfo.InvariantCulture,out revision) || revision<1)
                        throw new ArgumentException("Neispravan odabir prikaza.");
                    if(!viewRevisions.TryGetValue(viewer,out previous) || revision>previous)
                    {
                        session.SetExpandedView(parts[1]=="1");
                        viewRevisions[viewer]=revision;
                    }
                }
                return new {ok=true,expanded=session.ExpandedView};
            }
            if(command=="open-lad")
            {
                Launch launch;
                if(!documents.TryGetValue(body,out launch))
                    throw new InvalidOperationException("Datoteka više nije otvorena. Ponovno je povuci na PLCpanel.exe.");
                launch.Seen=now; viewerDocuments[viewer]=body;
                if(launch.Request.OpenError!=null) throw new IOException(launch.Request.OpenError);
                var doc=launch.Request.Document;
                return new {ok=true,filename=doc.Name,source=doc.Source,forwarded=launch.Forwarded};
            }
            if(command=="depart")
            {
                viewers.Remove(viewer);viewerDocuments.Remove(viewer);viewRevisions.Remove(viewer); if(viewers.Count==0)closeAfter=now.AddSeconds(12);
                if(owner==viewer)Release(); return new {ok=true};
            }
            if(command=="connect" || command=="connect-works" || command=="connect-ai")
            {
                if((plc!=null || works!=null) && owner!=viewer)throw new InvalidOperationException("Instancu već koristi drugi otvoreni prozor panela.");
                Release(); owner=viewer;
                try
                {
                    object sample;
                    if(command=="connect-works"){works=WorksPair.Attach(body);sample=works.Tick(true);}
                    else {plc=Plc.Attach(body);if(command=="connect-ai")plc.ConfigureAnalog();sample=plc.ReadInitialState();}
                    lastIO=DateTime.UtcNow;return sample;
                }
                catch { try {Release();} catch {} throw; }
            }
            if(owner!=viewer || (plc==null && works==null))
            {
                if(command=="disconnect")return new {ok=true};
                throw new InvalidOperationException("Nema aktivne veze s lokalnom instancom.");
            }
            if(command=="disconnect"){Release();return new {ok=true};}
            if(works!=null)
            {
                if(command!="works-tick" || (body!="1" && body!="0"))throw new ArgumentException("Odabran je pokus s dvjema CPU.");
                try { var sample=works.Tick(body=="1");lastIO=DateTime.UtcNow;return sample; }
                catch { try {Release();} catch {} throw; }
            }
            if(command=="identity")return plc.Describe();
            if(command=="tick-ai")
            {
                try {
                    var q=new JavaScriptSerializer().Deserialize<AnalogRequest>(body);
                    if(q==null || !q.ai0.HasValue || !q.ai1.HasValue || !q.aiEnable.HasValue)
                        throw new ArgumentException("Nedostaju AI podaci.");
                    var sample=plc.ExchangeAnalog(q.bits,q.ai0.Value,q.ai1.Value,q.aiEnable.Value);
                    lastIO=DateTime.UtcNow;return sample;
                } catch { try {Release();} catch {} throw; }
            }
            bool timed=command=="timed-tick";
            bool observe=command=="observe";
            if(command!="tick" && !timed && !observe)throw new ArgumentException("Nepoznata naredba.");
            try { var sample=observe?plc.ReadInitialState(true):plc.Exchange(body,timed);lastIO=DateTime.UtcNow;return sample; }
            catch { try {Release();} catch {} throw; }
        }
    }

    void Housekeeping()
    {
        if(activate!=null && activate.WaitOne(0)) OpenWindow();
        PanelLaunch[] pending;
        lock (sync) { pending=requested.ToArray(); requested.Clear(); }
        foreach (var doc in pending) OpenWindow(doc,true);
        bool end;
        lock(sync)
        {
            var now=DateTime.UtcNow;
            if((plc!=null || works!=null) && (now-lastIO).TotalSeconds>12)try {Release();}catch {}
            var expired=new List<string>();
            foreach(var item in viewers)if((now-item.Value).TotalMinutes>4)expired.Add(item.Key);
            foreach(var key in expired) { viewers.Remove(key); viewerDocuments.Remove(key); viewRevisions.Remove(key); }
            expired.Clear();
            foreach(var entry in documents)if((now-entry.Value.Seen).TotalMinutes>5 && !viewerDocuments.ContainsValue(entry.Key))expired.Add(entry.Key);
            foreach(var key in expired)documents.Remove(key);
            var oldRequests=new List<Guid>();
            foreach(var entry in accepted)if((now-entry.Value).TotalMinutes>1)oldRequests.Add(entry.Key);
            foreach(var key in oldRequests)accepted.Remove(key);
            end=viewers.Count==0 && requested.Count==0 && now>closeAfter;
            if(end) stopping=true;
        }
        if(end)ExitThread();
    }

    protected override void ExitThreadCore()
    {
        stopping=true;listener.Stop();upkeep.Stop();upkeep.Dispose();
        lock(sync)try {Release();}catch {}
        tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();base.ExitThreadCore();
    }

    [STAThread] public static void Main(string[] args)
    {
        try
        {
            var files = new List<PanelLaunch>();
            bool classroom=args.Length>0 && String.Equals(args[0],"/provjera",StringComparison.OrdinalIgnoreCase);
            if(classroom)
            {
                if(args.Length>2) throw new ArgumentException("Uz /provjera odaberi najviše jednu LAD datoteku.");
                files.Add(PanelLaunch.ForClassroom(args.Length==2?args[1]:null));
                // Inspect this copy of the package even when another version already owns the normal session.
                Application.EnableVisualStyles();
                Application.Run(new PanelHost(null,null,files));
                return;
            }
            else foreach (var arg in args) files.Add(new PanelLaunch(LadDocument.Open(arg)));
            using (var appSession = new AppSession())
            {
                if(!appSession.IsHost)
                {
                    if(files.Count==0) appSession.Forward(null);
                    else foreach(var doc in files) appSession.Forward(doc.Document);
                    return;
                }
                using (var notification = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PLCPanel1214C_Activate"))
                {
                    bool first;
                    using (var mutex = new Mutex(true, @"Local\PLCPanel1214C_Single", out first))
                    {
                        if (!first)
                        {
                            if(files.Count==0) notification.Set();
                            else throw new IOException("Zatvori ranije izdanje PLC panela preko ikone uz sat pa ponovo otvori datoteku.");
                            return;
                        }
                        try { Application.EnableVisualStyles(); Application.Run(new PanelHost(notification,appSession,files)); }
                        finally { mutex.ReleaseMutex(); }
                    }
                }
            }
        }
        catch(Exception e) {MessageBox.Show(e.GetBaseException().Message,"PLC panel",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
}
