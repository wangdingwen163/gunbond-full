using UnityEngine;

/// <summary>
/// 【S5-4】BGM 调度：**菜单/结算** 与 **战斗** 两首循环曲交叉淡入淡出切换。
///
/// 曲目为自制程序化合成（`Assets/Resources/GUNBOND/BGM_{Menu,Battle}.wav`，零授权义务）。
/// 状态来源：<see cref="GameManager.State"/>（Menu/Boot/GameOver → 菜单曲；Playing → 战斗曲；Paused 保持不变）。
/// 音量：统一由 <see cref="AudioManager.MusicVolume"/>（设置面板的「音乐」滑杆）驱动，乘上自身的淡入淡出系数。
///
/// 复用场景里已有的 `music` 音源（没有才自建，且自建的名字也叫 music，方便 AudioManager 绑定）。
/// </summary>
public class BgmDirector : MonoBehaviour
{
    public static BgmDirector instance;

    const string MenuPath = "GUNBOND/BGM_Menu";
    const string BattlePath = "GUNBOND/BGM_Battle";
    /// <summary>【P4-7】首领战曲：140BPM / A 小调 + 和声小调，27.43s 无缝循环。
    ///   原来打首领还在放普通战斗曲，紧张感没有升级。</summary>
    const string BossPath = "GUNBOND/BGM_Boss";
    /// <summary>【P4-7】深层曲：L3/L4 用。108BPM A 弗里吉亚，低音踏板 + 金属敲击 + 钟声，
    ///   中高频占比 39%（刻意做进可闻区，避免又在笔电喇叭上等于静音）。35.56s 无缝循环。</summary>
    const string DeepPath = "GUNBOND/BGM_Deep";
    /// <summary>【P2.5-79】BGM 响度补偿。
    ///   实测：BGM_Battle 整体 RMS = −19.0 dBFS、BGM_Menu = −23.0 dBFS；MusicVolume 默认 0.55(−5.2 dB)
    ///   ⇒ 有效 −24.2 / −28.2 dBFS，比开火(−13)/爆炸(−11) 低太多 ⇒ 鼎文反馈「BGM 音量小」。
    ///   1.8× = +5.1 dB ⇒ 有效 ≈ −19.1 / −23.1 dBFS。峰值仍只有 −6.1 dBFS，不会削波。
    ///   注意：游戏里目前没有「音乐」滑杆，MusicVolume 只能靠存档默认值 ⇒ 这一档必须写死。</summary>
    public const float MusicBoost = 1.8f;

    const float FadeOutSec = 0.45f;
    const float FadeInSec = 0.9f;

    AudioClip menuClip, battleClip, bossClip, deepClip;
    AudioSource src;
    bool inited;
    int curTrack;        // 0 菜单 / 1 战斗 / 2 首领 / 3 深层
    int loggedWant = -1;                  // 诊断：上次记录的目标轨
    GameState loggedState = GameState.Boot;
    bool loggedLdNull;
    int wantTrack;
    float fade;
    int phase;          // 0 稳态 / 1 淡出 / 2 淡入

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { Ensure(); }

    public static void Ensure()
    {
        if (instance != null) return;
        var go = new GameObject("BgmDirector");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<BgmDirector>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        menuClip = Resources.Load<AudioClip>(MenuPath);
        battleClip = Resources.Load<AudioClip>(BattlePath);
        bossClip = Resources.Load<AudioClip>(BossPath);
        deepClip = Resources.Load<AudioClip>(DeepPath);
        Debug.Log("[BgmDirector] menu=" + (menuClip != null ? menuClip.name : "null")
                  + " battle=" + (battleClip != null ? battleClip.name : "null")
                  + " boss=" + (bossClip != null ? bossClip.name : "null")
                  + " deep=" + (deepClip != null ? deepClip.name : "null"));
    }

    /// <summary>优先复用 AudioManager 绑定的 music 音源；没有就用场景里 loop 的 music；再没有才自建</summary>
    AudioSource Resolve()
    {
        if (src != null) return src;

        AudioSource m = AudioManager.Music;
        if (m != null) { src = m; return src; }

        AudioSource[] all = FindObjectsOfType<AudioSource>();
        for (int i = 0; i < all.Length; i++)
        {
            AudioSource a = all[i];
            if (a != null && a.loop && a.gameObject.name.ToLowerInvariant().Contains("music"))
            { src = a; return src; }
        }

        var go = new GameObject("music");
        go.transform.SetParent(transform, false);
        src = go.AddComponent<AudioSource>();
        src.playOnAwake = false; src.loop = true; src.spatialBlend = 0f; src.volume = 0f;
        return src;
    }

    AudioClip ClipOf(int t)
    {
        if (t == 3) return deepClip;
        if (t == 2) return bossClip;
        if (t == 1) return battleClip;
        return menuClip;
    }

    static string TrackName(int t)
    {
        if (t == 3) return "深层";
        if (t == 2) return "首领";
        return t == 1 ? "战斗" : "菜单";
    }

    void Update()
    {
        AudioSource s = Resolve();
        if (s == null) return;

        if (!inited)
        {
            inited = true;
            s.loop = true;
            if (s.isPlaying && s.clip != menuClip) s.Stop();
            if (menuClip != null) { s.clip = menuClip; s.volume = 0f; s.Play(); }
            curTrack = 0; wantTrack = 0; fade = 0f; phase = 2;
            Debug.Log("[BgmDirector] 起始曲目 = " + (menuClip != null ? menuClip.name : "null"));
        }
        if (s.clip == null) return;

        // 【P4-7】三态：菜单 / 战斗 / 首领。首领判定看 LevelDirector 的 Phase.Boss
        GameState st = GameManager.State;
        if (st == GameState.Playing)
        {
            LevelDirector ld = LevelDirector.instance;
            if (ld != null && ld.CurrentPhase == LevelDirector.Phase.Boss) wantTrack = 2;
            else if (ld != null && (ld.WaveLevel == 3 || ld.WaveLevel == 4)) wantTrack = 3;   // 深层
            else wantTrack = 1;
        }
        else if (st == GameState.Menu || st == GameState.Boot || st == GameState.GameOver) wantTrack = 0;
        else wantTrack = curTrack;     // Paused：保持当前曲目，不切

        // 【诊断·2026-11-01】决策变了就打一行：能直接看出是 ld 为空、还是 waveLevel 不对
        bool ldNull = LevelDirector.instance == null;
        int wl = ldNull ? -1 : LevelDirector.instance.WaveLevel;
        if (wantTrack != loggedWant || st != loggedState || ldNull != loggedLdNull)
        {
            loggedWant = wantTrack; loggedState = st; loggedLdNull = ldNull;
            Debug.Log("[BgmDirector] 目标=" + TrackName(wantTrack) + " state=" + st
                      + " waveLevel=" + wl + " ldNull=" + ldNull);
        }

        float dt = Time.unscaledDeltaTime;
        if (phase == 0 && wantTrack != curTrack) phase = 1;

        if (phase == 1)
        {
            fade -= dt / FadeOutSec;
            if (fade <= 0f)
            {
                fade = 0f; phase = 2;
                curTrack = wantTrack;
                AudioClip c = ClipOf(curTrack);
                if (c != null) { s.clip = c; s.Play(); }
                Debug.Log("[BgmDirector] 切到 " + TrackName(curTrack) + " 曲目");
            }
        }
        else if (phase == 2)
        {
            fade += dt / FadeInSec;
            if (fade >= 1f) { fade = 1f; phase = 0; }
        }

        s.volume = AudioManager.MusicVolume * fade * MusicBoost;   // 【P2.5-79】+5.1 dB

        // 【自愈·2026-11-01】外部把音乐停掉了（切场景 / 别的系统 Stop）→ 重播当前轨。
        //   否则 BgmDirector 以为还在放，一直静音到下一次换轨（实测：L4/L5 没音乐）。
        if (phase == 0 && !s.isPlaying)
        {
            AudioClip again = ClipOf(curTrack);
            if (again != null)
            {
                s.clip = again;
                s.Play();
                Debug.Log("[BgmDirector] 音乐被打断，重播 " + TrackName(curTrack));
            }
        }
    }
}
