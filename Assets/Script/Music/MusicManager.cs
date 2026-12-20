using UnityEngine;

public class MusicManager : MonoBehaviour
{
    private const float MinSfxPitch = 0.92f;
    private const float MaxSfxPitch = 1.08f;

    public static MusicManager instance;

    public bool issound;
    public bool ismusic;

    private AudioSource[] sources;

    void Awake()
    {
        instance = this;
        var count = transform.childCount;
        sources = new AudioSource[count];
        for (var i = 0; i < count; i++)
            sources[i] = transform.GetChild(i).GetComponent<AudioSource>();
    }

    void Start()
    {
        ConfigureMusicLoop(2);
        ConfigureMusicLoop(5);

        issound = PlayerPrefs.GetFloat("Sound") != 0;
        ismusic = PlayerPrefs.GetFloat("Music") != 0;
    }

    private AudioSource Source(int index)
    {
        if (sources != null && index >= 0 && index < sources.Length)
            return sources[index];
        return index >= 0 && index < transform.childCount ? transform.GetChild(index).GetComponent<AudioSource>() : null;
    }

    public void GunTank()
    {
        if (!issound)
            PlayVaried(0);
    }

    public void ExplosionTank()
    {
        if (!issound)
            PlayVaried(1);
    }

    private void PlayVaried(int index)
    {
        var source = Source(index);
        if (source == null)
            return;
        source.pitch = Random.Range(MinSfxPitch, MaxSfxPitch);
        if (source.clip != null)
            source.PlayOneShot(source.clip);
        else
            source.Play();
    }

    public void InGameTank()
    {
        if (ismusic)
            return;

        var source = Source(2);
        if (source == null)
            return;
        source.loop = true;
        if (!source.isPlaying)
            source.Play();
    }

    public void StopBattleMusic()
    {
        if (ismusic)
            return;
        Source(2)?.Stop();
    }

    public void Victory()
    {
        if (ismusic)
            return;

        StopBattleMusic();
        var source = Source(5);
        if (source == null)
            return;
        source.loop = false;
        if (!source.isPlaying)
            source.Play();
    }

    public void Three()
    {
        if (!issound)
            Source(6)?.Play();
    }

    public void Two()
    {
        if (!issound)
            Source(7)?.Play();
    }

    public void One()
    {
        if (!issound)
            Source(8)?.Play();
    }

    private void ConfigureMusicLoop(int childIndex)
    {
        var source = Source(childIndex);
        if (source != null)
            source.loop = true;
    }
}
