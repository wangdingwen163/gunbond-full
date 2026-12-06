using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MaterialWallet : MonoBehaviour
{
    /// <summary>【P2-C5c】开局材料。原来 25 &lt; 解锁阈值 50，而收支净负
    ///   （击杀 +1 / 被咬 -3）→ 正常玩永远解锁不了合成，核心玩法验不到。
    ///   鼎文拍板：改成 60（开局就能合成一次）。</summary>
    public const decimal StartMaterial = 50;   // 【M15 口径统一】注释里旧的「拍板 60」作废，以 50 为准（【B5】融合价 50，开局正好合一次）
    public const decimal LowMatWarning = 5;   // 【P3-7】材料 = 子弹：<= 此值 HUD 报警
    public static decimal mat = StartMaterial;
    public static MaterialWallet instance;

    public Text mattext;
    public int buffEvery = 20;

    // 被敌人咬掉材料时的 HUD 提示（红色闪烁 + "-N"）
    static float lossFlashUntil;
    static int lossAmount;

    Color baseColor = Color.white;
    bool colorCaptured;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
        lossFlashUntil = 0f;
        lossAmount = 0;
    }

    void Awake()
    {
        instance = this;
        // 【P2-C2b】必须在任何 UI 建起来之前把画布缩放补上 ——
        //   本工程 UI 全是运行时自建，而场景里原本**没有 CanvasScaler**，
        //   不补的话小尺寸 Game 视图（实测 1170x669）会把靠边的 UI 顶出屏幕。
        UiScaler.Apply();
        BuffRuntime.Reset();
        BuffRuntime.collectInterval = Mathf.Max(1, buffEvery);
        BuffRuntime.nextThreshold = BuffRuntime.collectInterval;
        CoverUI.EnsureExists();
        PauseMenu.EnsureExists();
        BuffChoiceUI.EnsureExists();
        GunSelectUI.EnsureExists();
        EnemyHealthBarUI.EnsureExists();   // 【P2-A2】敌人头顶血条
        DamageNumberUI.EnsureExists();     // 【P2-A2-③】受击伤害数字
        DebugPanel.EnsureExists();         // 【P2-C4】局内调试面板（F1 开关）
        CodexUI.EnsureExists();            // 【P2-C3】融合图鉴（暂停菜单里打开）
        EnemyBuffBoardUI.EnsureExists();   // 【P2-C2】敌人进化板（Tab 展开）
        IntermissionUI.EnsureExists();     // 【P3-11 · 小改】关间休整面板
    }

    void Update()
    {
        if (mattext != null)
        {
            if (!colorCaptured)
            {
                baseColor = mattext.color;
                colorCaptured = true;
            }

            // 材料按整数显示（以前是 3 位小数，如 38.515）
            bool flashing = Time.unscaledTime < lossFlashUntil;
            bool low = mat <= LowMatWarning;   // 【P3-7】材料 = 子弹：见底报警
            // 【P5-4 · 2026-11-28】原来写死 "material:" / "[E 合成]" / "无弹药!"：
            //   中文界面显示英文单词、英文界面显示中文（全场景扫描抓到）。改成走 L.T 分片拼装。
            string text = L.T("料") + ":" + (long)decimal.Truncate(mat);
            bool fuseReady = UpgradeManager.instance != null && UpgradeManager.instance.FusionUnlocked;
            if (flashing)
                text += "  -" + lossAmount;
            else if (fuseReady)
                text += "   [E " + L.T("合成") + "] ◀";   // 【R2】材料够了就明确喊一声
            if (low)
                text += "   " + L.T("无弹药!");    // 【P3-7】让玩家知道枪打不响是没子弹
            mattext.text = text;

            mattext.color = flashing
                ? Color.Lerp(Color.white, new Color(1f, 0.3f, 0.25f, 1f),
                             0.5f + 0.5f * Mathf.PingPong(Time.unscaledTime * 10f, 1f))
                : (low ? new Color(1f, 0.55f, 0.2f, 1f)
                       : (fuseReady ? new Color(1f, 0.85f, 0.35f, 1f) : baseColor));
        }

        // 同步给 UpgradeManager
        if (UpgradeManager.instance != null)
        {
            UpgradeManager.instance.material = (int)mat;
        }
    }

    /// <summary>被敌人攻击扣材料时调用（见 EnemyAttack.attak）</summary>
    public static void NotifyMaterialLoss(int amount)
    {
        if (amount <= 0)
            return;
        lossAmount = amount;
        lossFlashUntil = Time.unscaledTime + 0.45f;
    }
}
