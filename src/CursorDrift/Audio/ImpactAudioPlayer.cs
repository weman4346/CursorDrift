using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using CursorDrift.Core;
using CursorDrift.Physics;

namespace CursorDrift.Audio;

// Non-blocking WinMM waveOut mixer for procedural impact thumps.
// Sleeps when idle (0% CPU) and silently disables itself if no audio device exists.
internal sealed class ImpactAudioPlayer : IDisposable
{
    private const int ChunkSamples = 882; // 20 ms at 44.1 kHz
    private const int BufferCount = 2;
    private const int MaxVoices = 4;
    private const int MinTriggerIntervalMs = 28;
    private const int MinPortalIntervalMs = 60;
    private const uint WAVE_MAPPER = uint.MaxValue;
    private const uint CALLBACK_EVENT = 0x00050000;
    private const uint WHDR_DONE = 0x00000001;
    private const uint WHDR_PREPARED = 0x00000002;
    private const ushort WAVE_FORMAT_PCM = 1;

    private enum SoundKind
    {
        Impact,
        Portal
    }

    private readonly record struct SoundRequest(SoundKind Kind, float Speed, bool IsWindow);

    private sealed class Voice(short[] samples)
    {
        internal readonly short[] Samples = samples;
        internal int Index;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormatEx
    {
        internal ushort FormatTag;
        internal ushort Channels;
        internal uint SamplesPerSec;
        internal uint AvgBytesPerSec;
        internal ushort BlockAlign;
        internal ushort BitsPerSample;
        internal ushort Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHdr
    {
        internal nint Data;
        internal uint BufferLength;
        internal uint BytesRecorded;
        internal nuint User;
        internal uint Flags;
        internal uint Loops;
        internal nint Next;
        internal nuint Reserved;
    }

    private readonly Channel<SoundRequest> _channel = Channel.CreateBounded<SoundRequest>(
        new BoundedChannelOptions(8)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.DropOldest
        });
    private readonly CancellationTokenSource _cts = new();
    private readonly AutoResetEvent _waveEvent = new(false);
    private readonly Thread _thread;
    private bool _muted;
    private volatile bool _disposed;
    private bool _unavailable;
    private long _lastTriggerTicks;
    private long _lastPortalTicks;

    internal ImpactAudioPlayer()
    {
        _thread = new Thread(AudioLoop) { IsBackground = true, Name = "Impact audio" };
        _thread.Start();
    }

    internal bool Muted
    {
        get => Volatile.Read(ref _muted);
        set => Volatile.Write(ref _muted, value);
    }

    internal void Enqueue(WallImpact hit)
    {
        if (_disposed || _unavailable || Volatile.Read(ref _muted)) return;
        float speed = -Vector2.Dot(hit.Incoming, hit.Inward);
        if (!float.IsFinite(speed) || speed < ImpactSynthesizer.MinImpactSpeed) return;

        long now = Stopwatch.GetTimestamp();
        long prev = Interlocked.Read(ref _lastTriggerTicks);
        double elapsedMs = prev == 0 ? double.MaxValue : Stopwatch.GetElapsedTime(prev, now).TotalMilliseconds;
        if (elapsedMs < MinTriggerIntervalMs) return;
        Interlocked.Exchange(ref _lastTriggerTicks, now);

        _channel.Writer.TryWrite(new SoundRequest(SoundKind.Impact, speed, hit.HasWindowEdge));
    }

    internal void EnqueuePortal(PortalEvent ev)
    {
        if (_disposed || _unavailable || Volatile.Read(ref _muted)) return;
        long now = Stopwatch.GetTimestamp();
        long prev = Interlocked.Read(ref _lastPortalTicks);
        double elapsedMs = prev == 0 ? double.MaxValue : Stopwatch.GetElapsedTime(prev, now).TotalMilliseconds;
        if (elapsedMs < MinPortalIntervalMs) return;
        Interlocked.Exchange(ref _lastPortalTicks, now);

        _channel.Writer.TryWrite(new SoundRequest(SoundKind.Portal, ev.Speed, false));
    }

    private void AudioLoop()
    {
        nint device = 0;
        var buffers = new short[BufferCount][];
        var dataPins = new GCHandle[BufferCount];
        var headers = new WaveHdr[BufferCount];
        GCHandle headersPin = default;
        var voices = new List<Voice>(MaxVoices);
        var waitHandles = new WaitHandle[] { _waveEvent, _cts.Token.WaitHandle };

        try
        {
            var token = _cts.Token;
            while (!token.IsCancellationRequested)
            {
                if (voices.Count == 0 && !BuffersInFlight(headers, device))
                {
                    if (!_channel.Reader.WaitToReadAsync(token).AsTask().GetAwaiter().GetResult())
                        break;
                }

                while (_channel.Reader.TryRead(out var req))
                {
                    if (Volatile.Read(ref _muted) || _unavailable) continue;
                    if (device == 0 && !TryOpenDevice(out device, buffers, dataPins, headers, out headersPin))
                    {
                        _unavailable = true;
                        break;
                    }

                    short[] pcm = req.Kind == SoundKind.Portal
                        ? ImpactSynthesizer.SynthesizePortalPcm(req.Speed)
                        : ImpactSynthesizer.SynthesizePcm(req.Speed, req.IsWindow);
                    if (pcm.Length == 0) continue;
                    if (voices.Count >= MaxVoices) voices.RemoveAt(0);
                    voices.Add(new Voice(pcm));
                }

                if (device == 0 || _unavailable) continue;

                bool submitted = false;
                uint hdrSize = (uint)Marshal.SizeOf<WaveHdr>();
                for (int i = 0; i < BufferCount && voices.Count > 0; i++)
                {
                    bool prepared = (headers[i].Flags & WHDR_PREPARED) != 0;
                    bool done = (headers[i].Flags & WHDR_DONE) != 0;
                    if (prepared && !done) continue;

                    nint hdrPtr = Marshal.UnsafeAddrOfPinnedArrayElement(headers, i);
                    if (prepared)
                        _ = waveOutUnprepareHeader(device, hdrPtr, hdrSize);

                    FillBuffer(buffers[i], voices);
                    headers[i].BufferLength = (uint)(ChunkSamples * sizeof(short));
                    headers[i].Flags = 0;

                    int prep = waveOutPrepareHeader(device, hdrPtr, hdrSize);
                    if (prep == 0)
                    {
                        if (waveOutWrite(device, hdrPtr, hdrSize) == 0)
                        {
                            submitted = true;
                        }
                        else
                        {
                            _ = waveOutUnprepareHeader(device, hdrPtr, hdrSize);
                            headers[i].Flags = WHDR_DONE;
                            _unavailable = true;
                            break;
                        }
                    }
                    else
                    {
                        headers[i].Flags = WHDR_DONE;
                    }
                }

                if (!submitted && (voices.Count > 0 || BuffersInFlight(headers, device)))
                    WaitHandle.WaitAny(waitHandles, 25);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
        catch
        {
            // Audio output is optional; never take down input hooks or physics.
        }
        finally
        {
            if (device != 0)
            {
                _ = waveOutReset(device);
                uint hdrSize = (uint)Marshal.SizeOf<WaveHdr>();
                for (int i = 0; i < BufferCount; i++)
                {
                    if (headersPin.IsAllocated && (headers[i].Flags & WHDR_PREPARED) != 0)
                        _ = waveOutUnprepareHeader(device, Marshal.UnsafeAddrOfPinnedArrayElement(headers, i), hdrSize);
                }
                _ = waveOutClose(device);
            }
            if (headersPin.IsAllocated) headersPin.Free();
            for (int i = 0; i < BufferCount; i++)
            {
                if (dataPins[i].IsAllocated) dataPins[i].Free();
            }
        }
    }

    private bool TryOpenDevice(
        out nint device,
        short[][] buffers,
        GCHandle[] dataPins,
        WaveHdr[] headers,
        out GCHandle headersPin)
    {
        headersPin = default;
        var format = new WaveFormatEx
        {
            FormatTag = WAVE_FORMAT_PCM,
            Channels = 1,
            SamplesPerSec = ImpactSynthesizer.SampleRate,
            BitsPerSample = 16,
            BlockAlign = sizeof(short),
            AvgBytesPerSec = ImpactSynthesizer.SampleRate * sizeof(short),
            Size = 0
        };

        int result = waveOutOpen(
            out device,
            WAVE_MAPPER,
            in format,
            _waveEvent.SafeWaitHandle.DangerousGetHandle(),
            0,
            CALLBACK_EVENT);
        if (result != 0 || device == 0)
        {
            device = 0;
            return false;
        }

        for (int i = 0; i < BufferCount; i++)
        {
            buffers[i] = new short[ChunkSamples];
            dataPins[i] = GCHandle.Alloc(buffers[i], GCHandleType.Pinned);
            headers[i] = new WaveHdr
            {
                Data = dataPins[i].AddrOfPinnedObject(),
                BufferLength = (uint)(ChunkSamples * sizeof(short)),
                Flags = WHDR_DONE
            };
        }
        headersPin = GCHandle.Alloc(headers, GCHandleType.Pinned);
        return true;
    }

    private static bool BuffersInFlight(WaveHdr[] headers, nint device)
    {
        if (device == 0) return false;
        for (int i = 0; i < headers.Length; i++)
        {
            if ((headers[i].Flags & WHDR_PREPARED) != 0 && (headers[i].Flags & WHDR_DONE) == 0)
                return true;
        }
        return false;
    }

    private static void FillBuffer(short[] destination, List<Voice> voices)
    {
        for (int i = 0; i < destination.Length; i++)
        {
            int sum = 0;
            for (int v = voices.Count - 1; v >= 0; v--)
            {
                var voice = voices[v];
                sum += voice.Samples[voice.Index++];
                if (voice.Index >= voice.Samples.Length)
                    voices.RemoveAt(v);
            }
            destination[i] = (short)Math.Clamp(sum, short.MinValue, short.MaxValue);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _channel.Writer.TryComplete();
        _cts.Cancel();
        _waveEvent.Set();
        bool exited = !_thread.IsAlive || _thread.Join(1000);
        if (exited)
        {
            _waveEvent.Dispose();
            _cts.Dispose();
        }
    }

    [DllImport("winmm.dll")]
    private static extern int waveOutOpen(out nint handle, uint deviceId, in WaveFormatEx format,
        nint callback, nint instance, uint flags);

    [DllImport("winmm.dll")]
    private static extern int waveOutPrepareHeader(nint handle, nint header, uint size);

    [DllImport("winmm.dll")]
    private static extern int waveOutUnprepareHeader(nint handle, nint header, uint size);

    [DllImport("winmm.dll")]
    private static extern int waveOutWrite(nint handle, nint header, uint size);

    [DllImport("winmm.dll")]
    private static extern int waveOutReset(nint handle);

    [DllImport("winmm.dll")]
    private static extern int waveOutClose(nint handle);
}
