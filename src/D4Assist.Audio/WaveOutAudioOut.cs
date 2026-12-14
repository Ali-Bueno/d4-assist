using System.Runtime.InteropServices;

namespace D4Assist.Audio;

/// <summary>
/// WinMM waveOut* streaming sink: P/Invoke only, no native or NuGet audio library (the D2R radar itself
/// streams through the same Windows mixer, d2r-access src/wave_out.h). Buffers 100 ms ahead on a dedicated
/// background thread so playing a cue never blocks the caller. Retries opening the device every few
/// seconds when none is present instead of failing, mirroring the D2R radar's own reopen loop
/// (d2r-access src/radar_audio.cpp:30, ReopenDelay).
/// </summary>
/// <param name="smooth">Queue the longer run of buffers (AppConfig.SmoothSoundEnabled).</param>
public sealed class WaveOutAudioOut(bool smooth = true) : IAudioOut
{
    /// <summary>Three buffers (40 ms spare) ran dry: 8 gaps in a minute of sound examples (player report and log, 2026-12-13),
    /// each a stall of the audio thread. Five hold 80 ms spare, and every sound starts 40 ms later.</summary>
    public const int ShortBufferCount = 3, SmoothBufferCount = 5;

    private int BufferCount { get; } = smooth ? SmoothBufferCount : ShortBufferCount;
    private const int BufferMs = 20;
    private static readonly TimeSpan ReopenDelay = TimeSpan.FromSeconds(2); // d2r-access radar_audio.cpp:30
    // A 20 ms buffer still playing after this long means the device stopped taking sound (a removed or hung output).
    private static readonly long StallTimeoutMs = (long)TimeSpan.FromSeconds(2).TotalMilliseconds;
    private static readonly int HeaderFlagsOffset = Marshal.OffsetOf<NativeWaveOut.WaveHdr>(nameof(NativeWaveOut.WaveHdr.dwFlags)).ToInt32();

    private readonly int _frameCount = AudioFormat.SampleRate * BufferMs / 1000;
    private readonly AutoResetEvent _bufferDone = new(false);
    private Thread? _thread;
    private volatile bool _running;
    private AudioRenderCallback? _render;
    private bool _disposed;
    private bool _renderFailureReported;
    private bool _deviceMissingReported;
    private long _underruns;

    /// <summary>How often the device had played every buffer before the next was written: a gap in the sound (diagnostics).</summary>
    public long Underruns => Interlocked.Read(ref _underruns);

    public void Start(AudioRenderCallback render)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_thread != null) return;
        _render = render;
        _running = true;
        // Above the scans and pollers of the same process, which otherwise delay it past the queued sound.
        _thread = new Thread(RunLoop) { IsBackground = true, Name = "D4Assist.Audio.WaveOut", Priority = ThreadPriority.Highest };
        _thread.Start();
    }

    public void Stop() => StopThread();

    /// <summary>True when the audio thread has ended (or never ran).</summary>
    private bool StopThread()
    {
        _running = false;
        _bufferDone.Set();
        bool ended = _thread?.Join(TimeSpan.FromSeconds(2)) ?? true;
        _thread = null;
        return ended;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        // A thread still inside a driver call goes on to wait on the event (and the device signals it): disposing it then
        // would throw on that thread and end the process at exit. The process exit frees it instead.
        if (StopThread()) _bufferDone.Dispose();
    }

    /// <summary>Fills <paramref name="samples"/> through <paramref name="render"/>, or with silence when it throws: on the
    /// audio thread an exception would end the process. Public so tests can drive it without a sound device.</summary>
    /// <returns>What the render threw, or null when it filled the buffer.</returns>
    public static Exception? RenderOrSilence(AudioRenderCallback? render, short[] samples, int frameCount)
    {
        try
        {
            render?.Invoke(samples, frameCount);
            return null;
        }
        catch (Exception e)
        {
            Array.Clear(samples);
            return e;
        }
    }

    private void RunLoop()
    {
        // The Windows scheduler's class for audio threads; without it (no service, an old system) the thread priority alone stands.
        IntPtr mmcss = IntPtr.Zero;
        try { mmcss = NativeWaveOut.AvSetMmThreadCharacteristics("Pro Audio", out _); }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
        try { RunDevices(); }
        finally
        {
            if (mmcss != IntPtr.Zero) NativeWaveOut.AvRevertMmThreadCharacteristics(mmcss);
        }
    }

    private void RunDevices()
    {
        var buffers = new short[BufferCount][];
        var pins = new GCHandle[BufferCount];
        for (int i = 0; i < BufferCount; i++)
        {
            buffers[i] = new short[_frameCount * AudioFormat.Channels];
            pins[i] = GCHandle.Alloc(buffers[i], GCHandleType.Pinned);
        }
        var headers = new NativeWaveOut.WaveHdr[BufferCount];
        var headersHandle = GCHandle.Alloc(headers, GCHandleType.Pinned);
        IntPtr headersBase = headersHandle.AddrOfPinnedObject();
        int headerSize = Marshal.SizeOf<NativeWaveOut.WaveHdr>();

        try
        {
            while (_running)
            {
                IntPtr device = OpenDevice();
                if (device == IntPtr.Zero)
                {
                    if (!_deviceMissingReported) Console.Error.WriteLine($"Audio: no sound device opens; retrying every {ReopenDelay.TotalSeconds:0} s.");
                    _deviceMissingReported = true;
                    _bufferDone.WaitOne(ReopenDelay); // no device present: retry later, stay silent meanwhile
                    continue;
                }
                if (_deviceMissingReported) Console.WriteLine("Audio: sound device open again.");
                _deviceMissingReported = false;

                if (PlayUntilStoppedOrFailed(device, headers, headersBase, headerSize, buffers, pins) is { } failure)
                {
                    Console.Error.WriteLine($"Audio: {failure}; reopening the sound device.");
                    _deviceMissingReported = true; // the next open says it's back
                }

                NativeWaveOut.waveOutReset(device);
                for (int i = 0; i < BufferCount; i++)
                    NativeWaveOut.waveOutUnprepareHeader(device, HeaderPtr(headersBase, headerSize, i), (uint)headerSize);
                NativeWaveOut.waveOutClose(device);
            }
        }
        finally
        {
            headersHandle.Free();
            foreach (var pin in pins) pin.Free();
        }
    }

    /// <returns>Why the device was given up, or null when Stop() was asked.</returns>
    private string? PlayUntilStoppedOrFailed(IntPtr device, NativeWaveOut.WaveHdr[] headers, IntPtr headersBase,
        int headerSize, short[][] buffers, GCHandle[] pins)
    {
        for (int i = 0; i < BufferCount; i++)
        {
            headers[i].lpData = pins[i].AddrOfPinnedObject();
            headers[i].dwBufferLength = (uint)(buffers[i].Length * sizeof(short));
            NativeWaveOut.waveOutPrepareHeader(device, HeaderPtr(headersBase, headerSize, i), (uint)headerSize);
        }

        var written = new bool[BufferCount];
        int next = 0;
        while (_running)
        {
            IntPtr headerPtr = HeaderPtr(headersBase, headerSize, next);
            if (written[next])
            {
                var wait = WaitForBufferDone(headerPtr);
                if (wait == BufferWait.Stopped) return null;
                if (wait == BufferWait.Stalled) return "the sound device stopped playing";
                bool dry = true;
                for (int other = 0; other < BufferCount && dry; other++)
                    dry = other == next || !written[other]
                        || (unchecked((uint)Marshal.ReadInt32(HeaderPtr(headersBase, headerSize, other), HeaderFlagsOffset)) & NativeWaveOut.WhdrDone) != 0;
                if (dry) Interlocked.Increment(ref _underruns);
            }

            if (RenderOrSilence(_render, buffers[next], _frameCount) is { } failure && !_renderFailureReported)
            {
                _renderFailureReported = true;
                Console.Error.WriteLine($"Audio: mixing a buffer failed; it plays as silence and the sound goes on. {failure}");
            }
            int error = NativeWaveOut.waveOutWrite(device, headerPtr, (uint)headerSize);
            if (error != 0) return $"the sound device refused a buffer (MMRESULT {error})";
            written[next] = true;
            next = (next + 1) % BufferCount;
        }
        return null;
    }

    private enum BufferWait { Done, Stopped, Stalled }

    /// <summary>Polls a header's WHDR_DONE flag, sleeping between checks — the same wait shape as the
    /// D2R radar's own buffer wait (d2r-access src/wave_out.h, Await), generalized to a reusable ring of
    /// buffers instead of one fire-and-forget cue.</summary>
    private BufferWait WaitForBufferDone(IntPtr headerPtr)
    {
        long giveUpAt = Environment.TickCount64 + StallTimeoutMs;
        while (_running)
        {
            uint flags = unchecked((uint)Marshal.ReadInt32(headerPtr, HeaderFlagsOffset));
            if ((flags & NativeWaveOut.WhdrDone) != 0) return BufferWait.Done;
            if (Environment.TickCount64 > giveUpAt) return BufferWait.Stalled;
            _bufferDone.WaitOne(BufferMs);
        }
        return BufferWait.Stopped;
    }

    private static IntPtr HeaderPtr(IntPtr baseAddr, int headerSize, int index) => IntPtr.Add(baseAddr, index * headerSize);

    private IntPtr OpenDevice()
    {
        var format = new NativeWaveOut.WaveFormatEx
        {
            wFormatTag = NativeWaveOut.WaveFormatPcm,
            nChannels = (ushort)AudioFormat.Channels,
            nSamplesPerSec = (uint)AudioFormat.SampleRate,
            nBlockAlign = (ushort)(AudioFormat.Channels * sizeof(short)),
            nAvgBytesPerSec = (uint)(AudioFormat.SampleRate * AudioFormat.Channels * sizeof(short)),
            wBitsPerSample = sizeof(short) * 8,
        };
        int result = NativeWaveOut.waveOutOpen(out IntPtr device, NativeWaveOut.WaveMapper, ref format,
            _bufferDone.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, NativeWaveOut.CallbackEvent);
        return result == 0 ? device : IntPtr.Zero; // no device present: degrade to silence, never throw
    }
}
