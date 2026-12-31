using System;
using System.IO;
using System.Windows.Media;

// The three PCM stems share the same 48 kHz timeline including the silence
// before the first spoken line. A late decoder joins at the current playhead.
sealed class IntroAudio
{
    sealed class Stem
    {
        internal readonly MediaPlayer Player = new MediaPlayer();
        internal bool Ready;
        internal double Volume;
    }

    readonly Stem[] stems = { new Stem(), new Stem(), new Stem() };
    bool running, stopped, paused;
    double playhead;

    internal static readonly string[] Files={"intro-bgm.wav","intro-whoosh.wav","intro-voice-en.wav"};
    public IntroAudio(string directory, bool voices, ChatWallpaper.Options settings)
    {
        Load(stems[0], Path.Combine(directory, Files[0]), settings.Music);
        Load(stems[1], Path.Combine(directory, Files[1]), settings.Effects);
        if (voices) Load(stems[2], Path.Combine(directory, Files[2]), settings.Voice);
    }

    void Load(Stem stem, string path, int gain)
    {
        if (gain <= 0 || !File.Exists(path)) return;
        var p = stem.Player;
        p.Volume = stem.Volume = Math.Min(1.0, gain / 100.0);
        p.MediaOpened += delegate {
            if (stopped) return;
            stem.Ready = true;
            if (running && !paused) PlayAt(stem, playhead);
        };
        p.MediaFailed += delegate { stem.Ready = false; };
        try { p.Open(new Uri(path)); } catch (InvalidOperationException) { }
    }

    static void PlayAt(Stem stem, double t)
    {
        if (!stem.Ready) return;
        try {
            stem.Player.Position = TimeSpan.FromSeconds(t);
            stem.Player.Play();
        } catch (InvalidOperationException) { stem.Ready = false; }
    }

    public void Start()
    {
        if (stopped || running) return;
        running = true;
        if (!paused) foreach (var stem in stems) PlayAt(stem, 0);
    }

    public void Sync(double elapsed)
    {
        if (!running || stopped || paused) return;
        playhead = elapsed;
        foreach (var stem in stems) {
            if (!stem.Ready) continue;
            // Correct an audible slip without seeking on ordinary frame jitter.
            if (Math.Abs(stem.Player.Position.TotalSeconds - elapsed) > .10)
                PlayAt(stem, elapsed);
        }
    }

    public void Pause()
    {
        if (paused || stopped) return;
        paused = true;
        foreach (var stem in stems) if (stem.Ready) stem.Player.Pause();
    }

    public void Fade(double factor)
    {
        if (stopped) return;
        foreach (var stem in stems)
            if (stem.Ready) stem.Player.Volume = stem.Volume * Math.Max(0, Math.Min(1, factor));
    }

    public void Resume(double position)
    {
        if (!paused || stopped) return;
        paused = false;
        playhead = Math.Max(0, position);
        if (running) foreach (var stem in stems) PlayAt(stem, playhead);
    }

    public void Stop()
    {
        if (stopped) return;
        stopped = true;
        foreach (var stem in stems) {
            try { stem.Player.Close(); } catch (InvalidOperationException) { }
        }
    }
}
