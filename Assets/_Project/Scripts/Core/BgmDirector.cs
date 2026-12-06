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
    /// <summary>【v0.2cu】当前已接管的音源。场景重载后 AudioManager 会绑到新场景里的 music，
    ///   旧版用一次性 inited 初始化 → 第二局新源 clip 为空 → 整局哑掉（实测：第二局 0 行日志）。</summary>
    AudioSource boundSrc;
    int bindCount;
    bool rebindTested;
    /// <summary>【v0.2cv】首领曲锁存：一旦进入 Boss 阶段就锁住，直到下一个 Prepare（新关/新波）。
    ///   不加锁存时，首领死亡那一瞬 phase 变了 → wantTrack 抖回「战斗」→ 淡出0.45s 里被来回改，
    ///   实战听起来就是「没有压迫曲 / 首领曲听不到」。</summary>
    bool bossLatch;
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
        // 【2026-11-13 · 第 2 批】切曲复验：先确认「深层」曲目真的载入了。
        //   11-01 那次「实测未切换」很可能就是这条资源没载到（ClipOf 返回 null → 切过去是静音）。
        Debug.Log("[BgmDirector] 深层曲 " + (deepClip != null
            ? "已载入（" + deepClip.length.ToString("F1") + "s）"
            : "**缺失** → 切到深层会静音"));
        Debug.Log("[BgmDirector] menu=" + (menuClip != null ? menuClip.name + "(" + menuClip.length.ToString("F1") + "s)" : "null")
                  + " battle=" + (battleClip != null ? battleClip.name + "(" + battleClip.length.ToString("F1") + "s)" : "null")
                  + " boss=" + (bossClip != null ? bossClip.name : "null")
                  + " deep=" + (deepClip != null ? deepClip.name : "null"));

        // 【2026-11-14 · 甲案】不等 Update 的状态机：Awake 就把菜单曲放出来（封面之前）
        PlayMenuNow();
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

    /// <summary>把某个音源接管过来：设循环、换成本轨的 clip、从 0 淡入。
    ///   【v0.2cu】每次音源变化都调用 —— 这是「第二局没音乐 / 不切曲」的根治点。</summary>
    void BindSource(AudioSource s)
    {
        boundSrc = s;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;

        AudioClip c = ClipOf(curTrack);
        if (c == null) c = menuClip;
        if (c == null) return;

        s.clip = c;
        s.volume = 0f;
        s.Play();
        fade = 0f;
        phase = 2;              // 直接进淡入
        bindCount++;
        Debug.Log("[BgmDirector] 接管音源 " + s.gameObject.name + " → " + c.name
                  + "（第 " + bindCount + " 次绑定）");
    }

    /// <summary>【2026-11-14 · 甲案】菜单曲「前置」：封面一出现就必须**已经在响且是满音量**。
    ///   原来的路径是 Update → BindSource（volume=0）→ 0.9s 淡入：
    ///   玩家进封面头 1 秒听到的是爬升中的极轻声音，很容易判定成「没有菜单曲」。
    ///   这里直接起播、音量一步到位，并把 fade/duck 置满（不走淡入）。</summary>
    public static void PlayMenuNow()
    {
        if (instance == null) return;
        instance.curTrack = 0;
        instance.wantTrack = 0;
        instance.loggedWant = 0;
        instance.fade = 1f;
        instance.phase = 0;
        duckWant = 1f;   // static 字段，不能走实例引用
        duck = 1f;

        AudioSource s = instance.Resolve();
        if (s == null) return;
        AudioClip c = instance.ClipOf(0);
        if (c == null) { Debug.Log("[BgmDirector] 菜单曲缺失 → 封面前置失败"); return; }

        instance.boundSrc = s;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.mute = false;
        s.clip = c;
        s.volume = Mathf.Clamp01(AudioManager.MusicVolume * MusicBoost);
        s.Play();
        Debug.Log("[BgmDirector] 菜单曲立即起播（封面前置）：" + c.name + "(" + c.length.ToString("F1")
                  + "s) 音量=" + s.volume.ToString("F2") + " frame=" + Time.frameCount);
    }

    /// <summary>【v0.2cw】新一局开始调用：把首领曲锁存放下。
    ///   不加这个，通关回封面再开一局会继续放首领曲（日志实测：waveLevel=1 时仍是「目标=首领」）。</summary>
    public static void ResetBossLatch()
    {
        if (instance != null) instance.bossLatch = false;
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

    // 【2026-11-13】duck 参数：面板打开时压到 50%，0.25s 内过渡（不做硬切）
    public const float DuckTarget = 0.5f;
    public const float DuckFadeSec = 0.25f;
    static float duck = 1f;
    static float duckWant = 1f;

    static bool AnyPanelOpen()
    {
        if (PauseMenu.isOpen) return true;
        if (GunSelectUI.IsShowing) return true;
        if (BuffRuntime.uiOpen) return true;
        if (IntermissionUI.IsOpen) return true;
        if (ResultScreenUI.isOpen) return true;
        if (CodexUI.IsShowing) return true;
        if (ArmoryUI.isOpen) return true;
        return false;
    }

    void Update()
    {
        AudioSource s = Resolve();
        if (s == null) return;

        // 【自测·GB_BGMREBIND=1】模拟「换场景后 AudioManager 绑到一个新的空音源」——
        //   旧版就是在这里永久早退（第二局整局哑掉）。打开后 12s 把音源换掉，看能不能自己接管。
        if (!rebindTested && System.Environment.GetEnvironmentVariable("GB_BGMREBIND") == "1"
            && Time.realtimeSinceStartup > 12f)
        {
            rebindTested = true;
            var go = new GameObject("music_probe");
            var ns = go.AddComponent<AudioSource>();
            ns.playOnAwake = false; ns.loop = true; ns.spatialBlend = 0f;
            src = ns;
            boundSrc = null;
            Debug.Log("[BgmDirector] 自测：音源已换成新的空 AudioSource（模拟换场景）");
            s = ns;
        }

        // 【v0.2cu】音源换人（首帧 / 换场景 / AudioManager 重新绑定）= 立刻接管。
        //   绝不能像旧版那样「初始化只做一次」：第二局的 music 是一个全新的 AudioSource，
        //   clip 为空 ⇒ 旧版在下面的 `if (s.clip == null) return;` 处整局早退，连诊断日志都不打。
        if (s != boundSrc) BindSource(s);
        if (s.clip == null)
        {
            BindSource(s);          // 再兜一次：clip 被外部清了
            if (s.clip == null) return;
        }

        // 【P4-7】三态：菜单 / 战斗 / 首领。首领判定看 LevelDirector 的 Phase.Boss
        GameState st = GameManager.State;
        if (st == GameState.Playing)
        {
            LevelDirector ld = LevelDirector.instance;
            if (ld != null)
            {
                if (ld.CurrentPhase == LevelDirector.Phase.Boss) bossLatch = true;
                else if (ld.CurrentPhase == LevelDirector.Phase.Prepare) bossLatch = false;   // 新一波/新一关

                if (bossLatch) wantTrack = 2;                                          // 首领
                else if (ld.WaveLevel >= 3) wantTrack = 3;                             // 深层（L3/L4/L5）
                else wantTrack = 1;                                                     // 战斗（L1/L2）
            }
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

        // 【2026-11-13 · 第 1 批】面板期间 duck：任何全屏面板打开时 BGM 降到 50%，
        //   否则枪声（尤其 0.2s 的短瞬态）会被音乐盖住 —— 鼎文原话「背景音几乎掩盖了改过的声音」。
        //   日志只在「目标切换」时打一行，不按过渡步打 —— 否则 0.25s 里刷十几行（实测刷屏）
        float want = AnyPanelOpen() ? DuckTarget : 1f;
        if (!Mathf.Approximately(want, duckWant))
        {
            duckWant = want;
            Debug.Log("[BGM] duck 目标 → " + duck.ToString("F2") + " → " + want.ToString("F2")
                + (want < 1f ? "（面板打开）" : "（恢复）"));
        }
        duck = Mathf.MoveTowards(duck, want, Time.unscaledDeltaTime / DuckFadeSec);

        s.volume = Mathf.Clamp01(AudioManager.MusicVolume * fade * MusicBoost * duck);   // 【P2.5-79】+5.1 dB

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
