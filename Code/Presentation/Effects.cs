namespace ReRicochet;

// Short, nonmusical impact and movement effects. Synthesize each once and send
// a cue ID over the network, never samples or file paths.
internal static class Effects
{
    const int Rate = 24000;
    static readonly Dictionary<Cue, short[]> clips = new();

    public static void Play( Cue cue, Vector3 point, float volume )
    {
        if ( volume <= 0 || Application.IsHeadless ) return;
        if ( !clips.TryGetValue( cue, out var clip ) )
            clips[cue] = clip = Synthesize( cue );
        using var stream = new SoundStream( Rate );
        stream.WriteData( clip );
        var sound = stream.Play( volume );
        if ( sound != null )
        {
            sound.Position = point;
            sound.ListenLocal = cue == Cue.Point;
            sound.Distance = 1900;
        }
        stream.Close();
    }

    static short[] Synthesize( Cue cue )
    {
        var (start, end, duration, hiss) = cue switch {
            Cue.Throw => (710, 140, 0.15f, 0.35f),
            Cue.Bank => (1750, 1390, 0.11f, 0.14f),
            Cue.Guard => (450, 1450, 0.16f, 0.18f),
            Cue.Impact => (190, 38, 0.19f, 0.58f),
            Cue.Point => (360, 980, 0.25f, 0.04f),
            Cue.Jump => (130, 430, 0.2f, 0.28f),
            Cue.Dash => (210, 62, 0.14f, 0.85f),
            _ => (320, 48, 0.3f, 0.35f)
        };
        var samples = new short[(int)(Rate * duration)];
        float phase = 0;
        var rng = new System.Random( 152 );
        for ( int i = 0; i < samples.Length; ++i )
        {
            float t = (float)i / samples.Length;
            phase += MathF.Tau * (start + (end - start) * t) / Rate;
            float wave = MathF.Sin( phase ) * (1 - hiss) + ((float)rng.NextDouble() * 2 - 1) * hiss;
            samples[i] = (short)(wave * 18500 * MathF.Min( 1, i / 45f ) * (1 - t) * (1 - t));
        }
        return samples;
    }
}
