using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>【P3-11 · 小改】关间休整面板 —— 每关清波后停一下，让玩家**三选一**（互斥才有取舍）：
///   ① 强化（三选一卡 —— 但敌人也会跟着变强）
///   ② 补给 +20 料
///   ③ 修补 +25 血
///
/// 排序（对齐 P3-9）：**嵌套在主画布内** order 150 —— 压进化板(100)，
///   在三选一(200)/选枪(320)/封面(400)/图鉴(6000) 之下。
/// 打开时置 BuffRuntime.uiOpen = true（HUD 隐藏、禁止开火）。
/// 无头（batchmode）会自动选，避免 harness 卡在 Phase.Upgrade；可用环境变量 GB_H_IM 指 0/1/2。
/// </summary>
public class IntermissionUI : MonoBehaviour
{
    public static IntermissionUI instance;

    /// <summary>【v0.2fg】面板是否开着（焦点仲裁用）。</summary>
    public static bool isOpen;
    public static bool IsOpen;

    /// <summary>【2026-10-27】「面板真的活着」的判据。
    ///   `IsOpen` 只是门闩，跨场景重载会卡在 true（见 `UiStateReset`）——
    ///   导演推进之前必须问这个，而不是只问门闩。
    public static bool IsLive
    {
        get
        {
            IntermissionUI i = instance;
            // 【P4-5d】必须 activeInHierarchy：只问 activeSelf 时，父画布被关掉也照样返回 true，
            //   导演的 8s 看门狗因此永远不触发 → 永久停摆。
            return i != null && i.panel != null && i.panel.activeInHierarchy;
        }
    }

    /// <summary>无头自动选择：0=强化 1=补给 2=修补；-1 = 不自动。</summary>
    public static int autoPickOption = 2;

    public int hudSortingOrder = 150;

    const float AutoPickDelay = 2f;

    GameObject panel;
    GameObject canvasGo;   // 【P4-5d】IntermissionCanvas 本体：父节点被关掉时 panel.SetActive 是无效的
    bool built;
    Font font;
    Sprite white;
    Text titleText;
    Text subText;
    Text themeText;   // 层主题（一句战术提示），单独一行
    Button[] optBtns = new Button[3];   // 【甲】超时那波要把「强化」灰掉

    // 【v0.2de】手柄选卡：LB/RB 移动，A 确认。padSel = -1 表示还没动过手柄
    int padSel = -1;
    Outline[] optOutlines = new Outline[3];
    bool upgradeAllowed = true;

    static float openedAt;
    static bool autoPicked;

    // 【P3-11b】"鼠标点得到吗"自证探针（开面板后 0.25s 跑一次，写日志）
    bool probePending;
    float probeAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; IsOpen = false; }

    public static void EnsureExists()
    {
        if (instance != null) return;
        var go = new GameObject("IntermissionUI");
        instance = go.AddComponent<IntermissionUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;

        string env = System.Environment.GetEnvironmentVariable("GB_H_IM");
        int v;
        if (!string.IsNullOrEmpty(env) && int.TryParse(env, out v)) autoPickOption = v;
    }

    void Update()
    {
        if (!built) Build();
        if (panel == null || !panel.activeSelf) return;

        // 无头自动选择（真机 Release 不会进 batchmode，这条永不触发）
        if (Application.isBatchMode && autoPickOption >= 0 && !autoPicked
            && Time.unscaledTime - openedAt >= AutoPickDelay)
        {
            autoPicked = true;
            // 【2026-11-01】超时波「强化」被灰掉时，无头自动不能直调 Pick(0) —— 那会绕过
            //   interactable=false 白送一次强化，让无头验收假通过。改走「修补」。
            if (!upgradeAllowed && autoPickOption == 0)
            {
                Debug.Log("[P3-11·来源] 无头自动：本波超时强化不可选 → 改选 1（修补）");
                Pick(1);
                return;
            }
            Debug.Log("[P3-11·来源] 无头自动（isBatchMode）→ " + autoPickOption);
            Pick(autoPickOption);
            return;
        }

        if (probePending && Time.unscaledTime >= probeAt)
        {
            probePending = false;
            ProbeClick();
        }

        // 【诊断】记录来源：到底是键盘、鼠标，还是没人按
        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            if (!upgradeAllowed) Debug.Log("[P3-11] 本波超时，强化不可选");
            else { Debug.Log("[P3-11·来源] 键盘 1"); Pick(0); }
        }
        else if (Input.GetKeyDown(KeyCode.Alpha2)) { Debug.Log("[P3-11·来源] 键盘 2"); Pick(1); }
        else if (Input.GetKeyDown(KeyCode.Alpha3)) { Debug.Log("[P3-11·来源] 键盘 3"); Pick(2); }
        else if (Input.GetKeyDown(KeyCode.Keypad1)) { Debug.Log("[P3-11·来源] 小键盘 1"); Pick(0); }
        else if (Input.GetKeyDown(KeyCode.Keypad2)) { Debug.Log("[P3-11·来源] 小键盘 2"); Pick(1); }
        else if (Input.GetKeyDown(KeyCode.Keypad3)) { Debug.Log("[P3-11·来源] 小键盘 3"); Pick(2); }

        // 【v0.2de】手柄：LB/RB 换选，A 确认（和上面键盘分支并行，互不干扰）
        UpdatePadSelect();
    }

    void UpdatePadSelect()
    {
        bool changed = false;
        if (InputHub.PadDown(InputHub.PadLB)) { padSel = StepPadSel(padSel, -1); changed = true; }
        if (InputHub.PadDown(InputHub.PadRB)) { padSel = StepPadSel(padSel, +1); changed = true; }
        if (changed) { ApplyPadHighlight(); UiSfx.Click(); }

        if (padSel >= 0 && InputHub.PadDown(InputHub.PadA))
        {
            if (!upgradeAllowed && padSel == 0)
            {
                Debug.Log("[P3-11] 本波超时，强化不可选");
            }
            else
            {
                Debug.Log("[P3-11·来源] 手柄 A → " + padSel);
                Pick(padSel);
            }
        }
    }

    /// <summary>沿一个方向找下一个可点的选项（超时那波 Opt0 被灰掉，要跳过）。</summary>
    int StepPadSel(int cur, int d)
    {
        const int n = 3;
        if (cur < 0) return d > 0 ? 0 : n - 1;
        for (int k = 1; k <= n; k++)
        {
            int i = ((cur + d * k) % n + n) % n;
            if (optBtns[i] != null && optBtns[i].interactable) return i;
        }
        return cur;
    }

    void ApplyPadHighlight()
    {
        for (int i = 0; i < 3; i++)
            if (optOutlines[i] != null) optOutlines[i].enabled = (i == padSel);
    }

    /// <summary>关清波后由 LevelDirector 调。no = 0 基。</summary>
    public void Open(int no, int total)
    {
        Open(no, total, true);
    }

    /// <summary>【甲·2026-11-01】allowUpgrade=false 时（那一波超时了）照样开面板，
    ///   但「强化」灰掉 —— 惩罚落在"变强"上，不落在"保命"上。</summary>
    public void Open(int no, int total, bool allowUpgrade)
    {
        Open(no, total, allowUpgrade, null);
    }

    /// <summary>【4a 2026-11-15】note = 额外说明（如「守卫长逃脱 · 材料 -30」）。
    ///   为什么放这里：守卫长逃脱必然紧接本面板，而面板会把 TipToast 挂起 —— 实机表现为
    ///   「到了下一关才看到提示」。宿主就在眼前，写进副标题才看得见。</summary>
    public void Open(int no, int total, bool allowUpgrade, string note)
    {
        upgradeAllowed = allowUpgrade;
        // 【2026-10-27】场景重载后 `built` 可能还是 true、但 panel 已随旧场景销毁 →
        //   之前会在 `if (panel == null) return;` 静默返回（日志有「打开」却没有面板）。
        if (built && panel == null) { built = false; }
        if (!built) Build();
        if (panel == null)
        {
            Debug.LogError("[P3-11] 休整面板建不起来（panel == null）→ 放弃，走白送强化兜底");
            IsOpen = false;
            BuffRuntime.uiOpen = false;
            return;
        }

        // 【P4-4 · 2a】过场文案：标题带层名，副标题带该层一句话主题
        LevelDirector.LevelDef lvdef = (LevelDirector.instance != null) ? LevelDirector.instance.DefOf(no + 1) : null;
        string lvName = (lvdef != null && !string.IsNullOrEmpty(lvdef.name)) ? lvdef.name : "";
        if (titleText != null)
            titleText.text = lvName.Length > 0
                ? L.T("第 {0} 层 · {1} 完成", no + 1, L.T(lvName))
                : L.T("第 {0} 层 完成", no + 1);
        if (subText != null)
        {
            // 【gh21 · 2026-11-28】原样取 subtitle → 英文模式直接露中文（鼎文试玩截图）。
        //   LevelDef.subtitle 是中文原文，展示前必须过 L.T。
        string theme = (lvdef != null && !string.IsNullOrEmpty(lvdef.subtitle)) ? L.T(lvdef.subtitle) : "";
            if (themeText != null)
            {
                themeText.text = theme;
                themeText.gameObject.SetActive(theme.Length > 0);
                // 无主题的层（如第 1 层）不要留一个空行 → 行动句上移
                subText.rectTransform.anchoredPosition = new Vector2(0f, theme.Length > 0 ? -126f : -104f);
            }
            string baseSub = L.T("这一层打完了 · 三选一（已过 {0} / 共 {1}）", no + 1, total);
            if (!string.IsNullOrEmpty(note))
            {
                // 金红色把"惩罚"和常规说明分开
                subText.supportRichText = true;
                subText.text = baseSub + "\n<color=#E88A5A>" + L.T1(note) + "</color>";   // 【i18n-2】note 可能已被上游翻过
                subText.fontSize = 18;   // 两行时收一点，避免顶到选项卡
                Debug.Log("[休整] 附加说明：" + note);
            }
            else
            {
                subText.supportRichText = true;
                subText.text = baseSub;
                subText.fontSize = 20;
            }
            // 副标题把 note 写进日志，便于事后核对（提示条不再承担这条信息）

        }

        // 【P3-12】修补选项动态文案：满血时明说「会折算成料」，避免死选项
        Transform rep = panel.transform.Find("Card/Opt2/S");
        if (rep == null) rep = panel.transform.Find("Card/Opt2/N");
        if (rep != null)
        {
            Text rtx = rep.GetComponent<Text>();
            if (rtx != null)
            {
                PlayerHealth rph = Object.FindObjectOfType<PlayerHealth>();
                int rm = (LevelDirector.instance != null) ? LevelDirector.instance.repairToMaterial : 15;
                rtx.text = (rph == null || rph.starthealth >= rph.OverhealHpMax)
                    ? L.T("血量已满 → 折算 +{0} 料", rm) : L.T("可超出上限，保命");
                TextFit.Fit(rtx, 298f, 11);   // 【S2-c】同上：定宽行只缩字不折行
            }
        }

        // 【P4-5d】父画布可能被别的面板整块关掉（教程流程会关主画布所有兄弟）
        //   → 只 panel.SetActive(true) 屏幕上仍然是空的。先把自己这层抬起来。
        if (canvasGo != null && !canvasGo.activeSelf)
        {
            canvasGo.SetActive(true);
            Debug.LogWarning("[P3-11] 休整画布此前是关的 → 已强制打开");
        }
        // 【甲】超时波：强化不可点，并把文案说清楚（不然玩家以为坏了）
        if (optBtns[0] != null)
        {
            optBtns[0].interactable = allowUpgrade;
            Text t0 = optBtns[0].GetComponentInChildren<Text>();
            Transform n0 = optBtns[0].transform.Find("N");
            if (t0 != null) t0.color = allowUpgrade ? new Color(1f, 0.97f, 0.92f) : new Color(0.62f, 0.60f, 0.56f);
            if (n0 != null)
            {
                Text nt = n0.GetComponent<Text>();
                if (nt != null)
                {
                    nt.text = allowUpgrade ? L.T("两次三选一 · 敌人也会跟着变强") : L.T("本波超时 · 这次不给强化");
                    TextFit.Fit(nt, 298f, 12);   // 【S2-c】同样是定宽行，英文装不下就缩，不许折成两行压标题
                }
            }
        }

        panel.SetActive(true);
        PanelFade.In(panel);   // 【C3】0.15s 淡入 + 上浮 12px
        IsOpen = true;
        // 【2026-11-01】休整面板必须冻结时间：以前清波后才开面板（场上没活怪）看不出问题，
        //   现在超时也开面板 → 剩 1~3 只怪会在面板后面继续追着打（鼎文：三选一时敌人还在进攻）。
        // 【v0.2dc】改由 PauseHub 统一下发，避免与暂停菜单/三选一互相覆盖。
        isOpen = true;
        PauseHub.Acquire("intermission");
        openedAt = Time.unscaledTime;
        autoPicked = false;
        BuffRuntime.uiOpen = true;
        UiSfx.Open();
        probePending = true;
        probeAt = Time.unscaledTime + 0.25f;   // 等布版落定再探
        Debug.Log("[P3-11] 关间休整打开：第 " + (no + 1) + " 层" + (lvName.Length > 0 ? " · " + lvName : "") + "（autoPick=" + autoPickOption + "）");
    }

    public void Close()
    {
        if (panel != null) panel.SetActive(false);
        IsOpen = false;
        BuffRuntime.uiOpen = false;
        isOpen = false;
        PauseHub.Release("intermission");      // 与 Open 的 Acquire 配对
    }

    /// <summary>【2026-10-27】对象随场景销毁时把门闩也放下，否则重开一局会卡死。
    void OnDestroy()
    {
        PauseHub.Release("intermission");   // 【S3·B18】兜底
        if (instance == this)
        {
            instance = null;
            IsOpen = false;
            BuffRuntime.uiOpen = false;
        }
    }

    void Pick(int which)
    {
        if (!IsOpen) return;
        Close();
        if (LevelDirector.instance != null)
            LevelDirector.instance.ChooseIntermission(which);
    }

    /// <summary>【P3-11b】自证：把第一个按钮的屏幕坐标喂给 EventSystem，
    ///   看最上面命中的是谁。用来证明「鼠标点得到」，而不是靠"我觉得"。</summary>
    void ProbeClick()
    {
        try
        {
            if (EventSystem.current == null)
            {
                Debug.Log("[P3-11b] 探针：没有 EventSystem");
                return;
            }
            Transform opt = panel.transform.Find("Card/Opt0");
            if (opt == null)
            {
                Debug.Log("[P3-11b] 探针：找不到 Card/Opt0");
                return;
            }
            Vector3 sp = RectTransformUtility.WorldToScreenPoint(null, opt.position);
            var ped = new PointerEventData(EventSystem.current);
            ped.position = sp;
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, hits);

            string top = "(无命中)";
            if (hits.Count > 0 && hits[0].gameObject != null)
            {
                Canvas c = hits[0].gameObject.GetComponentInParent<Canvas>();
                top = hits[0].gameObject.name
                    + " [canvas=" + (c != null ? c.name : "-")
                    + " order=" + (c != null ? c.sortingOrder : -999) + "]";
            }
            Debug.Log("[P3-11b] 探针：屏 " + Screen.width + "x" + Screen.height
                + " 按钮屏坐标 " + sp.ToString("F0")
                + " · 命中 " + hits.Count + " 个 · 最上面 = " + top);

            // 【诊断】每次打开都记一笔真实渲染状态（不再只在命中 0 时）
            GameObject cgo = panel.transform.parent != null ? panel.transform.parent.gameObject : null;
            Canvas cc = cgo != null ? cgo.GetComponent<Canvas>() : null;
            CanvasGroup cgg = cgo != null ? cgo.GetComponent<CanvasGroup>() : null;
            var cv = new Vector3[4];
            (panel.transform as RectTransform).GetWorldCorners(cv);
            Debug.Log("[P3-11·状态] canvas=" + (cgo != null ? cgo.name : "?")
                + " enabled=" + (cc != null ? cc.enabled.ToString() : "-")
                + " inH=" + (cgo != null ? cgo.activeInHierarchy.ToString() : "-")
                + " order=" + (cc != null ? cc.sortingOrder.ToString() : "-")
                + " alpha=" + (cgg != null ? cgg.alpha.ToString("F2") : "无")
                + " panelInH=" + panel.activeInHierarchy
                + " 四角=" + cv[0].ToString("F0") + "~" + cv[2].ToString("F0"));

            // 【2026-10-27】命中 0 时把 UI 家底全打出来 ——
            //   实测有「面板开着、日志正常、但鼠标点不动 / 屏幕空无一物」的情况，
            //   光看命中数分不清是 Canvas 没了、被禁用、还是位置飞了。
            if (hits.Count == 0) DumpUiState(sp);
        }
        catch (System.Exception e)
        {
            Debug.Log("[P3-11b] 探针异常：" + e.Message);
        }
    }

    /// <summary>【2026-10-27】UI 家底快照：所有 Canvas 的启用/排序/尺寸/子对象数 + 本面板状态。</summary>
    void DumpUiState(Vector3 btnScreen)
    {
        try
        {
            Canvas[] all = Object.FindObjectsOfType<Canvas>(true);   // 【P4-5d】含未激活的
            Debug.Log("[UIDump] Canvas 总数 = " + all.Length + "（含未激活）");
            for (int i = 0; i < all.Length; i++)
            {
                Canvas c = all[i];
                GraphicRaycaster gr = c.GetComponent<GraphicRaycaster>();
                RectTransform crt = c.transform as RectTransform;
                Debug.Log("[UIDump]  " + c.name
                    + " enabled=" + c.enabled
                    + " activeSelf=" + c.gameObject.activeSelf
                    + " activeInHierarchy=" + c.gameObject.activeInHierarchy
                    + " renderMode=" + c.renderMode
                    + " order=" + c.sortingOrder
                    + " raycaster=" + (gr != null ? (gr.enabled ? "有" : "有但禁用") : "无")
                    + " children=" + c.transform.childCount
                    + (crt != null ? " rect=" + crt.rect.width.ToString("F0") + "x" + crt.rect.height.ToString("F0")
                        + " scale=" + crt.lossyScale.x.ToString("F2") : ""));
            }
            if (panel != null)
            {
                RectTransform prt = panel.transform as RectTransform;
                Debug.Log("[UIDump] 本面板 activeSelf=" + panel.activeSelf
                    + " activeInHierarchy=" + panel.activeInHierarchy
                    + (prt != null ? " rect=" + prt.rect.width.ToString("F0") + "x" + prt.rect.height.ToString("F0")
                        + " lossyScale=" + prt.lossyScale.ToString("F3") : "")
                    + " parent=" + (panel.transform.parent != null ? panel.transform.parent.name : "<root>"));
            }
            else Debug.Log("[UIDump] 本面板 panel == null");
            Debug.Log("[UIDump] EventSystem.current = "
                + (EventSystem.current != null ? EventSystem.current.name + " 画布数=" + all.Length : "<无>")
                + " | 按钮屏坐标 " + btnScreen.ToString("F0")
                + " | BuffRuntime.uiOpen=" + BuffRuntime.uiOpen
                + " IsOpen=" + IsOpen);
        }
        catch (System.Exception e)
        {
            Debug.Log("[UIDump] dump 异常：" + e.Message);
        }
    }

    // ==================== 建面板 ====================
    void Build()
    {
        built = true;
        Canvas main = UiScaler.Main();

        var go = new GameObject("IntermissionCanvas", typeof(RectTransform));
        go.layer = 5;
        if (main != null)
        {
            go.transform.SetParent(main.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
        canvasGo = go;
        var canvas = go.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = hudSortingOrder;

        // ★★ 【P3-11b 修 bug】必须给**自己这个嵌套 Canvas** 加 GraphicRaycaster。
        //   UGUI 的 Graphic 是注册在「最近的祖先 Canvas」上的，主画布的 raycaster
        //   **看不到**嵌套 Canvas 里的按钮 ⇒ 症状就是「键盘 1/2/3 能点、鼠标点不了」。
        //   工程里每个能点的嵌套面板都自带一个：BuffChoiceUI:205 / CoverUI:211 /
        //   GunSelectUI:177 / CodexUI:162。
        if (go.GetComponent<GraphicRaycaster>() == null)
            go.AddComponent<GraphicRaycaster>();
        if (main == null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = UiScaler.Reference;
            sc.matchWidthOrHeight = 0.5f;
        }

        font = CjkFont.Get();
        white = MakeWhiteSprite();

        panel = new GameObject("Panel", typeof(RectTransform));
        panel.layer = 5;
        panel.transform.SetParent(go.transform, false);
        var prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
        prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;

        var mask = new GameObject("Mask", typeof(RectTransform));
        mask.layer = 5;
        mask.transform.SetParent(panel.transform, false);
        var mrt = mask.GetComponent<RectTransform>();
        mrt.anchorMin = Vector2.zero; mrt.anchorMax = Vector2.one;
        mrt.offsetMin = Vector2.zero; mrt.offsetMax = Vector2.zero;
        Image maskImg = mask.AddComponent<Image>();
        maskImg.sprite = white;
        maskImg.color = new Color(0f, 0f, 0f, 0.78f);
        maskImg.raycastTarget = true;

        var card = new GameObject("Card", typeof(RectTransform));
        card.layer = 5;
        card.transform.SetParent(panel.transform, false);
        var crt = card.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(0.5f, 0.5f); crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.anchoredPosition = Vector2.zero;
        // 【2026-11-14 定稿】乙-3 浅底卡行（整体）+ 乙-2 目录式数值列（右侧）—— 鼎文 2026-11-14 拍板。
        //   原「甲 / 乙 / 丙」三套与「乙-1 / 乙-2 / 乙-3」三套 + GB_IMSTYLE 开关全部删除，只留这一套。
        // 【2026-11-14 定稿·第二版】鼎文：删右侧留白 → 只缩宽不缩高
        //   卡 860×600 → 600×600；行 780 → 520；数值贴回行右缘 18；正文区 300。
        crt.sizeDelta = new Vector2(600f, 600f);
        Image cardImg = card.AddComponent<Image>();
        UITheme.Card(card, 14f, new Color(0.078f, 0.086f, 0.102f, 0.97f));
        UITheme.Hairline(card.transform, 520f, 0.42f, "TopHair");

        titleText = MakeLabel(card.transform, "Title", L.T("第 1 层 · 完成"), 38, FontStyle.Bold,
            new Color(1f, 0.88f, 0.5f), new Vector2(0f, -40f), new Vector2(560f, 56f));
        // 卡宽 860 → 600 后，原来「主题｜行动句」合一行会溢出卡外 → 拆成两行
        themeText = MakeLabel(card.transform, "SubTheme", "", 17, FontStyle.Normal,
            new Color(0.80f, 0.79f, 0.76f), new Vector2(0f, -100f), new Vector2(540f, 24f));
        subText = MakeLabel(card.transform, "Sub", "", 20, FontStyle.Normal,
            new Color(0.92f, 0.90f, 0.86f), new Vector2(0f, -126f), new Vector2(560f, 30f));

        string[] labels = { L.T("强化 · 双选"), L.T("补给 · 补到本层"), L.T("修补 · +25 血") };
        string[] notes = {
            L.T("连开两次三选一，成型更快"),
            L.T("直接补到本层用量（上限 240）"),
            L.T("回 25 血，另送一次三选一")
        };
        // 右侧数值：乙-2 目录式的「大数字 + 小单位」两行，贴行右缘
        string[] big = { "×2", "240", "+25" };
        string[] unit = { L.T("次强化"), L.T("料 上限"), L.T("血 · 赠强化") };
        Color[] cols = {
            new Color(0.32f, 0.42f, 0.62f, 1f),
            new Color(0.30f, 0.42f, 0.32f, 1f),
            new Color(0.48f, 0.34f, 0.30f, 1f)
        };

        for (int i = 0; i < 3; i++)
            OptRow(card.transform, i, new Vector2(0f, -180f - i * 112f), new Vector2(520f, 100f),
                cols[i], labels[i], notes[i], big[i], unit[i]);

        MakeLabel(card.transform, "Hint", "（键盘 1 / 2 / 3 ｜ 手柄 LB/RB 选择 · A 确认）", 18, FontStyle.Normal,
            new Color(0.7f, 0.68f, 0.65f), new Vector2(0f, -540f), new Vector2(560f, 26f));

        // 【S2-c · 2026-11-25】静态文案（选项名/说明/单位/提示/修补小字）整树登记，语言一变自动重刷；
        //   会随状态变的两处（修补行 S / 选项一的 N）先排除，它们在 Open() 里自己拼。
        Transform opt2s = card.transform.Find("Opt2/S");
        if (opt2s != null) LTexts.Exclude(opt2s.GetComponent<Text>());
        Transform opt0n = card.transform.Find("Opt0/N");
        if (opt0n != null) LTexts.Exclude(opt0n.GetComponent<Text>());
        LTexts.Exclude(titleText);
        LTexts.Exclude(subText);
        LTexts.Exclude(themeText);
        LTexts.ApplyAll(card.transform);
        LTexts.ReportOverflow(card.transform, "Intermission");

        panel.SetActive(false);
    }

    /// <summary>【2026-11-14 定稿】休整选项行：浅底卡行 + 左 4px 色条 + 底部色线，
    ///   右侧数值走「大数字（金 26 Bold）+ 小单位（13 灰）」两行。
    ///   文字全部真左对齐（pivot 贴左 + MiddleLeft + Wrap）—— 旧版 MiddleCenter + Overflow 会从框左侧甩出去。</summary>
    void OptRow(Transform parent, int idx, Vector2 pos, Vector2 size, Color col,
        string label, string note, string effect, string unit)
    {
        var go = new GameObject("Opt" + idx, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = go.AddComponent<Image>();
        img.sprite = UITheme.Rounded(64, 16, 12f);
        img.type = Image.Type.Sliced;
        img.color = new Color(0.115f, 0.126f, 0.148f, 0.98f);
        img.raycastTarget = true;

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        Outline ol = go.AddComponent<Outline>();
        ol.effectColor = new Color(1f, 0.89f, 0.55f, 1f);
        ol.effectDistance = new Vector2(2f, -2f);
        ol.enabled = false;
        optOutlines[idx] = ol;

        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.94f, 0.92f, 0.88f, 1f);
        cb.pressedColor = new Color(0.72f, 0.70f, 0.66f, 1f);
        btn.colors = cb;
        int captured = idx;
        btn.onClick.AddListener(() => { Debug.Log("[P3-11·来源] 鼠标点选项 " + captured); Pick(captured); });
        btn.onClick.AddListener(UiSfx.Click);
        optBtns[idx] = btn;

        float half = size.x * 0.5f;

        // 左 4px 类型色条
        var bar = new GameObject("TypeBar", typeof(RectTransform));
        bar.layer = 5;
        bar.transform.SetParent(go.transform, false);
        var br2 = bar.GetComponent<RectTransform>();
        br2.anchorMin = new Vector2(0f, 0.5f); br2.anchorMax = new Vector2(0f, 0.5f);
        br2.pivot = new Vector2(0f, 0.5f);
        br2.anchoredPosition = new Vector2(12f, 0f);
        br2.sizeDelta = new Vector2(4f, size.y - 34f);
        var bi2 = bar.AddComponent<Image>();
        bi2.sprite = UITheme.Rounded(8, 64, 2f);
        bi2.type = Image.Type.Sliced;
        bi2.color = col;
        bi2.raycastTarget = false;

        // 底部 1px 色线
        var ln = new GameObject("RowEdge", typeof(RectTransform));
        ln.layer = 5;
        ln.transform.SetParent(go.transform, false);
        var lrt = ln.GetComponent<RectTransform>();
        lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(1f, 0f);
        lrt.pivot = new Vector2(0.5f, 0f);
        lrt.anchoredPosition = new Vector2(0f, 0f);
        lrt.sizeDelta = new Vector2(-40f, 1f);
        var limg = ln.AddComponent<Image>();
        limg.sprite = white;
        limg.color = new Color(col.r, col.g, col.b, 0.35f);
        limg.raycastTarget = false;

        float tx = -half + 34f;
        float tw = 300f;   // 正文区（鼎文定：三条说明最宽 250，留 50 余量）
        // 【S2-c · 2026-11-25】拉丁字比中文方，同样 300px 下英文会折成两行、
        //   而标题框只有 34 高（MiddleLeft 双行会向上溢到上一行）。定宽文本一律先翻后量、
        //   装不下就缩字号，绝不换行 —— TextFit 内部现算宽度（不信 preferredWidth 旧值）。
        Text lTxt = LT(go.transform, "L", label, 26, FontStyle.Bold, new Color(1f, 0.97f, 0.92f), tx, tw, -14f, 34f);
        TextFit.Fit(lTxt, tw - 2f, 15);
        Text nTxt = LT(go.transform, "N", note, 16, FontStyle.Normal, new Color(0.88f, 0.87f, 0.84f), tx, tw, -46f, 26f);
        TextFit.Fit(nTxt, tw - 2f, 12);
        if (idx == 2)
        {
            Text sTxt = LT(go.transform, "S", L.T("回一口血，保命"), 14, FontStyle.Normal,
                new Color(UITheme.Gold.r, UITheme.Gold.g, UITheme.Gold.b, 0.88f), tx, tw, -72f, 20f);
            TextFit.Fit(sTxt, tw - 2f, 11);
        }

        // 右侧数值（乙-2 目录式）：数字在上、单位在下，贴行右缘。不留箭头、不留胶囊背景。
        // 数值列贴行右缘 18（定稿：GB_NUMRIGHT 探针已删）
        RT(go.transform, "Big", effect, 26, FontStyle.Bold, UITheme.Gold, 18f, 160f, 9f, 34f);
        RT(go.transform, "Unit", unit, 13, FontStyle.Normal, new Color(0.62f, 0.63f, 0.66f), 18f, 160f, -12f, 18f);
    }

    /// <summary>左对齐文本：left = 左边距相对行中心；top = 距行顶。放不下就换行，不许溢出。</summary>
    Text LT(Transform parent, string name, string content, int size, FontStyle fs, Color color,
        float left, float width, float top, float height, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(left, top);
        rt.sizeDelta = new Vector2(width, height);
        Text t = go.AddComponent<Text>();
        t.text = content;
        t.font = font;
        t.fontSize = size;
        t.fontStyle = fs;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        // 【2026-11-14 修】Truncate 在行高比框高大时会把**整行吃掉**
        //   （26px 字放 34 高框：实测标题整行不见）→ 改 Overflow，横向仍然 Wrap
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>右对齐文本：right = 右边距，top = 距行顶（负数向下）。</summary>
    Text RT(Transform parent, string name, string content, int size, FontStyle fs, Color color,
        float right, float width, float top, float height)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0.5f); rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-right, top);
        rt.sizeDelta = new Vector2(width, height);
        Text t = go.AddComponent<Text>();
        t.text = content;
        t.font = font;
        t.fontSize = size;
        t.fontStyle = fs;
        t.color = color;
        t.alignment = TextAnchor.MiddleRight;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    Text MakeLabel(Transform parent, string name, string content, int size, FontStyle style,
        Color color, Vector2 pos, Vector2 size2)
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
