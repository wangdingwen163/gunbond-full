using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 【P2.5 · S5-5】音效库 —— 所有运行期音效的唯一取用入口。
///
/// 为什么要有它：
///   原来每个调用点各自拖 <see cref="AudioClip"/> 引用（武器/敌人/玩家 prefab 上各一处），
///   换一次音效要改十几个 prefab，而且教程音频散落在 prefab 里没人知道。
///   改成「按事件名取」后，**换音效只改这一个资产**（`Assets/Resources/GUNBOND/SoundLibrary.asset`）。
///
/// 约定：事件名 = 文件名去掉 `_<变体号>` 的部分（`SFX_Fire_AR_00.ogg` → `SFX_Fire_AR`）。
/// 生成/刷新走菜单 `Tools ▸ GUNBOND ▸ 音效-生成 SoundLibrary`（见 Editor/P2_5_AudioWire.cs）。
///
/// 回退原则：**库里没有就不出声、由调用点回退到自己原来的 clip** —— 保证「换素材进行中」不会变哑巴。
///
/// 【S5-5c 音量平衡】<see cref="Entry.clipGains"/> 是**每个 clip 一个线性增益**（1 = 不调），
/// 由 Editor/P2_5_AudioBalance.cs 按「50ms 短时 RMS 峰值 → 类别目标 dBFS」实测算出。
/// 为什么不用 entry.volume：一条事件下多个变体响度不同，只在事件级调平不了。
/// </summary>
[CreateAssetMenu(fileName = "SoundLibrary", menuName = "GUNBOND/Sound Library", order = 3)]
public class SoundLibrary : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string id;
        public AudioClip[] clips = new AudioClip[0];
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("每个 clip 的线性增益（1 = 不调）。由 P2_5_AudioBalance 实测写回；长度短于 clips 时缺省 1")]
        public float[] clipGains = new float[0];
        [Tooltip("循环音（如火焰喷射）：由调用点自行控制起停，本库只负责给 clip")]
        public bool loop;
    }

    public List<Entry> entries = new List<Entry>();

    // ---------------- 单例（Resources 载入，懒加载） ----------------
    static SoundLibrary _inst;
    static bool _loaded;
    public static SoundLibrary Instance
    {
        get
        {
            if (!_loaded) { _loaded = true; _inst = Resources.Load<SoundLibrary>("GUNBOND/SoundLibrary"); }
            return _inst;
        }
    }

    Dictionary<string, Entry> _map;
    void BuildMap()
    {
        if (_map != null) return;
        _map = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            if (e == null || string.IsNullOrEmpty(e.id)) continue;
            _map[e.id] = e;
        }
    }

    public static Entry Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        SoundLibrary lib = Instance;
        if (lib == null) return null;
        lib.BuildMap();
        Entry e;
        return lib._map.TryGetValue(id, out e) ? e : null;
    }

    /// <summary>库里有没有这条事件的可用 clip</summary>
    public static bool Has(string id)
    {
        Entry e = Find(id);
        if (e == null || e.clips == null) return false;
        for (int i = 0; i < e.clips.Length; i++) if (e.clips[i] != null) return true;
        return false;
    }

    /// <summary>取一个 clip（多文件时随机挑一个当变体）+ 它自己的线性增益；没有则返回 null</summary>
    public static AudioClip ClipWithGain(string id, out float gain)
    {
        gain = 1f;
        Entry e = Find(id);
        if (e == null || e.clips == null || e.clips.Length == 0) return null;
        int n = e.clips.Length;
        for (int t = 0; t < n; t++)
        {
            int k = UnityEngine.Random.Range(0, n);
            if (e.clips[k] == null) continue;
            if (e.clipGains != null && k < e.clipGains.Length && e.clipGains[k] > 0f)
                gain = e.clipGains[k];
            return e.clips[k];
        }
        return null;
    }

    /// <summary>取一个 clip（多文件时随机挑一个当变体）；没有则返回 null</summary>
    public static AudioClip Clip(string id)
    {
        float g;
        return ClipWithGain(id, out g);
    }

    public static float VolumeOf(string id)
    {
        Entry e = Find(id);
        return e != null ? Mathf.Clamp01(e.volume) : 1f;
    }

    /// <summary>2D 播放（UI / 玩家自身）。返回 false = 库里没有，调用点自己回退</summary>
    public static bool Play(string id, float volMul = 1f)
    {
        float g;
        AudioClip c = ClipWithGain(id, out g);
        if (c == null) return false;
        AudioManager.PlayOneShot(c, VolumeOf(id) * g * Mathf.Clamp01(volMul));
        return true;
    }

    /// <summary>3D 定位播放（爆炸 / 敌人 / 登场）。返回 false = 库里没有</summary>
    public static bool PlayAt(string id, Vector3 pos, float volMul = 1f)
    {
        float g;
        AudioClip c = ClipWithGain(id, out g);
        if (c == null) return false;
        AudioManager.PlayOneShotAt(c, pos, VolumeOf(id) * g * Mathf.Clamp01(volMul));
        return true;
    }

    // ---------------- 【v0.2dk】叠音限制 ----------------
    //
    // 【为什么】火焰枪射速 20 发/秒、单发样本长 0.60s ⇒ 稳态 12 层同响，
    //   即使单发比步枪低 4dB，叠加后（√12 ≈ +10.8dB）反而高 7dB。
    //   这里给一条「固定声道池」：只保留 maxVoices 个 AudioSource 轮换，
    //   再叠一个最小触发间隔。两层一起管，叠音就有硬上限。

    class LimitPool
    {
        public AudioSource[] srcs;
        public int next;
        public float last;
    }

    static readonly System.Collections.Generic.Dictionary<string, LimitPool> limitPools =
        new System.Collections.Generic.Dictionary<string, LimitPool>();

    /// <summary>限流 3D 播放。返回 true 表示「已处理」（含被节流），调用方不要再回退旧 clip。</summary>
    public static bool PlayAtLimited(string id, Vector3 pos, float volMul, float minInterval, int maxVoices)
    {
        float g;
        AudioClip c = ClipWithGain(id, out g);
        if (c == null) return false;

        LimitPool p;
        if (!limitPools.TryGetValue(id, out p) || p == null || p.srcs == null || p.srcs.Length != maxVoices)
        {
            p = BuildPool(id, maxVoices);
            limitPools[id] = p;
        }

        float now = Time.unscaledTime;
        if (now - p.last < minInterval) return true;   // 节流：这发不出声
        p.last = now;

        AudioSource s = p.srcs[p.next];
        p.next = (p.next + 1) % p.srcs.Length;
        s.transform.position = pos;
        s.Stop();                                      // 硬上限：复用最老的一路
        s.volume = VolumeOf(id) * g * Mathf.Clamp01(volMul) * AudioManager.SfxVolume;
        s.PlayOneShot(c, 1f);
        return true;
    }

    static LimitPool BuildPool(string id, int n)
    {
        var go = new GameObject("SFX_Limit_" + id);
        UnityEngine.Object.DontDestroyOnLoad(go);
        var p = new LimitPool { srcs = new AudioSource[Mathf.Max(1, n)] };
        for (int i = 0; i < p.srcs.Length; i++)
        {
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            // 【v0.2dl】必须 2D：枪声是玩家自己的声音，坐标传的是相机位置，
            //   开 spatialBlend=1 会随镜头移动左右摆 → 听众听到“一会左耳一会右耳”。
            a.spatialBlend = 0f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 6f;
            a.maxDistance = 45f;
            p.srcs[i] = a;
        }
        return p;
    }
}
