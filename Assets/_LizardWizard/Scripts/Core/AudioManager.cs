using System.Collections;
using UnityEngine;

//-- WIP audio manager, just music + sfx for now
//-- usage: AudioManager.instance.PlaySFX("WaterShot");
public class AudioManager : MonoBehaviour
{
    [System.Serializable]
    public class Sound
    {
        public string name;
        public AudioClip clip;
        [Range(0f, 3f), Tooltip("Sound effects only. Above 1 turns up a quiet clip, too high and it can crackle")] public float volume = 1f;
    }

    public static AudioManager instance;

    public AudioSource musicSource;
    public AudioSource sfxSource;

    public Sound[] music;
    public Sound[] sfx;

    [Range(0f, 1f)] public float musicVolume = 0.5f;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    public string startMusic;
    [Min(0f)] public float fadeTime = 1.5f;

    //-- each exploration song plays about this long (looping) before crossfading to the next one
    [SerializeField, Min(0f)] private float trackPlayTime = 180f;
    [SerializeField, Min(0f)] private float playlistFadeTime = 3f;

    //-- two music sources so one can fade out while the other fades in
    private AudioSource otherMusicSource;
    private AudioSource fadingOutSource;
    private double fadeStarted;
    private float fadeDuration;
    private double clipEndsAt;
    private double trackChangesAt;

    //-- every music entry with the same name is one playlist, ex all the travel songs
    private Sound[] playlist = System.Array.Empty<Sound>();
    private int playlistIndex;
    private Sound[] requestedPlaylist;
    private string requestedMusic;
    private bool hasMusicRequest;

    void Awake()
    {
        //-- keep it between scenes
        //-- https://docs.unity3d.com/ScriptReference/Object.DontDestroyOnLoad.html
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            //-- each scene has its own AudioManager with its own start song (menu vs game),
            //-- so tell the one that stuck around to switch to it
            if (!string.IsNullOrEmpty(startMusic)) instance.PlayMusic(startMusic);
            Destroy(gameObject);
            return;
        }

        if (musicSource == null) musicSource = gameObject.AddComponent<AudioSource>();
        if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = false; //-- loops are done by hand with a crossfade so there's no hard cut
        otherMusicSource = gameObject.AddComponent<AudioSource>();
        otherMusicSource.playOnAwake = false;
        otherMusicSource.outputAudioMixerGroup = musicSource.outputAudioMixerGroup;
        otherMusicSource.pitch = musicSource.pitch;
        otherMusicSource.spatialBlend = musicSource.spatialBlend;
        otherMusicSource.ignoreListenerPause = musicSource.ignoreListenerPause;
    }

    IEnumerator Start()
    {
        //-- let the intro sting finish before the menu music starts
        if (BootSplash.HasBootMusic)
            yield return new WaitUntil(() => !BootSplash.HasBootMusic);
        if (!hasMusicRequest && !string.IsNullOrEmpty(startMusic)) PlayMusic(startMusic);
    }

    void Update()
    {
        //-- dsp time is the audio clock, so fades line up with the song even if frames stutter
        double now = AudioSettings.dspTime;
        float progress = fadeDuration > 0f
            ? Mathf.SmoothStep(0f, 1f, (float)((now - fadeStarted) / fadeDuration))
            : 1f;
        musicSource.volume = musicVolume * progress;
        if (fadingOutSource != null)
            fadingOutSource.volume = musicVolume * (1f - progress);

        if (progress < 1f) return;
        if (fadingOutSource != null)
        {
            fadingOutSource.Stop();
            fadingOutSource.clip = null;
            fadingOutSource = null;
        }

        //-- a new song was asked for, start it once the current fade is done
        if (requestedPlaylist != null)
        {
            playlist = requestedPlaylist;
            requestedPlaylist = null;
            playlistIndex = 0;
            trackChangesAt = now + trackPlayTime;
            CrossfadeTo(playlist.Length == 0 ? null : playlist[0].clip, fadeTime, now);
            return;
        }

        if (playlist.Length == 0) return;

        AudioClip current = playlist[playlistIndex].clip;
        int nextIndex = (playlistIndex + 1) % playlist.Length;
        AudioClip next = playlist[nextIndex].clip;
        float remaining = (float)(clipEndsAt - now);
        float loopFade = LimitFade(fadeTime, current, current);
        float trackFade = LimitFade(playlistFadeTime, current, next);

        //-- switch at the loop ending closest to the track's play time
        if (playlist.Length > 1 && clipEndsAt - trackFade
            + (ClipDuration(current) - loopFade) * 0.5 >= trackChangesAt)
        {
            if (remaining > trackFade) return;
            playlistIndex = nextIndex;
            trackChangesAt = now + trackPlayTime;
            CrossfadeTo(next, trackFade, now);
        }
        //-- otherwise loop the same song by crossfading into itself
        else if (remaining <= loopFade)
        {
            CrossfadeTo(current, loopFade, now);
        }
    }

    //-- queues the song, Update swaps to it so calling this a lot doesnt restart it
    public void PlayMusic(string name)
    {
        if (requestedMusic == name && hasMusicRequest) return;
        Sound[] songs = System.Array.FindAll(music, x => x.name == name && x.clip != null);
        if (songs.Length == 0)
        {
            Debug.Log("music not found: " + name);
            return;
        }
        requestedMusic = name;
        hasMusicRequest = true;
        requestedPlaylist = songs;
    }

    public void StopMusic()
    {
        requestedMusic = null;
        hasMusicRequest = true;
        requestedPlaylist = System.Array.Empty<Sound>();
    }

    //-- volume sliders in the main menu
    public void SetMusicVolume(float volume) => musicVolume = Mathf.Clamp01(volume);
    public void SetSfxVolume(float volume) => sfxVolume = Mathf.Clamp01(volume);

    float ClipDuration(AudioClip clip) => clip.length / Mathf.Max(Mathf.Abs(musicSource.pitch), 0.01f);

    //-- keep fades under a quarter of the song so short clips dont fade the whole time
    float LimitFade(float duration, AudioClip outgoing, AudioClip incoming)
    {
        if (outgoing != null) duration = Mathf.Min(duration, ClipDuration(outgoing) * 0.25f);
        if (incoming != null) duration = Mathf.Min(duration, ClipDuration(incoming) * 0.25f);
        return duration;
    }

    //-- swap the two sources, old one fades out while the new clip fades in
    void CrossfadeTo(AudioClip next, float duration, double now)
    {
        AudioSource outgoing = musicSource;
        musicSource = otherMusicSource;
        otherMusicSource = outgoing;
        fadingOutSource = outgoing.isPlaying ? outgoing : null;
        fadeStarted = now;
        fadeDuration = LimitFade(duration, outgoing.clip, next);
        if (fadingOutSource != null)
            fadeDuration = Mathf.Min(fadeDuration, Mathf.Max(0f, (float)(clipEndsAt - now)));
        if (fadeDuration <= 0f && fadingOutSource != null)
        {
            fadingOutSource.Stop();
            fadingOutSource.clip = null;
            fadingOutSource = null;
        }

        musicSource.clip = next;
        musicSource.volume = fadeDuration > 0f ? 0f : musicVolume;
        if (next == null) return;

        clipEndsAt = now + ClipDuration(next);
        musicSource.Play();
    }

    public void PlaySFX(string name)
    {
        Sound s = System.Array.Find(sfx, x => x.name == name);
        if (s == null)
        {
            Debug.Log("sfx not found: " + name);
            return;
        }

        //-- https://docs.unity3d.com/ScriptReference/AudioSource.PlayOneShot.html
        sfxSource.PlayOneShot(s.clip, sfxVolume * s.volume); //-- per sound volume so quiet clips can be turned up
    }

    //-- for sounds with a few takes (name_1, name_2...), picks one so it doesnt sound copy pasted
    public void PlayRandomSFX(string name, int takes)
    {
        PlaySFX(name + "_" + Random.Range(1, takes + 1));
    }

    //-- TODO 3d sounds (lizard noise), hook volume up to the pause menu
}
