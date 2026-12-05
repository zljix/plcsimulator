using System;
using System.Collections.Generic;
using System.Threading;

// One worker handles ordered input frames and releases the connection on close.
internal sealed class PanelSession
{
    readonly Func<BasicLink> attach;
    readonly Action<PanelReading> status;
    readonly Action<string> ended;
    readonly object gate = new object();
    readonly ManualResetEvent stopping = new ManualResetEvent(false);
    readonly LinkedList<Frame> pending = new LinkedList<Frame>();
    Frame current = Frame.Zero;
    bool closed;

    internal PanelSession(Func<BasicLink> attach, Action<PanelReading> status, Action<string> ended)
    {
        this.attach = attach; this.status = status; this.ended = ended;
    }

    internal void Start() { new Thread(Run) { Name = "PLC-700 R5 · PLCSIM V14" }.Start(); }
    internal void Stop() { lock (gate) if (!closed) stopping.Set(); }

    internal void SetFrame(Frame value)
    {
        lock (gate)
        {
            if (closed) return;
            // Cut the working supply immediately, even if a key was pressed several times.
            if (!value.Enabled) pending.Clear();
            if (current.SameDigital(value) && current.A == value.A && current.B == value.B) return;
            if (pending.Last != null && pending.Last.Value.SameDigital(value))
                pending.Last.Value = value;
            else
                pending.AddLast(value);
            current = value;
        }
    }

    Frame Next()
    {
        lock (gate)
        {
            if (pending.Count == 0) return current;
            var value = pending.First.Value; pending.RemoveFirst(); return value;
        }
    }

    void Run()
    {
        BasicLink plc = null;
        string error = null;
        try
        {
            plc = attach();
            do
            {
                if (stopping.WaitOne(0)) break;
                Frame frame = Next();
                var sample = plc.Exchange(frame, stopping);
                if (sample == null) break;
                status(sample);
            } while (!stopping.WaitOne(65));
        }
        catch (Exception ex) { error = "Provjeri NetToPLCsim, PUT/GET i DB100. " + ex.GetBaseException().Message; }
        finally
        {
            try { if (plc != null) plc.Dispose(); }
            catch (Exception ex) { if (error == null) error = "Ulazi nisu otpušteni preko veze. " + ex.GetBaseException().Message; }
            lock (gate) { closed = true; stopping.Close(); }
            ended(error);
        }
    }
}
