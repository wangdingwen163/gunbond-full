using System;
using UnityEngine;

public enum GameState
{
    Boot,
    Menu,
    Playing,
    Paused,
    GameOver
}

/// <summary>
/// 游戏状态机。**不改动现有 UI 代码**，状态从既有信号推导出来：
///   PlayerHealth.ispd        -> GameOver
///   Time.timeScale &lt;= 0      -> Paused（有面板开着）
///   UpgradeManager 已选枪     -> Playing
///   否则                      -> Menu
/// 后续（P3/P4）菜单、结算、解锁都可以直接订阅 <see cref="StateChanged"/>。
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager instance;
    public static GameState State { get; private set; } = GameState.Boot;

    /// <summary>状态变化事件（订阅方自己判重）</summary>
    public static event Action<GameState> StateChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
        State = GameState.Boot;
        StateChanged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBoot()
    {
        ApplyPerfSettings();
        EnsureExists();
    }

    /// <summary>帧率上限（想改只改这里）</summary>
    public const int TargetFps = 60;

    /// <summary>【R3 2026-10-23】P3 收尾：帧率上限 + Release 不写栈。
    ///   Release 下 Log/Warning 只留内容不留堆栈（试玩日志回收体积小一半）；
    ///   Error/Exception 保留 ScriptOnly 堆栈，定位问题够用。</summary>
    static void ApplyPerfSettings()
    {
        // 【2026-11-15 修】vSyncCount != 0 时 Application.targetFrameRate 会被 Unity **完全忽略**。
        //   实测 Release 包（Ultra 档 vSyncCount=1，且实测驱动下 vSync 不起作用）：
        //   菜单 830~1285 FPS、战斗最低 521 FPS，p50 帧时 1.2ms —— 限帧从未生效过，显卡满载。
        //   后果：笔记本发热 / 风扇狂转 / 电池掉得快。
        //   必须先关 vSync，再锁帧；顺序反过来无效。
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = TargetFps;
        if (Application.isEditor) return;
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
        Application.SetStackTraceLogType(LogType.Assert, StackTraceLogType.None);
        Application.SetStackTraceLogType(LogType.Error, StackTraceLogType.ScriptOnly);
        Application.SetStackTraceLogType(LogType.Exception, StackTraceLogType.ScriptOnly);
    }

    public static void EnsureExists()
    {
        if (instance != null)
            return;
        var go = new GameObject("GameManager");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameManager>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        Debug.Log("[GameManager] 就绪");
    }

    void Update()
    {
        SetState(Derive());
    }

    static GameState Derive()
    {
        PlayerHealth p = FindObjectOfType<PlayerHealth>();
        if (p != null && p.ispd)
            return GameState.GameOver;

        if (Time.timeScale <= 0f)
            return GameState.Paused;

        if (UpgradeManager.instance != null && UpgradeManager.instance.selectedGun >= 0)
            return GameState.Playing;

        return GameState.Menu;
    }

    void SetState(GameState next)
    {
        if (next == State)
            return;

        GameState prev = State;
        State = next;

        Debug.Log("[GameManager] " + prev + " -> " + next);

        Action<GameState> h = StateChanged;
        if (h != null)
        {
            try { h(next); }
            catch (Exception e) { Debug.LogError("[GameManager] StateChanged 回调异常: " + e); }
        }
    }

    /// <summary>击杀敌人时调用（EnemyHealth 死亡处）</summary>
    public static void NotifyKill()
    {
        SaveData d = SaveSystem.Data;
        d.totalKills++;
        SaveSystem.MarkDirty();
    }

    /// <summary>一局结束时记成绩（结算面板接进来后调用）</summary>
    public static void ReportScore(int score)
    {
        SaveData d = SaveSystem.Data;
        if (score > d.bestScore)
            d.bestScore = score;
        SaveSystem.MarkDirty();
    }

    /// <summary>【v0.2gh8 · P3】局数统一由 MetaProgress 记（真正的开局 +1 会重复计数），
    ///   这里保留方法只为兼容旧调用，不再改任何计数。</summary>
    public void ResetRun() { }
}
