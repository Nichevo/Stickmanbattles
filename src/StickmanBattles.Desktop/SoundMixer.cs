using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using StickmanBattles.Core;

namespace StickmanBattles.Desktop;

/// <summary>
/// Tiny software mixer on top of the old waveOut API: every sound is made procedurally at startup
/// (no sound files), and played quietly. Volume and mute are read live from the settings.
/// </summary>
internal sealed class SoundMixer : IDisposable
{
    private const int Rate = 22050, Channels = 2, BufferFrames = 512, BufferCount = 4, MaxVoices = 14;

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEFORMATEX
    {
        public ushort wFormatTag, nChannels;
        public uint nSamplesPerSec, nAvgBytesPerSec;
        public ushort nBlockAlign, wBitsPerSample, cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEHDR
    {
        public IntPtr lpData;
        public uint dwBufferLength, dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags, dwLoops;
        public IntPtr lpNext, reserved;
    }

    private const uint WHDR_DONE = 1;
    [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr hwo, uint device, ref WAVEFORMATEX fmt, IntPtr cb, IntPtr inst, uint flags);
    [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr hdr, int size);
    [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr hwo, IntPtr hdr, int size);
    [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr hwo, IntPtr hdr, int size);
    [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr hwo);
    [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr hwo);

    private sealed class Voice { public float[] Data = null!; public int Pos; public float Left, Right; }

    private readonly Dictionary<SoundKind, float[][]> _samples = new();
    private readonly ConcurrentQueue<(SoundKind kind, float vol, float pan)> _requests = new();
    private readonly List<Voice> _voices = new();
    private readonly Dictionary<SoundKind, long> _lastPlayed = new();
    private readonly Func<float> _volume;
    private readonly Thread _thread;
    private readonly Random _rng = new();
    private volatile bool _running = true;
    private IntPtr _hwo;
    private readonly IntPtr[] _headers = new IntPtr[BufferCount];
    private readonly IntPtr[] _data = new IntPtr[BufferCount];
    private readonly short[] _mixOut = new short[BufferFrames * Channels];
    private readonly float[] _mix = new float[BufferFrames * Channels];

    /// <param name="volume">Called on the audio thread: master volume 0..1, 0 when muted.</param>
    public SoundMixer(Func<float> volume)
    {
        _volume = volume;
        foreach (SoundKind k in Enum.GetValues<SoundKind>())
            _samples[k] = Enumerable.Range(0, 3).Select(v => Synth(k, new Random((int)k * 7 + v))).ToArray();
        _thread = new Thread(Loop) { IsBackground = true, Name = "Sound", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void Play(SoundKind kind, float volume, float pan)
    {
        if (_volume() <= 0 || _requests.Count > 64) return;   // (nothing empties the queue while there's no audio device)
        _requests.Enqueue((kind, volume, pan));
    }

    private void Loop()
    {
        var fmt = new WAVEFORMATEX
        {
            wFormatTag = 1, nChannels = Channels, nSamplesPerSec = Rate, wBitsPerSample = 16,
            nBlockAlign = Channels * 2, nAvgBytesPerSec = Rate * Channels * 2,
        };
        while (_running)
        {
            if (waveOutOpen(out _hwo, 0xFFFFFFFF, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) == 0) PlayUntilLost();
            // No audio device, or it was unplugged: stay silent and look again in a few seconds.
            _requests.Clear();
            for (int i = 0; i < 30 && _running; i++) Thread.Sleep(100);
        }
    }

    /// <summary>Feeds the open device until the app closes or the device goes away.</summary>
    private void PlayUntilLost()
    {
        bool lost = false;
        int hdrSize = Marshal.SizeOf<WAVEHDR>();
        int bytes = BufferFrames * Channels * 2;
        for (int i = 0; i < BufferCount; i++)
        {
            _data[i] = Marshal.AllocHGlobal(bytes);
            _headers[i] = Marshal.AllocHGlobal(hdrSize);
            Marshal.StructureToPtr(new WAVEHDR { lpData = _data[i], dwBufferLength = (uint)bytes }, _headers[i], false);
            waveOutPrepareHeader(_hwo, _headers[i], hdrSize);
            Fill(i);
            lost |= waveOutWrite(_hwo, _headers[i], hdrSize) != 0;
        }
        while (_running && !lost)
        {
            for (int i = 0; i < BufferCount; i++)
            {
                var h = Marshal.PtrToStructure<WAVEHDR>(_headers[i]);
                if ((h.dwFlags & WHDR_DONE) == 0) continue;
                Fill(i);
                if (waveOutWrite(_hwo, _headers[i], hdrSize) != 0) { lost = true; break; }
            }
            Thread.Sleep(4);
        }
        waveOutReset(_hwo);
        for (int i = 0; i < BufferCount; i++)
        {
            waveOutUnprepareHeader(_hwo, _headers[i], hdrSize);
            Marshal.FreeHGlobal(_headers[i]);
            Marshal.FreeHGlobal(_data[i]);
        }
        waveOutClose(_hwo);
    }

    private void Fill(int index)
    {
        long now = Environment.TickCount64;
        float master = _volume();
        while (_requests.TryDequeue(out var r))
        {
            if (master <= 0) continue;
            // Don't stack the same sound many times in one instant.
            if (_lastPlayed.TryGetValue(r.kind, out var t) && now - t < 45) continue;
            _lastPlayed[r.kind] = now;
            if (_voices.Count >= MaxVoices) _voices.RemoveAt(0);
            var variants = _samples[r.kind];
            float pan = Math.Clamp(r.pan, -1, 1) * 0.6f;
            float v = Math.Clamp(r.vol, 0, 1);
            _voices.Add(new Voice { Data = variants[_rng.Next(variants.Length)], Left = v * (1 - pan) * 0.5f, Right = v * (1 + pan) * 0.5f });
        }

        Array.Clear(_mix);
        for (int vi = _voices.Count - 1; vi >= 0; vi--)
        {
            var voice = _voices[vi];
            int n = Math.Min(BufferFrames, voice.Data.Length - voice.Pos);
            for (int i = 0; i < n; i++)
            {
                float s = voice.Data[voice.Pos + i];
                _mix[i * 2] += s * voice.Left;
                _mix[i * 2 + 1] += s * voice.Right;
            }
            voice.Pos += n;
            if (voice.Pos >= voice.Data.Length) _voices.RemoveAt(vi);
        }
        for (int i = 0; i < _mix.Length; i++)
        {
            float s = _mix[i] * master;
            s = s / (1 + Math.Abs(s)) * 1.6f; // soft limit so loud pile-ups don't clip harshly
            _mixOut[i] = (short)(Math.Clamp(s, -1f, 1f) * 30000);
        }
        Marshal.Copy(_mixOut, 0, _data[index], _mixOut.Length);
    }

    public void Dispose()
    {
        _running = false;
        _thread.Join(500);
    }

    // ------------------------------------------------------------------ synthesis

    private static float[] Synth(SoundKind kind, Random rng)
    {
        float vary = 1 + (float)(rng.NextDouble() - 0.5) * 0.12f; // a little pitch variety
        return kind switch
        {
            SoundKind.Swing => Whoosh(rng, 0.14f, 900 * vary, 0.5f),
            SoundKind.Throw => Whoosh(rng, 0.18f, 700 * vary, 0.5f),
            SoundKind.Hit => Thump(rng, 0.12f, 140 * vary, 0.7f, 0.5f),
            SoundKind.HeavyHit => Thump(rng, 0.22f, 85 * vary, 0.9f, 0.6f),
            SoundKind.Kick => Thump(rng, 0.09f, 170 * vary, 0.6f, 0.3f),
            SoundKind.Land => Thump(rng, 0.1f, 90 * vary, 0.5f, 0.4f),
            SoundKind.Block => Ring(0.16f, new[] { 1150f, 1830f, 2620f }, vary, 0.35f, 30, rng, 0.25f),
            SoundKind.Parry => Ring(0.35f, new[] { 1900f, 3010f, 4170f }, vary, 0.4f, 12, rng, 0.15f),
            SoundKind.Shoot => Twang(0.16f, 320 * vary, 190 * vary),
            SoundKind.Explosion => Boom(rng, 0.7f),
            SoundKind.Zap => Zap(rng, 0.28f),
            SoundKind.Fire => Whoosh(rng, 0.3f, 500 * vary, 0.35f),
            SoundKind.KO => Sweep(0.35f, 420 * vary, 140 * vary, 0.4f),
            SoundKind.Jump => Sweep(0.08f, 300 * vary, 520 * vary, 0.25f),
            SoundKind.Cheer => Crowd(rng, 0.8f),
            SoundKind.Boss => Horn(0.9f),
            SoundKind.Bell => Ring(0.9f, new[] { 880f, 1320f, 2200f }, 1, 0.3f, 4, rng, 0),
            SoundKind.Pickup => Notes(new[] { 660f, 990f }, 0.07f, 0.3f),
            SoundKind.Fanfare => Brass(new[] { (392f, 0.14f), (392f, 0.1f), (523f, 0.16f), (659f, 0.16f), (784f, 0.55f) }, 0.3f),
            SoundKind.LevelUp => Notes(new[] { 523f, 659f, 784f, 1046f }, 0.08f, 0.3f),
            _ => new float[1],
        };
    }

    private static float[] Buffer(float seconds) => new float[(int)(Rate * seconds)];

    private static float[] Whoosh(Random rng, float dur, float cutoff, float amp)
    {
        var b = Buffer(dur);
        float lp = 0, lp2 = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)b.Length;
            float env = MathF.Sin(MathF.PI * t) * MathF.Sin(MathF.PI * t);
            float c = cutoff * (0.5f + t);
            float a = Math.Min(1, 2 * MathF.PI * c / Rate);
            lp += a * ((float)rng.NextDouble() * 2 - 1 - lp);
            lp2 += a * (lp - lp2);
            b[i] = lp2 * env * amp * 2.5f;
        }
        return b;
    }

    private static float[] Thump(Random rng, float dur, float freq, float amp, float noise)
    {
        var b = Buffer(dur);
        float phase = 0, lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate;
            float env = MathF.Exp(-t / (dur * 0.3f));
            float f = freq * (1 + 1.5f * MathF.Exp(-t * 40));
            phase += 2 * MathF.PI * f / Rate;
            lp += 0.3f * ((float)rng.NextDouble() * 2 - 1 - lp);
            float click = MathF.Exp(-t * 120);
            b[i] = (MathF.Sin(phase) * env + lp * noise * click) * amp;
        }
        return b;
    }

    private static float[] Ring(float dur, float[] partials, float vary, float amp, float decay, Random rng, float noise)
    {
        var b = Buffer(dur);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate;
            float s = 0;
            for (int p = 0; p < partials.Length; p++)
                s += MathF.Sin(2 * MathF.PI * partials[p] * vary * t) * MathF.Exp(-t * decay * (1 + p * 0.6f)) / (p + 1);
            s += ((float)rng.NextDouble() * 2 - 1) * noise * MathF.Exp(-t * 200);
            b[i] = s * amp * Math.Min(1, i / 30f);
        }
        return b;
    }

    private static float[] Twang(float dur, float f0, float f1)
    {
        var b = Buffer(dur);
        float phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)b.Length;
            phase += 2 * MathF.PI * MathUtil.Lerp(f0, f1, t) / Rate;
            float tri = 2 * MathF.Abs(2 * (phase / (2 * MathF.PI) % 1) - 1) - 1;
            b[i] = tri * MathF.Exp(-t * 6) * 0.4f;
        }
        return b;
    }

    private static float[] Sweep(float dur, float f0, float f1, float amp)
    {
        var b = Buffer(dur);
        float phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)b.Length;
            phase += 2 * MathF.PI * MathUtil.Lerp(f0, f1, t) / Rate;
            b[i] = MathF.Sin(phase) * MathF.Sin(MathF.PI * Math.Min(1, t * 1.2f)) * amp;
        }
        return b;
    }

    private static float[] Boom(Random rng, float dur)
    {
        var b = Buffer(dur);
        float brown = 0, phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate;
            brown = (brown + ((float)rng.NextDouble() * 2 - 1) * 0.08f) * 0.995f;
            phase += 2 * MathF.PI * (55 + 60 * MathF.Exp(-t * 10)) / Rate;
            float env = MathF.Exp(-t * 5) * Math.Min(1, i / 60f);
            b[i] = (brown * 3 + MathF.Sin(phase) * 0.6f) * env * 0.8f;
        }
        return b;
    }

    private static float[] Zap(Random rng, float dur)
    {
        var b = Buffer(dur);
        float phase = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)b.Length;
            phase += 2 * MathF.PI * (120 + rng.Next(0, 400)) / Rate;
            float sq = MathF.Sin(phase) > 0 ? 1 : -1;
            float crackle = rng.NextDouble() < 0.05 ? (float)rng.NextDouble() : 0;
            b[i] = (sq * 0.25f + crackle) * MathF.Exp(-t * 4) * 0.45f;
        }
        return b;
    }

    private static float[] Crowd(Random rng, float dur)
    {
        var b = Buffer(dur);
        float bp = 0, lp = 0;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)b.Length;
            float n = (float)rng.NextDouble() * 2 - 1;
            lp += 0.25f * (n - lp);
            bp += 0.08f * (lp - bp);
            float wobble = 0.7f + 0.3f * MathF.Sin(t * 40) * MathF.Sin(t * 13);
            b[i] = (lp - bp) * MathF.Sin(MathF.PI * t) * wobble * 0.9f;
        }
        return b;
    }

    private static float[] Horn(float dur)
    {
        var b = Buffer(dur);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate, u = i / (float)b.Length;
            float s = 0;
            foreach (var f in new[] { 110f, 165f, 220f })
                s += MathF.Tanh(3 * MathF.Sin(2 * MathF.PI * f * t)) * 0.3f;
            b[i] = s * Math.Min(1, u * 8) * Math.Min(1, (1 - u) * 4) * 0.45f;
        }
        return b;
    }

    /// <summary>A short trumpet call: each note is a pitch and how long to hold it.</summary>
    private static float[] Brass((float Freq, float Dur)[] notes, float amp)
    {
        var b = Buffer(notes.Sum(n => n.Dur) + 0.05f);
        float start = 0;
        foreach (var (freq, dur) in notes)
        {
            int from = (int)(start * Rate), to = Math.Min(b.Length, (int)((start + dur) * Rate));
            for (int i = from; i < to; i++)
            {
                float t = (i - from) / (float)Rate, u = t / dur, s = 0;
                for (int h = 1; h <= 5; h++) s += MathF.Sin(2 * MathF.PI * freq * h * t) / h;
                b[i] = s * 0.5f * amp * Math.Min(1, t * 60) * Math.Min(1, (1 - u) * 5);
            }
            start += dur;
        }
        return b;
    }

    private static float[] Notes(float[] freqs, float each, float amp)
    {
        var b = Buffer(each * freqs.Length + 0.05f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)Rate;
            int n = Math.Min(freqs.Length - 1, (int)(t / each));
            float local = t - n * each;
            b[i] = MathF.Sin(2 * MathF.PI * freqs[n] * t) * MathF.Exp(-local * 12) * amp;
        }
        return b;
    }
}
