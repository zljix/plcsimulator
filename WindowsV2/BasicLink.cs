using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using S7.Net;

// Standard-access DB100 is the only S7 area the panel reads or writes.
// The PLC acknowledges an input frame at the end of OB1, after the student's networks.
internal sealed class BasicLink : IDisposable
{
    const int Block = 100;
    const int IoTimeout = 1500;
    readonly Plc client;
    ushort lastWritten, lastAcknowledged;
    bool ownsFrame;

    BasicLink(Plc client) { this.client = client; }

    internal static BasicLink Open(string host, int port)
    {
        IPAddress address;
        if (!IPAddress.TryParse(host, out address) || address.AddressFamily != AddressFamily.InterNetwork
            || address.ToString() != host)
            throw new ArgumentException("Upiši IPv4 adresu mosta NetToPLCsim, primjerice 127.0.0.1.");
        var client = new Plc(CpuType.S71200, address.ToString(), port, 0, 1);
        client.ReadTimeout = IoTimeout;
        client.WriteTimeout = IoTimeout;
        bool lateOpen = false;
        try
        {
            // Framework TCP connect does not always honour cancellation. Release any
            // late result without delaying the window, and bound a stalled handshake.
            using (var limit = new CancellationTokenSource(3000))
            {
                Task opening = client.OpenAsync(limit.Token);
                if (Task.WhenAny(opening, Task.Delay(3000)).GetAwaiter().GetResult() != opening)
                {
                    lateOpen = true;
                    limit.Cancel();
                    if (client.IsConnected) client.Close();
                    opening.ContinueWith(t =>
                    {
                        if (t.IsFaulted) t.Exception.Handle(e => true);
                        client.Close();
                    }, TaskScheduler.Default);
                    throw new TimeoutException("Most ne odgovara. Provjeri njegovu mrežnu adresu i port 102.");
                }
                opening.GetAwaiter().GetResult();
            }
            var link = new BasicLink(client);
            byte[] initial = link.ReadStatus();
            link.lastWritten = Word(initial, 4);
            link.lastAcknowledged = Word(initial, 12);
            Thread.Sleep(260);
            if (Word(link.ReadStatus(), 4) != link.lastWritten)
                throw new InvalidOperationException("Drugi panel već šalje podatke. Odspoji ga prije povezivanja.");
            return link;
        }
        catch
        {
            if (!lateOpen) client.Close();
            throw;
        }
    }

    static ushort Word(byte[] record, int start)
    {
        return (ushort)((record[start] << 8) | record[start + 1]);
    }

    byte[] ReadStatus()
    {
        byte[] record = client.ReadBytes(DataType.DataBlock, Block, 0, 16);
        if (record.Length != 16 || record[0] != 'R' || record[1] != '5' || record[2] != 'B' || record[3] != '1')
            throw new System.IO.InvalidDataException("DB100 nema oznaku R5B1. Provjeri broj bloka i učitaj priloženi izvor R5_V14.scl.");
        return record;
    }

    void WriteFrame(Frame frame)
    {
        // Skip a stale echo, including when a counter wraps or when reconnecting after STOP.
        ushort next = ownsFrame ? lastWritten : BitConverter.ToUInt16(Guid.NewGuid().ToByteArray(),0);
        do { next = unchecked((ushort)(next + 1)); }
        while (next == 0 || next == lastWritten || next == lastAcknowledged);
        byte[] command = { (byte)(next >> 8), (byte)next, frame.Bits, (byte)(frame.Enabled ? 1 : 0),
            (byte)(frame.A >> 8), (byte)frame.A, (byte)(frame.B >> 8), (byte)frame.B };
        client.WriteBytes(DataType.DataBlock, Block, 4, command);
        lastWritten = next;
        ownsFrame = true;
    }

    internal PanelReading Exchange(Frame frame, WaitHandle stop)
    {
        if (Word(ReadStatus(), 4) != lastWritten)
        {
            ownsFrame = false;
            throw new IOException("Podaci DB100 promijenili su se izvan ove veze. Provjeri virtualnu CPU i druge panele.");
        }
        WriteFrame(frame);
        var clock = Stopwatch.StartNew();
        do
        {
            byte[] record = ReadStatus();
            if (Word(record, 4) != lastWritten)
            {
                ownsFrame = false;
                throw new IOException("Drugi klijent promijenio je podatke panela u DB100.");
            }
            lastAcknowledged = Word(record, 12);
            if (lastAcknowledged == lastWritten)
                return new PanelReading(record[14], record[15]);
            if (stop.WaitOne(20)) return null;
        } while (clock.ElapsedMilliseconds < IoTimeout);
        throw new TimeoutException("OB1 nije potvrdio ulaze. Provjeri RUN te pozive R5_Ulazi na početku i R5_Izlazi na kraju OB1.");
    }

    public void Dispose()
    {
        try
        {
            // Do not clear someone else's DB or release a frame we did not send.
            if (ownsFrame && Word(ReadStatus(), 4) == lastWritten)
                WriteFrame(Frame.Zero);
        }
        finally { client.Close(); }
    }
}

internal sealed class PanelReading
{
    internal readonly int Inputs, Outputs;
    internal PanelReading(int inputs, int outputs) { Inputs = inputs; Outputs = outputs & 15; }
}
