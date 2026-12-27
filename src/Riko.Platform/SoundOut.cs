using System.Runtime.InteropServices;

namespace Riko.Platform;

/// <summary>
/// The way to the speakers: Windows' own simple sound output, always the device you chose in Windows. It has its own
/// thread, so sound never makes the app wait. It only opens the speakers while there is something to hear, and lets them
/// go two seconds later (open speakers keep a PC from going to sleep). Output only: it can't record.
/// </summary>
public sealed class SoundOut : IDisposable
{
    private const int Pieces = 4, PieceMs = 15;
    private static readonly TimeSpan LetGoAfter = TimeSpan.FromSeconds(2), TryAgainAfter = TimeSpan.FromSeconds(3), Stuck = TimeSpan.FromSeconds(2);

    private readonly int _rate;
    private readonly Action<short[]> _fill;
    private readonly Func<bool> _silent;
    private readonly Action _nobodyHears;
    private readonly AutoResetEvent _wake = new(false);
    private readonly AutoResetEvent _pieceDone = new(false);
    private readonly Thread _thread;
    private volatile bool _stop;

    /// <summary>The speakers are open right now.</summary>
    public bool IsOpen { get; private set; }

    /// <param name="fill">Gives the next piece (mono, 16 bit). Called from the sound thread.</param>
    /// <param name="silent">Nothing left to play?</param>
    /// <param name="nobodyHears">There are no speakers, or they were unplugged: forget what is playing.</param>
    public SoundOut(int rate, Action<short[]> fill, Func<bool> silent, Action nobodyHears)
    {
        (_rate, _fill, _silent, _nobodyHears) = (rate, fill, silent, nobodyHears);
        _thread = new Thread(Run) { IsBackground = true, Name = "Riko sound", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    /// <summary>There is something to play. Returns at once.</summary>
    public void Wake()
    {
        if (!_stop) _wake.Set();
    }

    /// <summary>Lets the speakers go and ends the thread.</summary>
    public void Dispose()
    {
        if (_stop) return;
        _stop = true;
        _wake.Set();
        _pieceDone.Set();
        _thread.Join(600);                 // a hanging sound driver must not keep the app from closing
    }

    private void Run()
    {
        var retry = System.Diagnostics.Stopwatch.StartNew();
        bool failed = false;
        while (!_stop)
        {
            _wake.WaitOne();
            if (_stop) return;
            if (_silent()) continue;
            if (failed && retry.Elapsed < TryAgainAfter) { _nobodyHears(); continue; }
            failed = !Session();
            if (failed) { retry.Restart(); _nobodyHears(); }
        }
    }

    /// <summary>Opens the speakers, plays until two silent seconds have passed, and closes them. False: they are gone, or never came.</summary>
    private bool Session()
    {
        var format = new WaveFormat { Tag = 1, Channels = 1, Rate = _rate, BytesPerSecond = _rate * 2, BlockAlign = 2, Bits = 16 };
        _pieceDone.Reset();
        if (waveOutOpen(out IntPtr speakers, WaveMapper, ref format, _pieceDone.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, CallbackEvent) != 0) return false;

        int samples = _rate * PieceMs / 1000, headerSize = Marshal.SizeOf<WaveHeader>(), flagsAt = (int)Marshal.OffsetOf<WaveHeader>(nameof(WaveHeader.Flags));
        var piece = new short[samples];
        var headers = new IntPtr[Pieces];
        bool fine = true;
        IsOpen = true;
        try
        {
            for (int i = 0; i < Pieces; i++)
            {
                headers[i] = Marshal.AllocHGlobal(headerSize + samples * 2);
                var header = new WaveHeader { Data = headers[i] + headerSize, Length = samples * 2 };
                Marshal.StructureToPtr(header, headers[i], false);
                if (waveOutPrepareHeader(speakers, headers[i], headerSize) != 0) fine = false;
            }
            var quiet = System.Diagnostics.Stopwatch.StartNew();
            var waiting = System.Diagnostics.Stopwatch.StartNew();
            bool first = true;
            while (fine && !_stop)
            {
                bool any = false;
                for (int i = 0; i < Pieces && fine; i++)
                {
                    if (!first && (Marshal.ReadInt32(headers[i], flagsAt) & HeaderDone) == 0) continue;
                    any = true;
                    if (!_silent()) quiet.Restart();
                    _fill(piece);
                    Marshal.Copy(piece, 0, headers[i] + headerSize, samples);
                    fine = waveOutWrite(speakers, headers[i], headerSize) == 0;
                }
                first = false;
                if (any) waiting.Restart();
                else if (waiting.Elapsed > Stuck) fine = false;         // unplugged: Windows never gives the pieces back
                if (quiet.Elapsed > LetGoAfter) break;
                _pieceDone.WaitOne(200);
            }
        }
        finally
        {
            waveOutReset(speakers);
            bool free = true;
            foreach (IntPtr header in headers)
                if (header != IntPtr.Zero && waveOutUnprepareHeader(speakers, header, headerSize) == StillPlaying) free = false;
            waveOutClose(speakers);
            // Memory that a broken driver may still use is left alone.
            if (free) foreach (IntPtr header in headers) Marshal.FreeHGlobal(header);
            IsOpen = false;
        }
        return fine;
    }

    // ------------------------------------------------------------------ Windows

    private const int WaveMapper = -1, CallbackEvent = 0x50000, HeaderDone = 1, StillPlaying = 33;

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat
    {
        public short Tag, Channels;
        public int Rate, BytesPerSecond;
        public short BlockAlign, Bits, Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public int Length, Recorded;
        public IntPtr User;
        public int Flags, Loops;
        public IntPtr Next, Reserved;
    }

    [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr speakers, int device, ref WaveFormat format, IntPtr callback, IntPtr instance, int flags);
    [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr speakers, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr speakers, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr speakers, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr speakers);
    [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr speakers);
}
