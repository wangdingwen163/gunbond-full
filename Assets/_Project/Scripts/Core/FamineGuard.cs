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

    [Header("开关")]
    public bool enabledGuard = true;

    [Header("触发与窗口")]
    public float triggerMat = 0f;         // 料 <= 此值进入枯竭
    public float windowSeconds = 25f;     // 求生窗口（unscaled 秒）
    public int escapeKills = 4;           // 窗口内击杀这么多只 => 脱险
    public int escapeAmmo = 15;           // 脱险补给

    [Header("加压")]
    public float spawnPressureMul = 1.4f; // 枯竭期刷怪提速（交给 LevelDirector）
    public int fodderOnEnter = 2;         // 进入时场上若没敌人，立刻补几只杂兵

    [Header("以血换弹（H2）")]
    public KeyCode bloodKey = KeyCode.Q;
    public int bloodCost = 20;
    public int bloodAmmo = 15;
    public int bloodMaxUses = 2;

    [Header("枯竭期免扣融合（H1）")]
    public int freeFusionAmmo = 15;       // 免扣融合额外补的料

    [Header("HUD")]
    public int hudSortingOrder = 40;      // 嵌套在主画布内：压主 HUD(0)、在弹窗之下

    bool active;
    float windowEnd;
    int killsAtEnter;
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
        // 暂停 = 玩家离席：窗口停走（不算求生时间），但不结束枯竭
        if (PauseMenu.isOpen)
        {
            if (active) RefreshHud();
            return;
        }

        float m = (float)MaterialWallet.mat;

        if (!active)
        {
            if (m <= triggerMat && CanEnter()) Enter();
            return;
        }

        if (m > triggerMat) { Exit("回料", "现有 " + (long)MaterialWallet.mat); return; }

        int got = Kills() - killsAtEnter;
        if (got >= Mathf.Max(1, escapeKills)) { Grant(escapeAmmo, "求生击杀"); Exit("自救成功", "击杀 " + got + " 只"); return; }

        if (Time.unscaledTime >= windowEnd) { Defeat(); return; }

        if (BloodUsesLeft > 0 && InputHub.Down(bloodKey, InputHub.PadX)) TryBloodSwap();

        RefreshHud();
    }

    bool CanEnter()
    {
        if (GameManager.State != GameState.Playing) return false;
        if (CoverUI.IsShowing || GunSelectUI.IsShowing || BuffRuntime.uiOpen) return false;
        if (LevelDirector.instance == null) return false;
        return FindObjectOfType<PlayerHealth>() != null;
    }

    static int Kills() { return ScoreBoard.scroes / 10; }

    void Enter()
    {
        active = true;
        isFamine = true;
        killsAtEnter = Kills();
        windowEnd = Time.unscaledTime + Mathf.Max(3f, windowSeconds);
        bloodUses = 0;

        if (LevelDirector.instance != null)
        {
            LevelDirector.instance.spawnRateMul = Mathf.Max(1f, spawnPressureMul);
            // 场上没敌人 => 自救条件不可达，必须先放几只杂兵
            if (LevelDirector.instance.AliveEnemies() <= 0)
                LevelDirector.instance.SpawnFodder(Mathf.Max(1, fodderOnEnter));
        }

        UiSfx.Open();
        Trace("=== 弹药枯竭 === 窗口 " + windowSeconds.ToString("F0") + "s ｜ 目标：击杀 " + escapeKills
            + " 只 ｜ " + bloodKey + " 以血换弹（剩 " + BloodUsesLeft + " 次）｜ E 免扣融合一次"
            + " ｜ 场上敌人 " + (LevelDirector.instance != null ? LevelDirector.instance.AliveEnemies() : -1));
        BuildHud();
        RefreshHud();
    }

    void Exit(string why, string detail)
    {
        active = false;
        isFamine = false;
        if (LevelDirector.instance != null) LevelDirector.instance.spawnRateMul = 1f;
        HideHud();
        UiSfx.Close();
        Trace("=== 脱险（" + why + "）：" + detail + " ===");
    }

    void Defeat()
    {
        defeatSent = true;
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
        Grant(bloodAmmo, "以血换弹（HP " + hpBefore + " -> " + ph.starthealth + "，第 " + bloodUses + "/" + bloodMaxUses + " 次）");
        return true;
    }

    /// <summary>【H1】枯竭期免扣融合：由 UpgradeManager.SecondSelect 调用。</summary>
    public void ConsumeFreeFusion()
    {
        if (!FreeFusionAvailable) return;
        freeFusionUsed = true;
        Grant(freeFusionAmmo, "枯竭期免扣融合（本局仅一次）");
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

        titleText = MakeLabel(hudRoot.transform, "Title", "弹药枯竭", 34, FontStyle.Bold,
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
        int need = Mathf.Max(0, Mathf.Max(1, escapeKills) - (Kills() - killsAtEnter));
        subText.text = "用保底射击再击杀 " + need + " 只即可脱险   ｜   剩 " + left + "s   ｜   "
            + bloodKey + " 以血换弹（剩 " + BloodUsesLeft + "）"
            + (FreeFusionAvailable ? "   ｜   E 免扣融合" : "");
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
