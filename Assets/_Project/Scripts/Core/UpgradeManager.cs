using UnityEngine;

public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager instance;

    void Awake()
    {
        if (instance == null)
            instance = this;
        else
            Destroy(gameObject);
    }

    [Header("First Select UI")]
    public GameObject chooseGunPanel;

    [Header("Second Select UI")]
    public GameObject secondSelectPanel;

    public GameObject btn_LS;
    public GameObject btn_LA;
    public GameObject btn_AS;
    public GameObject btn_SL;
    public GameObject btn_AL;
    public GameObject btn_SA;

    public int selectedGun = -1;

    // 【P2-A4 · 2026-10-02】原先的 secondSelectDone 门闩（一局只能合成一次）已移除 ——
    // 材料够就能再来一次，合成次数不再受限制。

    public int material = 25;
    static float dbgT;
    static float teachTry;

    [Header("Fusion / 合成（P2-A4 · 2026-10-02）")]
    [Tooltip("材料达到此值才解锁合成入口")]
    public int fusionThreshold = 50;
    [Tooltip("每次合成消耗的材料")]
    public int fusionCost = 35;
    [Tooltip("打开合成面板的按键")]
    public KeyCode fusionKey = KeyCode.E;

    /// <summary>【P2-A4】合成入口是否已解锁（HUD 用它显示提示）</summary>
    public bool FusionUnlocked
    {
        get
        {
            // 【P3-7 H1】枯竭期开放一次「免扣融合」作为死局的出口
            if (FamineGuard.instance != null && FamineGuard.instance.FreeFusionAvailable)
                return true;
            return material >= fusionThreshold;
        }
    }

    /// <summary>【R6 2026-10-22】是否已经「教过」融合（本机一次）。
    ///   背景：第 7 位测试员 7 局 0 次融合，材料 61/130 早过线 —— 入口一直在，只是没人告诉他按 E。
    ///   做法：第一次材料到线自动弹一次面板（带「暂不合成」出口），之后只亮图标 + 按 E 自行打开。</summary>
    const string PrefTaught = "gb_fuse_taught_v1";
    static bool fuseTaught, fuseTaughtLoaded;

    public static bool FuseTaught
    {
        get
        {
            if (!fuseTaughtLoaded) { fuseTaughtLoaded = true; fuseTaught = PlayerPrefs.GetInt(PrefTaught, 0) == 1; }
            return fuseTaught;
        }
        set
        {
            fuseTaught = value; fuseTaughtLoaded = true;
            PlayerPrefs.SetInt(PrefTaught, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    void Start()
    {
        if (chooseGunPanel != null)
            chooseGunPanel.SetActive(false);
        if (secondSelectPanel != null)
            secondSelectPanel.SetActive(false);

        GunSelectUI.EnsureExists();
        if (!CoverUI.isOpen && !CoverUI.IsShowing)
            GunSelectUI.instance?.ShowFirst();
    }

    void Update()
    {
        if (System.Environment.GetEnvironmentVariable("GB_H_FUSEDBG") == "1"
            && Time.unscaledTime - dbgT > 2f)
        {
            dbgT = Time.unscaledTime;
            Debug.Log("[FUSE-CHK] mat=" + material + " unlocked=" + FusionUnlocked + " taught=" + FuseTaught
                + " showing=" + GunSelectUI.IsShowing + " buff=" + BuffRuntime.uiOpen + " pause=" + PauseMenu.isOpen);
        }
        if (BuffRuntime.uiOpen || PauseMenu.isOpen || GunSelectUI.IsShowing)
            return;

        // 【P2-A4 · 2026-10-02】不再自动弹窗、不再"一局只能一次"。
        // 材料够了就解锁入口，由玩家按 fusionKey 自己开 —— 把时机还给玩家。
        if (FusionUnlocked && Input.GetKeyDown(fusionKey))
            OpenFusion();

        // 【R6】第一次材料到线：自动弹一次面板，教会玩家 E 是干什么的（本机只弹一次）
        //   只有「面板真的弹出来了」才记已教过；否则下一帧继续试（升级在无头环境/画布未就绪时也能重试）
        if (FusionUnlocked && !FuseTaught && Time.time > 12f && Time.unscaledTime - teachTry > 0.5f)
        {
            teachTry = Time.unscaledTime;
            OpenFusion();
            if (GunSelectUI.IsShowing)
            {
                FuseTaught = true;
                Debug.Log("[FUSE] first-popup mat=" + material);
            }
            else Debug.Log("[FUSE] popup-failed（画布未就绪，下帧重试）mat=" + material);
        }
    }

    /// <summary>
    /// 【P2-B3 · 2026-10-04】当前初始枪的 id（数据路径用它查「能合成什么」）。
    /// 旧路径给出等价的字母 id，保证两套模式 UI 行为一致。
    /// </summary>
    public string CurrentGunId
    {
        get
        {
            GunManager gm = GunManager.instance;
            return gm != null ? gm.StarterId(selectedGun) : null;
        }
    }

    public void ChooseGun(int id)
    {
        selectedGun = id;
        // 【P4-5a】记录使用率（统计页「武器使用率 Top3」）
        MetaProgress.NoteGunUse(id);
        GunManager.instance?.EquipSlot(id);

        if (chooseGunPanel != null)
            chooseGunPanel.SetActive(false);
        Time.timeScale = 1f;
    }

    /// <summary>
    /// 【P2-A4 · 2026-10-02】打开合成面板。
    /// 原实现 ShowSecondSelect() 是"自动弹出 + 弹出即扣 35"，本方法改为：
    ///   * 只打开面板，**不扣料**（扣料在真正选完时，见 SecondSelect）
    ///   * 可重复调用（不再有 secondSelectDone 门闩）
    /// </summary>
    public void OpenFusion()
    {
        if (!FusionUnlocked)
            return;

        Time.timeScale = 0f;
        if (chooseGunPanel != null)
            chooseGunPanel.SetActive(false);
        if (secondSelectPanel != null)
            secondSelectPanel.SetActive(false);
        GunSelectUI.EnsureExists();
        GunSelectUI.instance?.ShowFusion();
    }

    public void SecondSelect(string upgradeID)
    {
        // 【P2-A4】扣料改到"选完才扣"。原来面板弹出时就先扣了，
        // 而界面写着"消耗 35 材料"（将来时）→ 玩家以为还要再付一次。
        // 【P3-7 H1】枯竭期免扣一次（并补料）—— 把「打光子弹」变成转折点而不是死局。
        bool freeFusion = FamineGuard.instance != null && FamineGuard.instance.FreeFusionAvailable;
        if (freeFusion)
            FamineGuard.instance.ConsumeFreeFusion();
        else
            MaterialWallet.mat = System.Math.Max(0m, MaterialWallet.mat - fusionCost);
        // 【P2-C3】记进融合图鉴（幂等：重复合成同一条不会重复计数）
        FusionCodex.Mark(upgradeID);
        SoundLibrary.Play("SFX_Fusion_Success");   // 【P2.5-80】融合成功音
        GunManager.instance?.EquipCombo(upgradeID);
        if (secondSelectPanel != null)
            secondSelectPanel.SetActive(false);
        Time.timeScale = 1f;
    }
}
