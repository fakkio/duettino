using System.Globalization;

namespace Duettino.Engine;

/// <summary>
/// One Recording, from Record to Stop. Paced by its own clock, not by the data the Sources deliver: each packet is
/// placed at its capture timestamp, and the Working file is written a fixed safety latency behind the clock, with
/// silence wherever a Source delivered nothing (ADR-0005).
/// </summary>
/// <remarks>
/// <see cref="Deliver"/> may be called from any thread (typically one per Source);
/// <see cref="Advance"/> is called regularly by whoever paces the Recording.
/// </remarks>
public sealed class Recording : IDisposable
{
    internal const int Rate = 48000;
    internal const string WorkingFileSuffix = ".working.wav";
    const long SafetyLatencyTicks = TimeSpan.TicksPerSecond / 4;
    const int ChunkFrames = Rate / 2;

    readonly IClock clock;
    readonly long startTicks;
    readonly WavFileWriter writer;
    readonly SourceTimeline input = new(channels: 1);
    readonly SourceTimeline output = new(channels: 2);
    readonly FormatConverter inputConverter;
    readonly FormatConverter outputConverter;
    readonly MuteMask inputMute = new();
    readonly MuteMask outputMute = new();
    readonly float[] inputChunk = new float[ChunkFrames];
    readonly float[] outputChunk = new float[ChunkFrames * 2];
    readonly short[] fileChunk = new short[ChunkFrames * 3];
    readonly object gate = new();
    long writtenFrames;
    long flushedFrames;
    long? endFrame;
    long stopTicks = long.MaxValue; // when Stop was called; read without the gate, so Elapsed never waits on a write
    bool closed;

    Recording(string folder, IClock clock)
    {
        this.clock = clock;
        inputConverter = new(input);
        outputConverter = new(output);
        Directory.CreateDirectory(folder);
        var stem = "Duettino_" + clock.LocalNow.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        WorkingFilePath = Path.Combine(folder, stem + WorkingFileSuffix);
        writer = new WavFileWriter(WorkingFilePath, Rate, channels: 3);
        startTicks = clock.Now;
    }

    /// <summary>
    /// Starts a Recording now: opens its Working file in <paramref name="folder"/>, named after the clock's local time.
    /// </summary>
    public static Recording Start(string folder, IClock clock) => new(folder, clock);

    /// <summary>The Working file: WAV, 48 kHz, 16-bit, 3 channels (Input mono, then Output stereo).</summary>
    public string WorkingFilePath { get; }

    /// <summary>How long the Recording has been running, by its clock; it stops growing at <see cref="Stop"/>.</summary>
    public TimeSpan Elapsed => TimeSpan.FromTicks(Math.Min(clock.Now, Interlocked.Read(ref stopTicks)) - startTicks);

    /// <summary>True once the Recording was stopped and the Working file written up to the Stop time and closed.</summary>
    public bool IsCompleted { get; private set; }

    /// <summary>
    /// Hands over one packet captured from a Source: interleaved samples in <paramref name="format"/>, whose first
    /// frame was captured at <paramref name="captureTime"/> (100 ns ticks, the timebase of <see cref="IClock.Now"/>).
    /// </summary>
    public void Deliver(Source source, SourceFormat format, ReadOnlySpan<byte> data, long captureTime, PacketFlags flags = PacketFlags.None)
    {
        Converter(source).Deliver(format, data, flags, FrameAt(captureTime));
    }

    /// <summary>
    /// The peak level of <paramref name="source"/> for its meter: the highest absolute sample (full scale is 1) it
    /// delivered since the last call, or 0 if it delivered nothing.
    /// </summary>
    public float TakePeak(Source source) => Converter(source).TakePeak();

    /// <summary>
    /// Mutes or unmutes <paramref name="source"/> in the Recording, from the current clock time: a muted Source is
    /// written as silence, its edges fading over 10 ms, while its capture runs on and its peak still reaches the meter.
    /// Muting a muted Source, or unmuting an unmuted one, changes nothing. A Recording starts with neither muted.
    /// </summary>
    public void SetMuted(Source source, bool muted)
    {
        long position = FrameAt(clock.Now);
        var mask = Mask(source);
        if (muted) mask.Mute(position);
        else mask.Unmute(position);
    }

    /// <summary>Writes the Working file up to the safety latency behind the clock. Call it every few milliseconds.</summary>
    public void Advance()
    {
        lock (gate)
        {
            if (closed) return;
            long target = FrameAt(clock.Now - SafetyLatencyTicks);
            if (endFrame is { } end) target = Math.Min(target, end);
            inputConverter.ReleaseHeldBefore(target);
            outputConverter.ReleaseHeldBefore(target);
            while (writtenFrames < target) WriteChunk((int)Math.Min(target - writtenFrames, ChunkFrames));
            if (writtenFrames - flushedFrames >= Rate)
            {
                writer.Flush();
                flushedFrames = writtenFrames;
            }
            if (writtenFrames == endFrame)
            {
                Close();
                IsCompleted = true;
            }
        }
    }

    /// <summary>
    /// Ends the Recording at the current clock time. Packets still in flight are awaited for the safety latency:
    /// keep calling <see cref="Advance"/> until <see cref="IsCompleted"/>.
    /// </summary>
    public void Stop()
    {
        lock (gate)
        {
            if (endFrame != null) return;
            long now = clock.Now;
            Interlocked.Exchange(ref stopTicks, now);
            endFrame = FrameAt(now);
        }
    }

    /// <summary>Closes the Working file at once, keeping what has been written so far.</summary>
    public void Dispose()
    {
        lock (gate) Close();
    }

    FormatConverter Converter(Source source) => source == Source.Input ? inputConverter : outputConverter;

    MuteMask Mask(Source source) => source == Source.Input ? inputMute : outputMute;

    long FrameAt(long ticks) => (long)Math.Round((ticks - startTicks) * (double)Rate / TimeSpan.TicksPerSecond);

    void WriteChunk(int frames)
    {
        input.Read(inputChunk.AsSpan(0, frames));
        output.Read(outputChunk.AsSpan(0, frames * 2));
        inputMute.Apply(inputChunk.AsSpan(0, frames), 1, writtenFrames);
        outputMute.Apply(outputChunk.AsSpan(0, frames * 2), 2, writtenFrames);
        for (int i = 0; i < frames; i++)
        {
            fileChunk[3 * i] = ToPcm16(inputChunk[i]);
            fileChunk[3 * i + 1] = ToPcm16(outputChunk[2 * i]);
            fileChunk[3 * i + 2] = ToPcm16(outputChunk[2 * i + 1]);
        }
        writer.Write(fileChunk.AsSpan(0, frames * 3));
        writtenFrames += frames;
    }

    static short ToPcm16(float sample) => (short)Math.Round(Math.Clamp(sample, -1f, 1f) * short.MaxValue);

    void Close()
    {
        if (closed) return;
        closed = true;
        writer.Dispose();
    }
}
