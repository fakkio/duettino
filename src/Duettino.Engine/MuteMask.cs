namespace Duettino.Engine;

/// <summary>
/// The stretches of one Source's timeline the user muted: written to the Working file as exact silence, whatever was
/// placed there. Applied by timeline position as the Working file is written, so audio captured before the click is
/// kept however late it arrives, and none of it spills into the muted stretch, whichever device the Source is on.
/// The capture runs on: only what is written changes.
/// </summary>
/// <remarks>
/// Each edge fades over <see cref="FadeFrames"/> outside the muted stretch, so it doesn't click: out just before the
/// mute, in just after the unmute. The stretch itself is exact digital zero, which Leveling leaves out of its measure
/// as it does a Gap. Thread-safe: muted from the UI, applied by whoever writes the Working file.
/// </remarks>
sealed class MuteMask
{
    /// <summary>How long each edge fades: 10 ms, too short to hear as a fade, long enough not to click.</summary>
    internal const int FadeFrames = Recording.Rate / 100;

    readonly object gate = new();
    readonly List<Stretch> stretches = []; // in timeline order; the last one may still be open

    /// <summary>Mutes from timeline <paramref name="position"/> on; already muted, nothing changes.</summary>
    public void Mute(long position)
    {
        lock (gate)
        {
            if (stretches is [.., { IsOpen: true }]) return;
            stretches.Add(new(position, long.MaxValue));
        }
    }

    /// <summary>Unmutes from timeline <paramref name="position"/> on; not muted, nothing changes.</summary>
    public void Unmute(long position)
    {
        lock (gate)
        {
            if (stretches is not [.., { IsOpen: true } open]) return;
            stretches[^1] = open with { To = Math.Max(position, open.From) };
        }
    }

    /// <summary>
    /// Silences what is muted in <paramref name="samples"/>, interleaved frames of <paramref name="channels"/> starting
    /// at timeline <paramref name="position"/>. Called in timeline order: what lies behind is forgotten.
    /// </summary>
    public void Apply(Span<float> samples, int channels, long position)
    {
        long end = position + samples.Length / channels;
        lock (gate)
        {
            stretches.RemoveAll(s => !s.IsOpen && s.To + FadeFrames <= position);
            foreach (var stretch in stretches)
            {
                long from = Math.Max(position, stretch.From - FadeFrames);
                long to = stretch.IsOpen ? end : Math.Min(end, stretch.To + FadeFrames);
                for (long p = from; p < to; p++)
                {
                    float gain = stretch.GainAt(p);
                    foreach (ref var sample in samples.Slice((int)(p - position) * channels, channels)) sample *= gain;
                }
            }
        }
    }

    /// <summary>Muted from <see cref="From"/> up to <see cref="To"/>, which stays at <see cref="long.MaxValue"/> while still muted.</summary>
    readonly record struct Stretch(long From, long To)
    {
        public bool IsOpen => To == long.MaxValue;

        /// <summary>1 before the fade out, down to 0 at <see cref="From"/>, 0 up to <see cref="To"/>, back to 1 after the fade in.</summary>
        public float GainAt(long position) =>
            position < From ? Math.Min(1, (float)(From - position) / FadeFrames)
            : position < To ? 0
            : Math.Min(1, (float)(position - To) / FadeFrames);
    }
}
