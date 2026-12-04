using System;
using System.Collections.Generic;
using System.Threading;

// One worker owns the Siemens interface from attach through release. Only this
// worker accesses it, including when the window closes during a pending call.
internal sealed class PanelSession
{
    readonly Func<Plc> attach;
    readonly bool analog;
    readonly Action<PlcSample> status;
    readonly Action<string> ended;
    readonly object gate = new object();
    readonly ManualResetEvent stopping = new ManualResetEvent(false);
    readonly LinkedList<Frame> pending = new LinkedList<Frame>();
    Frame current = Frame.Zero;
    bool closed;

    internal PanelSession(Func<Plc> attach, bool analog, Action<PlcSample> status, Action<string> ended)
    {
        this.attach = attach; this.analog = analog; this.status = status; this.ended = ended;
    }

    internal void Start() { new Thread(Run) { Name = "PLC-700 R5 · Siemens API" }.Start(); }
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
        Plc plc = null;
        string error = null;
        try
        {
            plc = attach();
            if (analog) plc.ConfigureAnalog();
            do
            {
                if (stopping.WaitOne(0)) break;
                Frame frame = Next();
                var sample = analog ? plc.ExchangeAnalog(frame.Bits, frame.A, frame.B, frame.Enabled)
                                    : plc.Exchange(frame.Bits);
                if (sample.outputBits == null)
                    lock (gate) { pending.Clear(); current = Frame.Zero; }
                status(sample);
            } while (!stopping.WaitOne(65));
        }
        catch (Exception ex) { error = ex.GetBaseException().Message; }
        finally
        {
            try { if (plc != null) plc.Dispose(); }
            catch (Exception ex) { error = (error == null ? "" : error + " ") + "Otpuštanje ulaza: " + ex.GetBaseException().Message; }
            lock (gate) { closed = true; stopping.Close(); }
            ended(error);
        }
    }
}
