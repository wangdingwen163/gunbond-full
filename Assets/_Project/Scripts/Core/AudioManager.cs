using UnityEngine;

/// <summary>
/// 音频总线 + 音效池。
///
/// 存在的第一个理由：原来 4 处用的是 <c>AudioSource.PlayClipAtPoint</c> ——
/// 每发子弹/每次爆炸都会**新建一个 GameObject 再销毁**，是实打实的 GC 尖峰。
/// 这里改成一个固定大小的池，循环复用。
///
/// 第二个理由：场景里的 BGM(「music」) 之前音量写死在 0.255，现在由设置里的
/// MusicVolume 驱动，并跟着存档走。
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager instance;

    public static float MusicVolume = 0.55f;
    public static float SfxVolume   = 1f;

    const int PoolSize = 8;

    AudioSource musicSource;
    AudioSource[] sfxPool;
    int sfxCurser;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBoot()
    {
        EnsureExists();
    }

    public static void EnsureExists()
    {
        if (instance != null)
            return;
        var go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AudioManager>();
    }

    /// <summary>场景里的 BGM 音源（可能为 null）</summary>
    public static AudioSource Music
    {
        get { return instance != null ? instance.musicSource : null; }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        LoadVolumes();
        BuildSfxPool();
        BindMusic();
    }

    void LoadVolumes()
    {
        SaveData d = SaveSystem.Data;
        MusicVolume = Mathf.Clamp01(d.musicVolume);
        SfxVolume   = Mathf.Clamp01(d.sfxVolume);
    }

    void BuildSfxPool()
    {
        sfxPool = new AudioSource[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            var go = new GameObject("SFX" + i);
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.volume = 1f;
            sfxPool[i] = s;
        }
        Debug.Log("[AudioManager] 音效池 = " + PoolSize);
    }

    void BindMusic()
    {
        if (musicSource != null)
            return;

        AudioSource[] all = FindObjectsOfType<AudioSource>();
        // 优先找名字里带 music 的循环音源
        for (int i = 0; i < all.Length; i++)
            if (all[i].loop && all[i].clip != null &&
                all[i].gameObject.name.ToLowerInvariant().Contains("music"))
            { musicSource = all[i]; break; }

        if (musicSource == null)
            for (int i = 0; i < all.Length; i++)
                if (all[i].loop && all[i].gameObject.name.ToLowerInvariant().Contains("music"))
                { musicSource = all[i]; break; }

        if (musicSource != null)
        {
            musicSource.volume = MusicVolume;
            Debug.Log("[AudioManager] 绑定 BGM = " + musicSource.gameObject.name
                      + "  音量 " + MusicVolume);
        }
    }

    void Update()
    {
        if (musicSource == null)
            BindMusic();
    }

    // ------------------------------------------------------------------ 音量
    public static void SetMusicVolume(float v)
    {
        MusicVolume = Mathf.Clamp01(v);
        if (instance != null && instance.musicSource != null)
            instance.musicSource.volume = MusicVolume;
        SaveSystem.Data.musicVolume = MusicVolume;
        SaveSystem.MarkDirty();
    }

    public static void SetSfxVolume(float v)
    {
        SfxVolume = Mathf.Clamp01(v);
        SaveSystem.Data.sfxVolume = SfxVolume;
        SaveSystem.MarkDirty();
    }

    // ------------------------------------------------------------------ 播放
    /// <summary>2D 音效（枪声、UI）</summary>
    public static void PlayOneShot(AudioClip clip, float volume = 1f)
    {
        AudioSource s = Acquire();
        if (s == null || clip == null)
            return;
        s.transform.position = Vector3.zero;
        s.PlayOneShot(clip, Mathf.Clamp01(volume) * SfxVolume);
    }

    /// <summary>3D 定位音效（爆炸）—— 替代 AudioSource.PlayClipAtPoint</summary>
    public static void PlayOneShotAt(AudioClip clip, Vector3 position, float volume = 1f)
    {
        AudioSource s = Acquire();
        if (s == null || clip == null)
            return;
        s.transform.position = position;
        s.PlayOneShot(clip, Mathf.Clamp01(volume) * SfxVolume);
    }

    static AudioSource Acquire()
    {
        if (instance == null)
            return null;
        if (instance.sfxPool == null || instance.sfxPool.Length == 0)
            instance.BuildSfxPool();

        AudioSource[] pool = instance.sfxPool;
        // 先找空闲的，找不到就轮转（最老的那个）
        for (int i = 0; i < pool.Length; i++)
        {
            AudioSource s = pool[(instance.sfxCurser + i) % pool.Length];
            if (s != null && !s.isPlaying)
            {
                instance.sfxCurser = (instance.sfxCurser + i + 1) % pool.Length;
                return s;
            }
        }

        AudioSource fallback = pool[instance.sfxCurser];
        instance.sfxCurser = (instance.sfxCurser + 1) % pool.Length;
        return fallback;
    }
}
