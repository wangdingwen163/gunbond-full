using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>【P3-7 治根 · A/H1/H2】弹药枯竭危机窗口（2026-10-12 与鼎文定案）。
///
/// 背景：材料 = 子弹 = 融合货币。见底后原来**既不死也不结束** —— 循环不闭合。
/// 本组件把「枯竭」变成**有时限、可自救、有明确结局**的危机：
///   进入（料 &lt;= triggerMat）：加压刷怪 + HUD 告警 + 倒计时
///   自救 ① 保底弱射击（WeaponRuntime 的 ShootWeak）击杀 &gt;= escapeKills 只 =&gt; +escapeAmmo 料
///   自救 ② 以血换弹（H2，本组件）
///   自救 ③ 枯竭期**免扣融合一次**（H1，走 UpgradeManager）
///   失败：窗口结束仍为 0 =&gt; 结算屏「弹药耗尽」
///
/// 计时用 **unscaledTime**：融合面板会把 timeScale 归零，但窗口照走（不许靠开面板拖时间）。
/// 唯一例外：**暂停菜单打开时窗口停走**（那是出局菜单，不是游戏内动作）。</summary>
public class FamineGuard : MonoBehaviour
{
    public static FamineGuard instance;
    public static bool isFamine;   // LevelDirector / HUD 读它
    /// <summary>【M4 · 成就】本局以血换弹次数（ACH_BLOOD_SWAP_3）。</summary>
    public static int swapsThisRun;
    // 【P5 · 2026-11-23】弱射击杀计数：“击杀 5 只脱险”只认弱射，
    //   否则进窗时还有 3~5 料（=30~50 发正常子弹），一扫就满，出口免费。
    public static int weakKillsThisRun;
    public static void NoteWeakKill() { weakKillsThisRun++; }
    public static void ResetRunStats() { swapsThisRun = 0; weakKillsThisRun = 0; }

    [Header("开关")]
    public bool enabledGuard = true;

    [Header("触发与窗口")]
    public float triggerMat = 0f;         // 料 <= 此值进入枯竭
    // 【P6 · 2026-11-23】triggerMat 从 5 改回 0：
    //   料=3~5 时进窗，玩家还能开正常枪（今天一局 40 杀、弱射 0 发），
    //   而出口只认弱射击杀 ⇒ 这个窗口注定无解。只有真没子弹才自洽。
    public float windowSeconds = 25f;     // 求生窗口（unscaled 秒）
    public int escapeKills = 5;           // 窗口内击杀这么多只 => 脱险
    public int escapeAmmo = 15;           // 脱险补给

    [Header("加压")]
    public float spawnPressureMul = 0.7f; // 枯竭期刷怪提速（交给 LevelDirector）
    public int fodderOnEnter = 0;         // 进入时场上若没敌人，立刻补几只杂兵

    [Header("以血换弹（H2）")]
    public KeyCode bloodKey = KeyCode.Q;
    public int bloodCost = 20;
    public int bloodAmmo = 15;
    public int bloodMaxUses = 2;

    [Header("枯竭期免扣融合（H1）")]
    public int freeFusionAmmo = 0;        // 【P0】只免一次融合价（【B5】现 50，见 EconomyTuning），不再白送料（否则 Y 永远碾压 X）

    [Header("HUD")]
    public int hudSortingOrder = 40;      // 嵌套在主画布内：压主 HUD(0)、在弹窗之下

    // 【B · 2026-11-23】波间 / 开波准备期不开窗：那 1~3 秒内必到补给，窗口注定被秒关。
    //   只在本波真正打了 minFightSeconds 以后才允许进入。
    public float minFightSeconds = 5f;
    float fightingSince = -1f;            // 本波连续 Fighting/Boss 的起点（-1 = 不在战斗中）
    bool wasFighting;
    Image bgImage;                        // 弹窗底板，用来做呼吸提醒

    // 【P0 · 2026-11-23】迟滞带：进 ≤triggerMat（且持续 enterHoldSeconds），出 ≥recoverMat。
    //   原来进 5 / 出 6，宽带只有 1 点 ⇒ 杀 2 只就自动脱险，7 杀目标形同虚设。
    public float recoverMat = 18f;        // 退出线：18 料 ≈ AR 一整波的弹药量
    public float enterHoldSeconds = 2f;   // 要连续低料这么久才算真穷（防抖）
    float lowSince = -1f;                 // 连续低料的起点（-1 = 不低）
    float pauseAt = -1f;                  // 【P5】暂停起点（unscaled），用来把暂停时长补回窗口

    bool active;
    float windowEnd;
    int killsAtEnter;
    int weakKillsAtEnter;   // 【P5】进窗时的弱射击杀基线
    int bloodUses;
    bool freeFusionUsed;
    bool defeatSent;

    Font font;
    Sprite white;
    GameObject hudRoot;
    Text titleText;
    Text subText;

    /// <summary>全过程记录（无头试玩由 harness 取出来看）。</summary>
    [System.NonSerialized] public List<string> trace = new List<string>();

    public bool IsActive { get { return active; } }
    public bool FreeFusionAvailable { get { return active && !freeFusionUsed; } }
    public int BloodUsesLeft { get { return Mathf.Max(0, bloodMaxUses - bloodUses); } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; isFamine = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("FamineGuard");
        go.AddComponent<FamineGuard>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
    }

    void Update()
    {
        if (!enabledGuard) return;
        if (defeatSent) return;

        // 结算屏开了 => 这一局已经结束，枯竭状态必须收干净
        if (ResultScreenUI.isOpen)
        {
            if (active) Exit("结算", "结算屏已开");
            return;
        }
        // 暂停 / 任何冻结（选枪、休整、结算前过渡…）：窗口停走，但不结束枯竭。
        // 【v0.2gh8 · P2】旧版只认 PauseMenu ⇒ 选枪面板（PauseHub + timeScale=0）冻结的 2.6s
        //   仍被 unscaled 时钟吃掉，实测剩 2.6s 却被判「弹药耗尽」。
        bool frozen = PauseMenu.isOpen || Time.timeScale <= 0.0001f;
        if (frozen)
        {
            if (pauseAt < 0f) pauseAt = Time.unscaledTime;
            if (active) RefreshHud();
            return;
        }
        // 【P5 · 2026-11-23】上面只是“不检查”，但 windowEnd 用的是 unscaled ⇒ 暂停时钟照走。
        //   实测：25s 窗口只走了 7.9s 就判负，差额 17.1s 正好是暂停累计。
        //   恢复时把这段补回去，“暂停停走”才真的成立。
        if (pauseAt >= 0f)
        {
            float paused = Time.unscaledTime - pauseAt;
            pauseAt = -1f;
            if (active && paused > 0.01f)
            {
                windowEnd += paused;
                Trace("暂停补时 " + paused.ToString("F1") + "s -> 剩 "
                    + Mathf.Max(0, Mathf.CeilToInt(windowEnd - Time.unscaledTime)) + "s");
            }
        }

        float m = (float)MaterialWallet.mat;

        // 【B】记「本波已经真正打了多久」：只统计连续的 Fighting / Boss 阶段
        var ldNow = LevelDirector.instance;
        bool fightingNow = ldNow != null
            && (ldNow.CurrentPhase == LevelDirector.Phase.Fighting || ldNow.CurrentPhase == LevelDirector.Phase.Boss);
        if (fightingNow && !wasFighting) fightingSince = Time.time;
        else if (!fightingNow) fightingSince = -1f;
        wasFighting = fightingNow;

        // 【P0】低料计时：连续低于阈值才算真穷
        // 【v0.2gh9 · P4】「低料」不能只看料==0。加了开火门控后，料停在 1 而枪一发要 1.44 时
        //   玩家已经打不出正常枪（全程弱射），但料永远到不了 0 ⇒ 枯竭窗口永不触发
        //   （实测整局见底 0 次、最紧 1、FAMINE 0 行，玩家以为「以血换弹」被删了）。
        //   改成「料 <= triggerMat 或付不起当前枪一发」——这才是真正的「见底」。
        bool lowNow = m <= triggerMat || WeaponRuntime.weakNow;
        if (lowNow) { if (lowSince < 0f) lowSince = Time.time; }
        else lowSince = -1f;

        if (!active)
        {
            if (lowNow && CanEnter()) Enter();
            return;
        }

        if (m >= EconomyTuning.RecoverMat) { Exit("回料", "现有 " + (long)MaterialWallet.mat); return; }   // 【M15】

        // 【P5】只认弱射击杀。triggerMat=0 之后，进窗必然处于弱射状态，
        //   所以这个口径与进窗条件自洽（不再出现“还有料却不计数”）。
        int got = weakKillsThisRun - weakKillsAtEnter;
        if (got >= Mathf.Max(1, escapeKills)) { Grant(escapeAmmo, "求生击杀"); Exit("自救成功", "弱射击杀 " + got + " 只"); return; }

        if (Time.unscaledTime >= windowEnd) { Defeat(); return; }

        if (BloodUsesLeft > 0 && InputHub.Down(GameAction.BloodSwap)) TryBloodSwap();

        RefreshHud();
    }

    bool CanEnter()
    {
        if (GameManager.State != GameState.Playing) return false;
        // 【B · 2026-11-23】波间空档不开窗：那里 1~3 秒后就有开波补给，
        //   窗口永远活不过 3 秒（实测 0.2 / 3.0 / 3.0 秒）。只在本波真打了一段才算真穷。
        if (fightingSince < 0f) return false;
        if (Time.time - fightingSince < minFightSeconds) return false;
        // 【P0】连续低料不到 enterHoldSeconds 不开窗（刚融合掉到 5 那种一闪就过）
        if (lowSince < 0f) return false;
        if (Time.time - lowSince < enterHoldSeconds) return false;
        if (CoverUI.IsShowing || GunSelectUI.IsShowing || BuffRuntime.uiOpen) return false;
        if (LevelDirector.instance == null) return false;
        return FindObjectOfType<PlayerHealth>() != null;
    }

    static int Kills() { return ScoreBoard.scroes / 10; }

    void Enter()
    {
        active = true;
        isFamine = true;
        AmmoProbe.Famine(true, MaterialWallet.mat);
        killsAtEnter = Kills();
        weakKillsAtEnter = weakKillsThisRun;
        windowEnd = Time.unscaledTime + Mathf.Max(3f, windowSeconds);
        bloodUses = 0;

        if (LevelDirector.instance != null)
        {
            // 【P3 · 2026-11-23】允许 <1：枯竭期是“油尽”，不是“刷怪加速”。
            //   旧写 Max(1f,..) 把 0.7 钳成 1.0 ⇒ 减压永远生效不了。
            LevelDirector.instance.spawnRateMul = Mathf.Clamp(spawnPressureMul, 0.25f, 4f);
            // 场上没敌人 => 自救条件不可达，必须先放几只杂兵
            if (fodderOnEnter > 0 && LevelDirector.instance.AliveEnemies() <= 0)
                LevelDirector.instance.SpawnFodder(fodderOnEnter);
        }

        UiSfx.Open();
        Trace("=== 弹药枯竭 === 窗口 " + windowSeconds.ToString("F0") + "s ｜ 目标：击杀 " + escapeKills
            + " 只（只算弱射）｜ 料恢复 " + EconomyTuning.RecoverMat.ToString("F0") + " 也脱险 ｜ "   // 【M15】
            + Bindings.LabelOf(GameAction.BloodSwap) + " 以血换弹（剩 " + BloodUsesLeft + " 次，按下即脱险）｜ "
            + Bindings.LabelOf(GameAction.Fusion) + " 免扣融合一次"
            + " ｜ 场上敌人 " + (LevelDirector.instance != null ? LevelDirector.instance.AliveEnemies() : -1));
        BuildHud();
        ShowSwapTipOnce();
        RefreshHud();
    }

    void Exit(string why, string detail)
    {
        active = false;
        AmmoProbe.Famine(false, MaterialWallet.mat);
        isFamine = false;
        if (LevelDirector.instance != null) LevelDirector.instance.spawnRateMul = 1f;
        HideHud();
        UiSfx.Close();
        Trace("=== 脱险（" + why + "）：" + detail + " ===");
    }

    void Defeat()
    {
        // 【P5】已结算就不再判负（防同一帧内先阵亡后判负）
        if (defeatSent || ResultScreenUI.isOpen) return;
        defeatSent = true;
        AmmoProbe.Famine(false, MaterialWallet.mat);
        active = false;
        isFamine = false;
        HideHud();
        if (LevelDirector.instance != null)
        {
            LevelDirector.instance.spawnRateMul = 1f;
            LevelDirector.instance.ForceDefeat("弹药耗尽");
        }
        Trace("=== 弹药耗尽 -> 判负 ===");
    }

    void Grant(int amount, string why)
    {
        if (amount <= 0) return;
        MaterialWallet.mat += amount;
        Trace("补给 +" + amount + " 料（" + why + "）-> 现有 " + (long)MaterialWallet.mat);
    }

    /// <summary>【H2】以血换弹。public：HUD 按钮 / 无头验收都能直接调。</summary>
    public bool TryBloodSwap()
    {
        if (!active || BloodUsesLeft <= 0) return false;
        PlayerHealth ph = FindObjectOfType<PlayerHealth>();
        if (ph == null || ph.ispd) return false;
        if (ph.starthealth <= bloodCost)
        {
            Trace("以血换弹失败：血量不足（" + ph.starthealth + " <= " + bloodCost + "）");
            return false;
        }
        int hpBefore = ph.starthealth;
        ph.takedamage(bloodCost);
        bloodUses++;
        swapsThisRun++;
        Grant(bloodAmmo, "以血换弹（HP " + hpBefore + " -> " + ph.starthealth + "，第 " + bloodUses + "/" + bloodMaxUses + " 次）");
        // 【P0】按 X 本身就是一次“花血买时间”的自救 ⇒ 明确脱险，不再等材料越线
        Exit("以血换弹", "HP " + hpBefore + " -> " + ph.starthealth + "，料 " + (long)MaterialWallet.mat);
        return true;
    }

    /// <summary>【H1】枯竭期免扣融合：由 UpgradeManager.SecondSelect 调用。</summary>
    public void ConsumeFreeFusion()
    {
        if (!FreeFusionAvailable) return;
        freeFusionUsed = true;
        if (freeFusionAmmo > 0) Grant(freeFusionAmmo, "枯竭期免扣融合（本局仅一次）");
        else Trace("枯竭期免扣融合（本局仅一次）：只免 " + EconomyTuning.FusionCost + " 料，不额外补料 -> 现有 " + (long)MaterialWallet.mat);
    }

    /// <summary>【A · 2026-11-23】首次枯竭教一次：告诉玩家这个键是要自己按的。只弹一次（PlayerPrefs 记录）。</summary>
    void ShowSwapTipOnce()
    {
        if (PlayerPrefs.GetInt("gunbond.famine.tip", 0) == 1) return;
        PlayerPrefs.SetInt("gunbond.famine.tip", 1);
        PlayerPrefs.Save();
        TipToast.ShowNow(L.T("弹药枯竭：按【{0}】可以拿血换弹，立刻恢复火力（掉 20 血）",
                Bindings.LabelOf(GameAction.BloodSwap)),
            new Color(1f, 0.85f, 0.6f));
    }

    void Trace(string s)
    {
        string line = Time.time.ToString("F1") + "s  " + s;
        trace.Add(line);
        if (trace.Count > 200) trace.RemoveAt(0);
        Debug.Log("[FAMINE] " + line);
    }

    // ==================== HUD ====================
    void BuildHud()
    {
        if (hudRoot != null) return;

        Canvas main = UiScaler.Main();
        var go = new GameObject("FamineHud", typeof(RectTransform));
        go.layer = 5;
        if (main != null)
        {
            // 【P3-9】必须**嵌套在主画布内**：独立根画布会压住主画布里的弹窗
            go.transform.SetParent(main.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
        var canvas = go.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = hudSortingOrder;

        font = CjkFont.Get();
        white = MakeWhiteSprite();

        hudRoot = new GameObject("Banner", typeof(RectTransform));
        hudRoot.layer = 5;
        hudRoot.transform.SetParent(go.transform, false);
        var brt = hudRoot.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.5f, 1f);
        brt.anchorMax = new Vector2(0.5f, 1f);
        brt.pivot = new Vector2(0.5f, 1f);
        brt.anchoredPosition = new Vector2(0f, -150f);
        brt.sizeDelta = new Vector2(1400f, 96f);

        var bg = hudRoot.AddComponent<Image>();
        bg.sprite = white;
        bg.color = new Color(0.45f, 0.10f, 0.06f, 0.86f);
        bg.raycastTarget = false;
        bgImage = bg;

        titleText = MakeLabel(hudRoot.transform, "Title", L.T("弹药枯竭"), 34, FontStyle.Bold,
            new Color(1f, 0.86f, 0.72f), new Vector2(0f, -8f), new Vector2(1200f, 40f));
        subText = MakeLabel(hudRoot.transform, "Sub", "", 22, FontStyle.Normal,
            new Color(1f, 0.94f, 0.86f), new Vector2(0f, -50f), new Vector2(1360f, 34f));

        hudRoot.SetActive(false);
    }

    void RefreshHud()
    {
        if (hudRoot == null) return;
        if (hudRoot.activeSelf != active)
        {
            hudRoot.SetActive(active);
            if (active && hudRoot.transform.parent != null)
                hudRoot.transform.parent.SetAsLastSibling();   // 保证在主画布内最后画
        }
        if (!active || titleText == null) return;

        int left = Mathf.Max(0, Mathf.CeilToInt(windowEnd - Time.unscaledTime));
        int got = Mathf.Max(0, weakKillsThisRun - weakKillsAtEnter);   // 【P5】弱射击杀
        long matNow = (long)MaterialWallet.mat;

        // 【A】按键名必须走 Bindings（手柄 X / 键盘 Q / 可改键）
        // 【P2】同时把“料 x/18”“弱射 n/5”“弱射中”摆出来，玩家才能算账
        string swapLbl = Bindings.LabelOf(GameAction.BloodSwap);
        string fuseLbl = Bindings.LabelOf(GameAction.Fusion);
        // 【i18n-2】这行是运行时逐段拼的，必须按语言分两套（英文语序不同）
        bool en = L.IsEN;
        string sep = en ? "   ·   " : "　｜　";
        string keyPart = BloodUsesLeft > 0
            ? (en ? "Press <b><color=#FFE3A8><size=26>" + swapLbl + "</size></color></b> to reload <b>+15 mat</b> / −20 HP (" + BloodUsesLeft + " left)"
                  : "按 <b><color=#FFE3A8><size=26>" + swapLbl + "</size></color></b> 换弹 <b>+15料</b>/−20血（剩 " + BloodUsesLeft + "）")
            : (en ? "<color=#D8B4A6>Reload used up</color>" : "<color=#D8B4A6>换弹已用完</color>");
        subText.text = keyPart
            + sep + (en ? "Mat " : "料 ") + matNow + "/" + Mathf.RoundToInt(EconomyTuning.RecoverMat)   // 【M15】
            + sep + (en ? "Weak kills " : "弱射 ") + got + "/" + escapeKills
            + sep + (en ? left + "s left" : "剩 " + left + "s")
            + (WeaponRuntime.weakNow ? sep + (en ? "weak fire" : "弱射中") : "")
            + (FreeFusionAvailable ? sep + (en ? fuseLbl + " free fusion" : fuseLbl + " 免扣融合") : "");

        // 底板呼吸：让玩家不会看漏这条
        if (bgImage != null)
            bgImage.color = new Color(0.45f, 0.10f, 0.06f, 0.78f + 0.18f * Mathf.PingPong(Time.unscaledTime * 1.6f, 1f));
    }

    void HideHud() { if (hudRoot != null) hudRoot.SetActive(false); }

    Text MakeLabel(Transform parent, string name, string content, int size, FontStyle style, Color color, Vector2 pos, Vector2 size2)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size2;
        Text t = go.AddComponent<Text>();
        t.text = content;
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static Sprite MakeWhiteSprite()
    {
        Texture2D tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
