using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Globalization;
using System.Text;
using System.Threading;

internal sealed class LadDocument
{
    internal const int Limit = 96 * 1024;
    internal static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    internal readonly string Name, Source;

    internal LadDocument(string name, byte[] bytes)
    {
        if (String.IsNullOrEmpty(name) || Path.GetFileName(name) != name ||
            !String.Equals(Path.GetExtension(name), ".s7dcl", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Odaberi LAD datoteku s nastavkom .s7dcl.");
        if (bytes.Length > Limit) throw new InvalidDataException("Blok je veći od 96 kB.");
        Name = name;
        try { Source = Utf8.GetString(bytes).TrimStart('\uFEFF'); }
        catch (DecoderFallbackException) { throw new InvalidDataException("Spremi LAD datoteku u kodiranju UTF-8."); }
    }

    internal static LadDocument Open(string filename)
    {
        string full = Path.GetFullPath(filename);
        if (!String.Equals(Path.GetExtension(full), ".s7dcl", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Na PLCpanel.exe povuci datoteku s nastavkom .s7dcl.");
        using (var file = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            if (file.Length > Limit) throw new InvalidDataException("Blok je veći od 96 kB.");
            using (var reader = new BinaryReader(file))
                return new LadDocument(Path.GetFileName(full), reader.ReadBytes((int)file.Length));
        }
    }
}

internal sealed class PanelLaunch
{
    internal readonly LadDocument Document;
    internal readonly string OpenError;

    internal PanelLaunch(LadDocument document=null, string openError=null)
    {
        Document=document; OpenError=openError;
    }

    internal static PanelLaunch ForClassroom(string filename)
    {
        if (filename==null) return new PanelLaunch();
        try { return new PanelLaunch(LadDocument.Open(filename)); }
        catch (Exception error)
        {
            if (!(error is IOException || error is InvalidDataException || error is UnauthorizedAccessException ||
                  error is ArgumentException || error is NotSupportedException)) throw;
            string label=Path.GetFileName(filename);
            return new PanelLaunch(null,"EXE nije mogao otvoriti datoteku "+label+
                ". Provjeri je li dostupna, u kodiranju UTF-8 i manja ili jednaka 96 kB.");
        }
    }
}

// Keep one host per login session. Only the EXE reads this per-user rendezvous file.
// Byte zero is locked for the host's lifetime; other launches read the endpoint after it.
internal sealed class AppSession : IDisposable
{
    readonly FileStream lease;
    readonly string expandedViewFile;
    internal readonly bool IsHost;
    internal readonly string Key = Guid.NewGuid().ToString("N");

    internal AppSession()
    {
        string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PLCPanelG2");
        expandedViewFile = Path.Combine(settings, "r5-expanded");
        string directory;
        using (var process = Process.GetCurrentProcess())
            directory = Path.Combine(settings, process.SessionId.ToString(CultureInfo.InvariantCulture));
        Directory.CreateDirectory(directory);
        lease = new FileStream(Path.Combine(directory, "session"), FileMode.OpenOrCreate,
                               FileAccess.ReadWrite, FileShare.ReadWrite, 1);
        try { lease.Lock(0, 1); IsHost=true; }
        catch (IOException) { return; }
        lease.SetLength(1);
    }

    internal bool ExpandedView { get { return File.Exists(expandedViewFile); } }

    internal void SetExpandedView(bool expanded)
    {
        if (expanded)
        {
            using (File.Open(expandedViewFile, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read)) {}
        }
        else File.Delete(expandedViewFile);
    }

    internal void Publish(int port)
    {
        byte[] record = Encoding.ASCII.GetBytes(port.ToString(CultureInfo.InvariantCulture) + " " + Key);
        lease.Position=1;lease.Write(record,0,record.Length);lease.Flush(true);
    }

    Uri ReadEndpoint()
    {
        var buffer = new byte[64];
        lease.Seek(1,SeekOrigin.Begin);
        int length = lease.Read(buffer,0,buffer.Length);
        string[] fields = Encoding.ASCII.GetString(buffer,0,length).Split(' ');
        int port;Guid key;
        if (fields.Length != 2 || !Int32.TryParse(fields[0],NumberStyles.None,CultureInfo.InvariantCulture,out port) ||
            port<1 || port>65535 || !Guid.TryParseExact(fields[1],"N",out key)) return null;
        return new Uri("http://127.0.0.1:"+port.ToString(CultureInfo.InvariantCulture)+"/open/"+key.ToString("N"));
    }

    internal void Forward(LadDocument document)
    {
        byte[] source = document==null ? new byte[0] : LadDocument.Utf8.GetBytes(document.Source);
        string requestId = Guid.NewGuid().ToString("N");
        var timer = Stopwatch.StartNew();
        while (timer.ElapsedMilliseconds < 7000)
        {
            Uri url = ReadEndpoint();
            if (url!=null)
            {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Proxy=null;request.Method="POST";request.AllowAutoRedirect=false;
                request.KeepAlive=false;request.Timeout=1500;request.ReadWriteTimeout=1500;
                request.ServicePoint.Expect100Continue=false;
                request.Headers["X-PLC-Launcher"]=requestId;
                if (document!=null) request.Headers["X-PLC-Filename"]=Convert.ToBase64String(LadDocument.Utf8.GetBytes(document.Name));
                request.ContentLength=source.Length;
                try
                {
                    if(source.Length>0) using(var stream=request.GetRequestStream()) stream.Write(source,0,source.Length);
                    using(var reply=(HttpWebResponse)request.GetResponse())
                        if(reply.StatusCode==HttpStatusCode.NoContent)return;
                }
                catch(WebException error) { if(error.Response!=null)error.Response.Close(); }
            }
            Thread.Sleep(120);
        }
        throw new IOException("Otvoreni panel nije preuzeo zahtjev. Ponovno pokreni PLC panel i otvori datoteku.");
    }
    public void Dispose()
    {
        try { if(IsHost) { lease.SetLength(1);lease.Flush(); } }
        finally { lease.Dispose(); }
    }
}

