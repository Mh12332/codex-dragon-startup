using System;
using System.IO;
using System.Windows.Media;

// Optional local soundtrack for the startup overlay. All audio stays outside
// the animation renderer; missing or unreadable tracks never block startup.
sealed class IntroAudio
{
    readonly double MusicGain;
    const double VoiceDuck = .42;
    const double VoiceAttack = .12;
    const double VoiceRelease = .22;
    const double WhooshAt = .62 / VideoIntro.ExitDuration;
    const double WelcomeAt = 1.54 / VideoIntro.ExitDuration;
    const double FadeAt = 1.38 / VideoIntro.ExitDuration;
    const double FadeSpan = .77 / VideoIntro.ExitDuration;

    readonly MediaPlayer music = new MediaPlayer();
    readonly MediaPlayer english = new MediaPlayer();
    readonly MediaPlayer welcome = new MediaPlayer();
    readonly MediaPlayer whoosh = new MediaPlayer();
    bool hasMusic, hasEnglish, hasWelcome, hasWhoosh;
    bool musicReady, englishReady, welcomeReady, whooshReady;
    bool musicRequested, englishRequested, welcomeRequested, whooshRequested;
    bool englishPlaying, welcomePlaying;
    bool welcomeMayFinish;
    bool stopped, paused, musicEnded, whooshEnded;
    double elapsed;
    double englishStarted = -1, welcomeStarted = -1;
    double englishEnded = -1, welcomeEnded = -1;
    double lastMusicVolume = -1;

    public IntroAudio(string assetDirectory, bool voices, ChatWallpaper.Options settings)
    {
        MusicGain = Math.Max(0, Math.Min(100, settings.Music)) / 100.0;
        music.Volume = MusicGain;
        english.Volume = welcome.Volume = Math.Max(0,Math.Min(100,settings.Voice))/100.0;
        whoosh.Volume = Math.Max(0,Math.Min(100,settings.Effects))/100.0;

        music.MediaOpened += delegate
        {
            musicReady = true;
            if (musicRequested && !stopped) TryPlay(music);
            else if (stopped) ClosePlayer(music);
        };
        english.MediaOpened += delegate
        {
            englishReady = true;
            if (englishRequested && !stopped)
            {
                englishPlaying = true;
                TryPlay(english);
            }
            else if (stopped) ClosePlayer(english);
        };
        welcome.MediaOpened += delegate
        {
            welcomeReady = true;
            if (welcomeRequested && (!stopped || welcomeMayFinish))
            {
                welcomePlaying = true;
                TryPlay(welcome);
            }
            else if (stopped) ClosePlayer(welcome);
        };
        whoosh.MediaOpened += delegate
        {
            whooshReady = true;
            if (whooshRequested && !stopped) TryPlay(whoosh);
            else if (stopped) ClosePlayer(whoosh);
        };

        music.MediaEnded += delegate { musicEnded = true; music.Stop(); };
        english.MediaEnded += delegate { englishPlaying = false; englishEnded = elapsed; english.Stop(); };
        welcome.MediaEnded += delegate { welcomePlaying = false; welcomeEnded = elapsed; ClosePlayer(welcome); };
        whoosh.MediaEnded += delegate { whooshEnded = true; whoosh.Stop(); };
        music.MediaFailed += delegate { hasMusic = musicReady = false; ClosePlayer(music); };
        english.MediaFailed += delegate { hasEnglish = englishReady = englishPlaying = false; englishEnded = elapsed; ClosePlayer(english); };
        welcome.MediaFailed += delegate { hasWelcome = welcomeReady = welcomePlaying = false; welcomeEnded = elapsed; ClosePlayer(welcome); };
        whoosh.MediaFailed += delegate { hasWhoosh = whooshReady = false; ClosePlayer(whoosh); };

        hasMusic = OpenOptional(music, Path.Combine(assetDirectory, "intro-bgm.wav"));
        hasEnglish = voices && OpenOptional(english, Path.Combine(assetDirectory, "intro-voice-en.wav"));
        hasWelcome = voices && OpenOptional(welcome, Path.Combine(assetDirectory, "intro-voice-welcome.wav"));
        hasWhoosh = OpenOptional(whoosh, Path.Combine(assetDirectory, "intro-whoosh.wav"));
    }

    static bool OpenOptional(MediaPlayer player, string path)
    {
        if (!File.Exists(path)) return false;
        try
        {
            player.Open(new Uri(path));
            return true;
        }
        catch (Exception) { return false; }
    }

    public void Start()
    {
        if (stopped || !hasMusic) return;
        musicRequested = true;
        if (musicReady) TryPlay(music);
    }

    // Called from the existing presentation-frame callback. Timed cues share
    // the approved camera curve; the audio adds no rendering work or UI delay.
    public void Update(double elapsed, bool exiting, double exitProgress)
    {
        if (stopped) return;
        this.elapsed = elapsed;

        if (!englishRequested && elapsed >= .78 && hasEnglish)
        {
            englishRequested = true;
            englishStarted = elapsed;
            if (englishReady)
            {
                englishPlaying = true;
                TryPlay(english);
            }
        }

        if (exiting && !whooshRequested && exitProgress >= WhooshAt)
        {
            whooshRequested = true;
            if (hasWhoosh && whooshReady) TryPlay(whoosh);
        }

        if (exiting && !welcomeRequested && exitProgress >= WelcomeAt && hasWelcome)
        {
            welcomeRequested = true;
            welcomeStarted = elapsed;
            if (welcomeReady)
            {
                welcomePlaying = true;
                TryPlay(welcome);
            }
        }

        if (!hasMusic || !musicReady) return;
        double exitFade = 1;
        if (exiting)
        {
            double fadeProgress = Math.Max(0, Math.Min(1, (exitProgress - FadeAt) / FadeSpan));
            exitFade = 1 - Smooth(fadeProgress);
        }
        double voiceDuck = Math.Min(VoiceDuckAt(elapsed, englishRequested, englishPlaying, englishStarted, englishEnded),
            VoiceDuckAt(elapsed, welcomeRequested, welcomePlaying, welcomeStarted, welcomeEnded));
        double volume = MusicGain * exitFade * voiceDuck;
        if (Math.Abs(volume - lastMusicVolume) >= .008)
        {
            music.Volume = volume;
            lastMusicVolume = volume;
        }
    }

    static double VoiceDuckAt(double now, bool requested, bool playing, double started, double ended)
    {
        if (!requested || started < 0) return 1;
        if (playing) return VoiceDuck;
        if (ended >= 0) return VoiceDuck + (1 - VoiceDuck) * Smooth((now - ended) / VoiceRelease);
        return 1 - (1 - VoiceDuck) * Smooth((now - started) / VoiceAttack);
    }

    public void AllowWelcomeTail()
    {
        welcomeMayFinish = true;
    }

    public void StopImmediately()
    {
        welcomeMayFinish = false;
        ClosePlayer(welcome);
        Stop();
    }

    public void Stop()
    {
        if (stopped) return;
        stopped = true;
        ClosePlayer(music);
        ClosePlayer(english);
        ClosePlayer(whoosh);
        if (!welcomeMayFinish || !welcomeRequested || !hasWelcome)
        {
            welcomePlaying = false;
            ClosePlayer(welcome);
        }
    }

    static double Smooth(double t)
    {
        t = Math.Max(0, Math.Min(1, t));
        return t * t * (3 - 2 * t);
    }

    public void Pause()
    {
        if (paused || stopped) return;
        paused = true;
        if (musicRequested && musicReady && !musicEnded) music.Pause();
        if (englishPlaying) english.Pause();
        if (whooshRequested && whooshReady && !whooshEnded) whoosh.Pause();
        if (welcomePlaying) welcome.Pause();
    }

    public void Resume()
    {
        if (!paused || stopped) return;
        paused = false;
        if (musicRequested && musicReady && !musicEnded) TryPlay(music);
        if (englishPlaying) TryPlay(english);
        if (whooshRequested && whooshReady && !whooshEnded) TryPlay(whoosh);
        if (welcomePlaying) TryPlay(welcome);
    }

    void TryPlay(MediaPlayer player)
    {
        if (paused) return;
        try { player.Play(); }
        catch (Exception) { }
    }

    static void ClosePlayer(MediaPlayer player)
    {
        try { player.Stop(); player.Close(); }
        catch (Exception) { }
    }
}
