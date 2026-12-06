using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 【P2-C3】图鉴面板 —— 五个 tab：融合 / 敌人 / 材料 / 战绩 / 成就（成就页 N4 · 2026-11-28）。
///
/// 2026-11-01 改版（鼎文逐项验收后定的）：
///   ① 配色：卡片 #1B2532 + 描边 #33465C（原来灰黑和近黑底融成一片）
///   ② 面板内加「本局进度」行（原来靠遮罩透出 HUD，遮罩改不透明后就没了）
///   ③ 融合卡底部详情上移到「紧贴卡片下沿」，并修「点格子不刷新」
///   ④ 敌人卡三段居中（左右留白）
///   ⑤ 词条卡改 3 行 × 2 列（原来单列溢出卡片）
///   ⑥ 战绩卡改左右两栏（左汇总 / 右最近 5 局），关键数值上色
///
/// 点格子 → SetDetail；未发现的格只露「基础枪 + 材料」，藏住结果名。
/// 关闭：点空白处 / Esc。
/// </summary>
public class CodexUI : MonoBehaviour
{
    public static CodexUI instance;

    /// <summary>Esc 被本面板吃掉的那一帧，暂停菜单不要跟着关（否则一次 Esc 关两层）。</summary>
    public static int lastEscFrame = -1;

    public static bool IsShowing
    {
        get { return instance != null && instance.root != null && instance.root.activeSelf; }
    }

    // ---------------- 配色（鼎文 2026-11-01 定的冷底暖金体系） ----------------
    static readonly Color ColBack = Hex("#08080C");   // 全屏遮罩
    static readonly Color ColCard = Hex("#1B2532");   // 卡片主色（深蓝灰）
    static readonly Color ColEdge = Hex("#33465C");   // 卡片描边
    static readonly Color ColCell = Hex("#141C26");   // 格底（未发现）
    static readonly Color ColCellEmpty = Hex("#10161E");  // 格底（无配方）
    // 【B4】未发现格：极淡白底（1,1,1,0.02），让未发现整片退到背景里
    static readonly Color CellUnknown = new Color(1f, 1f, 1f, 0.02f);
    // 【B4】未发现的 ? 字：TextMuted 40%
    static readonly Color CellUnknownInk = new Color(0.500f, 0.530f, 0.570f, 0.40f);
    static readonly Color ColGold = Hex("#D9B36A");   // 强调金
    static readonly Color ColInk = Hex("#E8E4DC");    // 正文
    static readonly Color ColGray = Hex("#9A968E");   // 次要
    static readonly Color ColBlue = Hex("#8FB8E8");   // 进度类数值
    static readonly Color ColGreen = Hex("#8FD18F");  // 已解锁
    static readonly Color ColRed = Hex("#C96A5A");    // 未解锁

    // ---------------- 布局（1600x900 基准） ----------------
    // 【v0.2fm · 鼎文】172x68 → 150x58、间距 8/10 → 12/12：格子缩小、更透气。
    //   6 列 = 900 + 5×12 = 960 + 行标签 150 → 1110，仍在 GridW 1240 内。
    const float CellW = 145f, GapX = 10f, GapY = 12f;
    // 【S2-c · 方案 A 补】格子加高 6px（52→58）+ 行间距 14→12：5×58+4×12 = 338（原 316），
    //   网格 470 高完全装得下；给中文放大到 24px 留出上下余量（24 的行高 34.8，文字区 42）。
    //   `GB_CELLH=52/58` 可现场对比。
    static float CellH
    {
        get
        {
            if (cellH > 0f) return cellH;
            cellH = 58f;
            string e = System.Environment.GetEnvironmentVariable("GB_CELLH");
            float v;
            if (!string.IsNullOrEmpty(e) && float.TryParse(e, out v) && v >= 40f && v <= 80f) cellH = v;
            return cellH;
        }
    }
    static float cellH;
    // 【S2-c · 2026-11-25 · 方案 A】140/14 → 145/10：6×145+5×10 = 920（与原来 6×140+5×14 相等），
    //   单元格右缘不变、整体不跑位；每格多 5px，足够装下最长的英文名（Piercing Grenade 14px = 116px）。
    const float RowLabelW = 140f;
    const float GridW = 1090f, GridH = 470f;
    const float PadX = 14f, PadY = 8f;
    // 【方案 A】格内基准字号分语言：英文 14（最长 16 字符 = 116px，装进 121px 文字区），单行不折。
    //   中文 4 字（均焰榴弹 / 穿甲狙击 …）若用 16px 只占 64px，格子看着发空 → 放大，
    //   默认 22px（4 字 88px，高 32px 仍在 36px 文字区内）；`GB_CELLFONT=20/24` 可现场比。
    static int CellFontZh
    {
        get
        {
            if (cellFontZh > 0) return cellFontZh;
            cellFontZh = 24;
            string e = System.Environment.GetEnvironmentVariable("GB_CELLFONT");
            int v;
            if (!string.IsNullOrEmpty(e) && int.TryParse(e, out v) && v >= 12 && v <= 30) cellFontZh = v;
            return cellFontZh;
        }
    }
    static int cellFontZh;
    const int CellFontEn = 14;
    const float CardW = 1300f, CardH = 588f;
    const float CardY = -22f;                         // 卡片中心（canvas 中心坐标）

    GameObject root;
    GameObject grid;
    GameObject enemyPanel, matPanel, statsPanel;
    // 【N4 · 2026-11-28】第 5 个 tab：成就页（2 列 × 10 行，无手柄格子导航）
    GameObject achPanel;
    Text[] achNameTexts, achCondTexts, achProgTexts;
    Image[] achBgs, achAccents;
    const int TabCount = 5;
    GameObject card;          // 卡片底（会换成不透明底 + 描边）
    GameObject edgeGo;        // 卡片外描边
    Text titleText;           // 图 鉴
    Text closeText;           // 底部关闭提示
    Image[] cellAccents;      // 每格左 3px 稀有度竖条
    Outline[] cellEdges;      // 每格 1px 描边（悬停变金）
    Text enemyText;
    Text[] matName, matStat, matDesc;
    Image[] matAccent;
    Text[] statLabels, statValues, statRunRows;
    Image[] statBars;                 // 最近 5 局行首的层数竖条
    Text[] kpiValues;                 // 顶部三块大数字
    Text[] recCtx;                    // 数据块的「语境行」
    Image[] recBars;                  // 数据块的「微型量表」
    const float RecBarW = 216f;
    Text collectText;                 // 底部收集行
    Text[] matRoutes;                 // 「可用 N 条路线 · 已发现 a/b」
    readonly List<Text> matIconTxt = new List<Text>();
    Image[] matBarFill;               // 收集进度条填充
    const float MatBarW = 464f;
    Text progressText;
    Button[] tabBtns;
    int curTab;   // 【v0.2fg】当前 tab，手柄 LB/RB 循环用
    Image[] tabImgs;
    Text[] tabTexts;
    Text countText;
    Text detailText;
    Font font;
    Sprite white;
    bool built;

    readonly List<WeaponDefinition> bases = new List<WeaponDefinition>();
    readonly List<FusionMaterial> mats = new List<FusionMaterial>();
    Text[] cellTexts;
    Image[] cellImgs;
    Button[] cellBtns;
    RectTransform[] cellRects;

    float progressAt;
    int testStep = -1;
    float testAt;

    static WeaponDatabase DB
    {
        get
        {
            if (GunManager.instance != null && GunManager.instance.Database != null)
                return GunManager.instance.Database;
            return Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
        lastEscFrame = -1;
    }

    public static void EnsureExists()
    {
        if (instance != null)
            return;
        var go = new GameObject("CodexUI");
        instance = go.AddComponent<CodexUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        L.OnChanged -= OnLangChanged;
        L.OnChanged += OnLangChanged;
    }

    void OnDestroy()
    {
        L.OnChanged -= OnLangChanged;
    }

    /// <summary>【S2-c · 2026-11-25】语言变了：**整只面板销毁重建**。
    ///   图鉴里 66 处文案、其中大半是「数据名 + 标签 + 进度数」拼出来的带色富文本，
    ///   逐处写刷新分支比直接重建更容易漏；而切语言只发生在暂停菜单（图鉴已关闭），
    ///   重建一次的开销完全可以忽略。重建后回到切之前那一页。</summary>
    void OnLangChanged()
    {
        if (!built || root == null) return;
        bool wasOpen = root.activeSelf;
        int tab = curTab;
        LTexts.Forget(root.transform);   // 【S2-c】先注销本面板的条目，否则 Refresh 会拿旧中文报“缺译”
        Destroy(root);
        root = null; grid = null; card = null; built = false;
        if (!wasOpen) return;
        Show();
        ShowTab(tab);
    }

    // 【v0.2fh】格子焦点
    int padCell = -1;
    float padStickX, padStickY;

    // ── 【2026-11-15 · 手柄 4tab】当前 tab 的可导航集合 ──
    //   原来只有融合页（tab 0）能用手柄：`cellBtns` 是 30 格，材料页 6 格没注册，
    //   所以推摇杆动的是**隐藏的融合格**、按 A 弹的是**枪的介绍**（实机 11-15 复现）。
    Button[] matBtns;      // 材料页 6 格的按钮
    Image[] matImgs;       // 材料页 6 格的底板（高亮用）
    Button[] navBtns;      // 当前 tab 实际参与导航的按钮
    Image[] navImgs;
    int navCols = 1;

    /// <summary>按当前 tab 切导航集合；敌人页 / 战绩页是纯文字，不参与。</summary>
    void RebuildNav()
    {
        padCell = -1;
        padStickX = 0f; padStickY = 0f;
        switch (curTab)
        {
            case 0:
                navBtns = cellBtns; navImgs = cellImgs;
                navCols = (mats != null && mats.Count > 0) ? mats.Count : 6;
                break;
            case 2:
                navBtns = matBtns; navImgs = matImgs;
                navCols = 3;
                break;
            default:
                navBtns = null; navImgs = null; navCols = 1;
                break;
        }
        if (navBtns != null && navBtns.Length == 0) { navBtns = null; navImgs = null; }
        Debug.Log("[图鉴·手柄] tab=" + curTab + " 可导航格数=" + (navBtns != null ? navBtns.Length : 0)
            + " 列数=" + navCols);
    }

    void MoveCellByStick()
    {
        // 【2026-11-15】改用「当前 tab 的导航集合」，不再写死融合页的 cellBtns
        if (navBtns == null || navBtns.Length == 0) return;

        Vector2 m = InputHub.Move;
        int dx = 0, dy = 0;
        if (m.x > 0.6f && padStickX <= 0.6f) dx = 1;
        if (m.x < -0.6f && padStickX >= -0.6f) dx = -1;
        if (m.y > 0.6f && padStickY <= 0.6f) dy = -1;
        if (m.y < -0.6f && padStickY >= -0.6f) dy = 1;
        padStickX = m.x;
        padStickY = m.y;

        if (padCell < 0)
        {
            if (dx != 0 || dy != 0) { padCell = 0; ApplyCellFocus(); }
            else return;
        }
        if (dx == 0 && dy == 0) return;

        int cols = Mathf.Max(1, navCols);
        int next = padCell + dx + dy * cols;
        if (next < 0) next = 0;
        if (next >= navBtns.Length) next = navBtns.Length - 1;
        padCell = next;

        ApplyCellFocus();

        if (navBtns[padCell] != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(navBtns[padCell].gameObject);
    }

    /// <summary>【v0.2fl · 鼎文】选中格子必须**看得见**：放大 1.06 + 金色描边。
    ///   原来只调了 EventSystem.SetSelectedGameObject，而格子的 Button 没有可见高亮
    ///   → 摇杆能移格但屏幕上毫无变化，玩家以为没反应。</summary>
    void ApplyCellFocus()
    {
        if (navImgs == null) return;
        for (int i = 0; i < navImgs.Length; i++)
        {
            var img = navImgs[i];
            if (img == null) continue;
            bool on = (i == padCell);
            img.transform.localScale = on ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;

            var ol = img.GetComponent<Outline>();
            if (on && ol == null) ol = img.gameObject.AddComponent<Outline>();
            if (ol != null)
            {
                ol.enabled = on;
                ol.effectColor = new Color(1f, 0.89f, 0.55f, 1f);
                ol.effectDistance = new Vector2(3f, -3f);
            }
        }
    }

    void Update()
    {
        // 【v0.2fg】图鉴手柄导航：LB/RB 切 tab，B 关闭（原来这个界面一行手柄代码都没有）
        if (PadFocus.Can("codex"))
        {
            PadFocus.Consume();   // 【2026-11-15】本帧按键归图鉴，防止结算页同帧读到 B 而返回封面
            if (InputHub.PadDown(InputHub.PadLB)) ShowTab((curTab + TabCount - 1) % TabCount);
            if (InputHub.PadDown(InputHub.PadRB)) ShowTab((curTab + 1) % TabCount);
            if (InputHub.PadDown(InputHub.PadB))
            {
                Hide();
                return;
            }

            // 【v0.2fh】格子导航：左摇杆/十字键移动 + A 看详情
            MoveCellByStick();
            if (padCell >= 0 && navBtns != null && padCell < navBtns.Length
                && InputHub.PadDown(InputHub.PadA))
            {
                Button cb = navBtns[padCell];
                if (cb != null)
                {
                    cb.onClick.Invoke();
                }
            }
        }

        if (!IsShowing)
            return;

        // 【2026-11-20·方向键切页】敌人页 / 战绩页是纯文字、没有格子（设计如此：
        //   30 格只属于融合页、6 格只属于材料页），只有 LB/RB 能翻会很别扭 ——
        //   键盘 ←/→ 也能切，五页一致。
        //   刻意**放在 PadFocus 仲裁之外**：跟「谁抢手柄」无关，和 Esc 同一层处理，
        //   不会被 Can() 在手柄焦点被别的面板占住时挡掉。
        if (Input.GetKeyDown(KeyCode.LeftArrow))
        {
            Dbg.Log("[CODEX] ← 切页 tab=" + ((curTab + TabCount - 1) % TabCount));
            ShowTab((curTab + TabCount - 1) % TabCount);
        }
        if (Input.GetKeyDown(KeyCode.RightArrow))
        {
            Dbg.Log("[CODEX] → 切页 tab=" + ((curTab + 1) % TabCount));
            ShowTab((curTab + 1) % TabCount);
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Hide();
            lastEscFrame = Time.frameCount;
        }

        // 进度行每 0.5s 刷一次（关卡/波次会变）
        if (Time.unscaledTime - progressAt > 0.5f)
        {
            progressAt = Time.unscaledTime;
            RefreshProgress();
        }

        // 【自测】GB_CODEX_TEST=1：自动对 3 个格子做"射线 + 点击"，把命中与结果打进日志
        if (Application.isPlaying && System.Environment.GetEnvironmentVariable("GB_CODEX_TEST") == "1")
        {
            if (testStep < 0)
            {
                testStep = 0;
                testAt = Time.unscaledTime + 1.2f;
            }
            else if (testStep < 3 && Time.unscaledTime >= testAt)
            {
                RunClickTest(testStep);
                testStep++;
                testAt = Time.unscaledTime + 0.8f;
            }
        }
    }

    public void Show()
    {
        Collect();
        if (!built)
            TryBuild();
        if (!built || root == null)
            return;

        Refresh();
        ShowTab(0);      // 每次打开回到「融合」页
        // 【自测】GB_CODEX_TAB=1/2/3：开机直接落到指定 tab（截图验收用）
        string tabEnv = System.Environment.GetEnvironmentVariable("GB_CODEX_TAB");
        int tabN;
        if (!string.IsNullOrEmpty(tabEnv) && int.TryParse(tabEnv, out tabN) && tabN >= 1 && tabN <= TabCount - 1)
            ShowTab(tabN);
        root.SetActive(true);
        PanelFade.In(root);   // 【C3】0.15s 淡入 + 上浮 12px
        RefreshProgress();
        UiSfx.Open();    // 【P2.5-80】
    }

    const float CardWNarrow = 700f;
    const float CardWAch = 820f;   // 【gh27 · 2026-11-28】成就页内容只有 754 宽（两列 × 364 + 26），
    //   卡片还沿用 1300 → 两侧各空 273，鼎文说「外框没随内容缩」。改成 820，两侧各留 33。
    const float CardHEnemy = 620f, CardHMat = 420f;   // 【P413i】660 → 620：下边框上移，避开底部提示带

    /// <summary>【B3 同批】按 tab 把卡片/标题/tab 条/详情行一起改尺寸（内容宽度决定卡片宽度）。</summary>
    void ApplyTabLayout(int tab)
    {
        float cw = tab == 4 ? CardWAch : ((tab == 0 || tab == 3) ? CardW : CardWNarrow);
        float ch = tab == 0 ? CardH : (tab == 1 ? CardHEnemy : (tab == 2 ? CardHMat : CardH));

        // 【P413h】敌人页**只向下长**：卡片顶边钉死在融合页的同一条线（CardY + CardH/2），
        //   否则居中放大 660 会把顶边顶到 tab 条上面，压住「融合/敌人/材料/战绩/成就」五个字。
        float baseTop = CardY + CardH * 0.5f;
        float cy = (tab == 1) ? baseTop - ch * 0.5f : CardY;

        if (edgeGo != null)
        {
            var ert = edgeGo.GetComponent<RectTransform>();
            ert.sizeDelta = new Vector2(cw + 4f, ch + 4f);
            ert.anchoredPosition = new Vector2(0f, cy);
        }
        if (card != null)
        {
            var crt = card.GetComponent<RectTransform>();
            crt.sizeDelta = new Vector2(cw, ch);
            crt.anchoredPosition = new Vector2(0f, cy);
        }

        if (titleText != null)
        {
            var rt = titleText.rectTransform;
            rt.sizeDelta = new Vector2(Mathf.Min(560f, cw * 0.5f), 46f);
            rt.anchoredPosition = new Vector2(-cw * 0.5f + 40f + rt.sizeDelta.x * 0.5f, 393f);
        }
        if (progressText != null)
        {
            var rt = progressText.rectTransform;
            rt.sizeDelta = new Vector2(Mathf.Min(600f, cw * 0.5f), 40f);
            rt.anchoredPosition = new Vector2(cw * 0.5f - 40f - rt.sizeDelta.x * 0.5f, 393f);
        }
        if (tabBtns != null)
        {
            // 【gh27】step 按「按钮数」算：原来除以 4，5 个页签时会比卡片宽（cw 820 时 932 > 820）。
            float step = cw >= 1200f ? 188f : Mathf.Min(188f, (cw - 40f) / tabBtns.Length + 8f);
            float left = -step * (tabBtns.Length - 1) * 0.5f;
            for (int i = 0; i < tabBtns.Length; i++)
            {
                if (tabBtns[i] == null) continue;
                var rt = tabBtns[i].GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(Mathf.Min(180f, step - 8f), 44f);
                rt.anchoredPosition = new Vector2(left + i * step, 304f);
                if (tabTexts != null && tabTexts[i] != null)
                {
                    tabTexts[i].fontSize = 21;                                   // 先回原字号，否则会越切越小
                    FitLabelWidth(tabTexts[i], rt.sizeDelta.x - 12f, 15);        // 卡片变窄后「Achievements」逐级缩
                }
            }
        }
        if (countText != null) countText.rectTransform.anchoredPosition = new Vector2(0f, 351f);
        if (detailText != null)
        {
            // 【i18n-2 · 2026-11-26】58 → 84 高、中心上移 8：材料详情是 3 行（21px × 1.15 行距 ≈ 73），
            //   原来 58 的框装不下，第三行「5 routes · found 5/5」溢到下面和「点空白处关闭」撞在一起。
            detailText.rectTransform.sizeDelta = new Vector2(cw - 80f, 84f);
            detailText.rectTransform.anchoredPosition =
                new Vector2(0f, (tab == 1 ? cy : 0f) - ch * 0.5f + 74f);
        }
        if (closeText != null)
        {
            // 【S3·B03b】+6 → +12：24 高的提示在 +6 时下半 6px 压在卡片底边上（视觉上像出框）
            closeText.rectTransform.sizeDelta = new Vector2(cw - 80f, 24f);
            closeText.rectTransform.anchoredPosition =
                new Vector2(0f, (tab == 1 ? cy : 0f) - ch * 0.5f + 12f);
        }
        if (enemyPanel != null)
        {
            var ep = enemyPanel.GetComponent<RectTransform>();
            // 【P413i】敌人页文字框少留 30 但卡片矮了 40 ⇒ box 仍 ≥ pref(453)，见 [ENEMY] 日志
            // 【S3·B03b · 2026-11-26】敌人页文字框高度 ch-120 → ch-96：
            //   实测（EN），三只怪全解锁时 pref=518 > box=460，最后一行压到卡片底沿、
            //   和「点空白处 / Esc 关闭」贴到一起 —— 鼎文真机上看到的就是这行像出框。
            ep.sizeDelta = new Vector2(cw - 80f, tab == 1 ? ch - 96f : ch - 150f);
            ep.anchoredPosition = new Vector2(0f, cy);
        }

        // 【gh27】成就面板也跟着收（原来固定 GridW=1090，比内容宽 336）
        if (achPanel != null)
        {
            var ap = achPanel.GetComponent<RectTransform>();
            ap.sizeDelta = new Vector2(cw - 40f, GridH);
            ap.anchoredPosition = new Vector2(0f, cy);
        }
        if (enemyText != null)
        {
            enemyText.rectTransform.offsetMin = new Vector2(28f, 16f);
            enemyText.rectTransform.offsetMax = new Vector2(-28f, -20f);
            if (tab == 1)
            {
                FitEnemyText();     // 【S3·B03b】先按最终框高/框宽压字号，再打日志（日志里是压完的值）
                Debug.Log("[ENEMY] pref=" + enemyText.preferredHeight.ToString("0")
                    + " box=" + enemyText.rectTransform.rect.height.ToString("0")
                    + " 字号=" + enemyText.fontSize
                    + " 卡片高=" + ch.ToString("0")
                    + " 卡底(local)=" + (cy - ch * 0.5f).ToString("0"));
            }
        }
        if (matPanel != null)
            matPanel.GetComponent<RectTransform>().sizeDelta = new Vector2(cw - 80f, ch - 150f);

    }

    /// <summary>【S3·B03b】敌人页正文自适应字号：名字行是绝对 &lt;size=28&gt;，不受 base 字号影响；
    ///   正文/首见行是 base 字号，所以缩 base 只压正文，层级关系不变。<br/>
    ///   为什么必须做：这段文字量大且随语言变化（EN 比 ZH 多约 30px），固定 20px 时 pref 会超框
    ///   → Unity 的 verticalOverflow=Overflow 会把最后一行画到框外，看起来就是「最后一行出框」。</summary>
    void FitEnemyText()
    {
        if (enemyText == null) return;
        var rt = enemyText.rectTransform;
        float boxH = rt.rect.height;
        if (boxH <= 1f) return;

        int size = 20;
        enemyText.fontSize = size;
        for (int guard = 0; guard < 8; guard++)
        {
            if (enemyText.preferredHeight <= boxH - 8f || size <= 14) break;   // 留 8px 余量
            size--;
            enemyText.fontSize = size;
        }
        Debug.Log("[ENEMY] fit fontSize=" + size + " pref=" + enemyText.preferredHeight.ToString("0")
            + " box=" + boxH.ToString("0"));
    }

    /// <summary>
    /// 【B3】由枪的主题色反推 4 档稀有度色（数据表没有 rarity 字段）。
    ///   第一版按色相分 → 30 格几乎全落金色（枪色普遍偏暖）。改为按**亮度**四等分，
    ///   保证四档都有分布：<0.34 普通灰 / <0.52 精良蓝 / <0.70 稀有紫 / 其余 史诗金。
    /// </summary>
    static float[] rarityTiers;   // 25 / 50 / 75 分位亮度

    static float Lum(Color c) { return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b; }

    /// <summary>用当前 30 格的真实亮度算四分位阈值，保证四档均匀分布。</summary>
    void EnsureRarityTiers()
    {
        WeaponDatabase db = DB;
        if (db == null || bases == null || mats == null) return;
        var lums = new System.Collections.Generic.List<float>();
        for (int r = 0; r < bases.Count; r++)
            for (int c = 0; c < mats.Count; c++)
            {
                WeaponDefinition w = db.ResolveFusion(bases[r].id, mats[c].id);
                if (w != null) lums.Add(Lum(w.cardColor));
            }
        if (lums.Count < 4) { rarityTiers = new float[] { 0.34f, 0.52f, 0.70f }; return; }
        lums.Sort();
        rarityTiers = new float[]
        {
            lums[Mathf.Clamp(Mathf.RoundToInt(lums.Count * 0.25f), 0, lums.Count - 1)],
            lums[Mathf.Clamp(Mathf.RoundToInt(lums.Count * 0.50f), 0, lums.Count - 1)],
            lums[Mathf.Clamp(Mathf.RoundToInt(lums.Count * 0.75f), 0, lums.Count - 1)]
        };
    }

    static Color RarityColor(Color c)
    {
        if (rarityTiers == null) return Hex("#8A939E");
        float lum = Lum(c);
        if (lum <= rarityTiers[0]) return Hex("#8A939E");   // 普通 · 灰
        if (lum <= rarityTiers[1]) return Hex("#6FA8DC");   // 精良 · 蓝
        if (lum <= rarityTiers[2]) return Hex("#9B7BD4");   // 稀有 · 紫
        return Hex("#E8C36A");                              // 史诗 · 金
    }

    /// <summary>把 4 档计数打进日志，确认分布不再全挤一档。</summary>
    void LogRaritySpread()
    {
        WeaponDatabase db = DB;
        if (db == null || bases == null || mats == null) return;
        EnsureRarityTiers();
        int[] n = new int[4];
        for (int r = 0; r < bases.Count; r++)
            for (int c = 0; c < mats.Count; c++)
            {
                WeaponDefinition w = db.ResolveFusion(bases[r].id, mats[c].id);
                if (w == null) continue;
                float lum = Lum(w.cardColor);
                n[(rarityTiers != null && lum > rarityTiers[0]) ? ((lum > rarityTiers[1]) ? ((lum > rarityTiers[2]) ? 3 : 2) : 1) : 0]++;
            }
        Debug.Log("[RARITY] 普通=" + n[0] + " 精良=" + n[1] + " 稀有=" + n[2] + " 史诗=" + n[3]);
    }

    /// <summary>tab：0=融合 1=敌人 2=词条 3=战绩</summary>
    /// <summary>【B4】给探针用：面板是否已经建好（grid 非空）。</summary>
    public bool IsBuilt { get { return grid != null; } }

    public void ShowTab(int tab)
    {
        if (grid == null) return;
        grid.SetActive(tab == 0);
        if (enemyPanel != null) enemyPanel.SetActive(tab == 1);
        if (matPanel != null) matPanel.SetActive(tab == 2);
        if (statsPanel != null) statsPanel.SetActive(tab == 3);
        if (achPanel != null) achPanel.SetActive(tab == 4);

        // 【修·2026-11-01】「点任意格子查看详情」只属于融合页
        if (detailText != null)
        {
            detailText.gameObject.SetActive(tab == 0 || tab == 2);
            if (tab == 0) detailText.text = L.T("点任意格子查看详情");
            if (tab == 2) detailText.text = L.T("点任意材料格查看说明与路线");
        }

        if (tab == 1) RefreshEnemyTab();
        if (tab == 2) RefreshMatTab();
        if (tab == 3) RefreshStatsTab();
        if (tab == 4) RefreshAchTab();

        // 【B4 取证】GB_CODEXDBG=1：打印面板与各分区的位置尺寸（只在探针里开）
        if (System.Environment.GetEnvironmentVariable("GB_CODEXDBG") == "1" && root != null)
        {
            var crt = root.GetComponent<RectTransform>();
            var cv = root.GetComponentInParent<Canvas>();
            Debug.Log("[图鉴] tab=" + tab + " | canvas=" + (cv != null ? cv.name : "-")
                + " | rootRect=" + crt.rect.width.ToString("0") + "x" + crt.rect.height.ToString("0")
                + " @ " + crt.anchoredPosition.ToString("0")
                + " | scale=" + crt.localScale.x.ToString("F2"));
            for (int ci = 0; ci < root.transform.childCount; ci++)
            {
                var ch = root.transform.GetChild(ci) as RectTransform;
                if (ch == null) continue;
                Debug.Log("[图鉴]  child " + ch.name + " pos=" + ch.anchoredPosition.ToString("0")
                    + " sz=" + ch.sizeDelta.ToString("0") + " act=" + (ch.gameObject.activeSelf ? 1 : 0));
            }
        }

        ApplyTabLayout(tab);
        curTab = tab;
        // 【2026-11-15 · 手柄 4tab】切页后重建手柄导航集合（融合 30 格 / 材料 6 格 / 其它不导航）
        RebuildNav();
        // 选中 tab 高亮
        if (tabImgs != null)
        {
            for (int i = 0; i < tabImgs.Length; i++)
            {
                bool on = i == tab;
                if (tabImgs[i] != null)
                    tabImgs[i].color = on ? Hex("#2C3A4C") : Hex("#1F2733");
                if (tabTexts[i] != null)
                    tabTexts[i].color = on ? ColGold : Hex("#B6B2AA");
            }
        }

        if (countText != null)
        {
            if (tab == 0) countText.text = L.T("已发现 {0} / {1}", FusionCodex.Count, DB != null ? FusionCodex.Total(DB) : 0);
            else if (tab == 1) countText.text = L.T("已遇到 {0} / 3 类", SeenEnemyCount());
            else if (tab == 2) countText.text = L.T("材料 {0} 种", mats != null ? mats.Count : 0);
            else if (tab == 3) countText.text = "";
            else countText.text = L.T("累计成就 {0} / 20", Achievements.UnlockedCount);
        }
        Debug.Log("[图鉴] tab=" + tab);
    }

    static int SeenEnemyCount()
    {
        int n = 0;
        for (int i = 0; i < 3; i++) if (MetaProgress.EnemySeen((EnemyKind)i)) n++;
        return n;
    }

    public void Hide()
    {
        if (root != null)
            root.SetActive(false);
        UiSfx.Close();   // 【P2.5-80】
        if (PauseMenu.instance != null)
            PauseMenu.instance.OnCodexClosed();
    }

    // ------------------------------------------------------------
    // 数据
    // ------------------------------------------------------------

    void Collect()
    {
        bases.Clear();
        mats.Clear();

        WeaponDatabase db = DB;
        if (db == null)
            return;

        for (int i = 0; i < db.recipes.Count; i++)
        {
            FusionRecipe r = db.recipes[i];
            if (r == null)
                continue;
            WeaponDefinition b = db.Find(r.baseGunId);
            if (b != null && !bases.Contains(b))
                bases.Add(b);
        }

        for (int i = 0; i < db.materials.Count; i++)
        {
            FusionMaterial m = db.materials[i];
            if (m != null && !mats.Contains(m))
                mats.Add(m);
        }
    }

    // ------------------------------------------------------------
    // 构建
    // ------------------------------------------------------------

    void TryBuild()
    {
        Canvas canvas = UiScaler.Main();
        if (canvas == null || bases.Count == 0 || mats.Count == 0)
        {
            if (System.Environment.GetEnvironmentVariable("GB_CODEXDBG") == "1")
                Debug.Log("[图鉴] build 跳过：canvas=" + (canvas != null ? canvas.name : "null")
                    + " bases=" + bases.Count + " mats=" + mats.Count);
            return;
        }

        font = CjkFont.Get();
        white = MakeWhiteSprite();

        root = CreateUI("CodexRoot", canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var nested = root.AddComponent<Canvas>();
        nested.overrideSorting = true;
        nested.sortingOrder = 6600;          // 盖在暂停(5000)/结算(6000)/军械库(6500)之上
        root.AddComponent<GraphicRaycaster>();

        var dim = root.AddComponent<Image>();
        dim.sprite = white;
        dim.color = ColBack;
        dim.raycastTarget = true;

        var dimBtn = root.AddComponent<Button>();
        dimBtn.targetGraphic = dim;
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(Hide);

        // ---- 卡片：先铺描边（大 4px），再叠主色（内缩 2px）→ 得到 2px 实线边
        edgeGo = CreateUI("CardEdge", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(CardW + 4f, CardH + 4f));
        var edgeImg = edgeGo.AddComponent<Image>();
        edgeImg.sprite = white;
        edgeImg.color = ColEdge;
        edgeImg.raycastTarget = true;

        card = CreateUI("Card", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(CardW, CardH));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = white;
        cardImg.color = ColCard;
        cardImg.raycastTarget = true;

        // ---- 标题 + 本局进度
        titleText = CreateLabel(root.transform, "Title", L.T("图 鉴"), 38, FontStyle.Bold, ColInk, TextAnchor.MiddleLeft);
        SetRect(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-650f + 320f, 393f), new Vector2(560f, 46f));

        progressText = CreateLabel(root.transform, "Progress", "", 19, FontStyle.Normal, ColGray, TextAnchor.MiddleRight);
        SetRect(progressText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(650f - 340f, 393f), new Vector2(600f, 40f));

        countText = CreateLabel(root.transform, "Count", "", 20, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter);
        SetRect(countText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 351f), new Vector2(900f, 30f));

        // ---- tab 条
        tabBtns = new Button[TabCount];
        tabImgs = new Image[TabCount];
        tabTexts = new Text[TabCount];
        string[] tabNames = { L.T("融合"), L.T("敌人"), L.T("材料"), L.T("战绩"), L.T("成就") };
        for (int i = 0; i < TabCount; i++)
        {
            int idx = i;
            var tb = CreateUI("Tab" + i, root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-(TabCount - 1) * 0.5f * 188f + i * 188f, 304f), new Vector2(180f, 44f));
            var timg = tb.AddComponent<Image>();
            timg.sprite = white;
            timg.color = Hex("#1F2733");
            var tbtn = tb.AddComponent<Button>();
            tbtn.targetGraphic = timg;
            tbtn.transition = Selectable.Transition.None;
            tbtn.onClick.AddListener(() => ShowTab(idx));
            var ttxt = CreateLabel(tb.transform, "T", tabNames[i], 21, FontStyle.Bold, Hex("#B6B2AA"), TextAnchor.MiddleCenter);
            SetRect(ttxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            tabBtns[i] = tbtn;
            tabImgs[i] = timg;
            tabTexts[i] = ttxt;
        }

        // ---- 融合网格
        grid = CreateUI("Grid", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(GridW, GridH));

        float halfW = GridW * 0.5f;
        float halfH = GridH * 0.5f;
        float rowLabelX = -halfW + RowLabelW * 0.5f;
        // 内容整体垂直居中：表头顶 20、末行底 20 ⇒ 上下留白相等
        float colHeaderY = halfH - 36f;
        float firstRowY = colHeaderY - 28f - CellH * 0.5f;   // 【B4】列头 32→28，间距同步 34→28

        for (int c = 0; c < mats.Count; c++)
        {
            var t = CreateLabel(grid.transform, "ColHead" + c, L.T(mats[c].displayName), 17, FontStyle.Bold,
                Hex("#8FA8C4"), TextAnchor.MiddleCenter);
            SetRect(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(CellX(c, halfW), colHeaderY), new Vector2(CellW, 28f));
        }

        cellTexts = new Text[bases.Count * mats.Count];
        cellAccents = new Image[cellTexts.Length];
        cellEdges = new Outline[cellTexts.Length];
        cellImgs = new Image[cellTexts.Length];
        cellBtns = new Button[cellTexts.Length];
        cellRects = new RectTransform[cellTexts.Length];

        for (int r = 0; r < bases.Count; r++)
        {
            float y = firstRowY - r * (CellH + GapY);

            var row = CreateLabel(grid.transform, "RowHead" + r, L.T(bases[r].displayName), 19, FontStyle.Bold,
                Hex("#E3D6BE"), TextAnchor.MiddleRight);
            SetRect(row.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(rowLabelX, y), new Vector2(RowLabelW - 12f, CellH));
            // 【N4 · 2026-11-28】英文枪名比中文长（Grenade Launcher 需 168px > 框 128px）：
            //   只缩这一行的字号，不挪格子、不改版式。判据 = preferredWidth > 容器宽。
            FitLabelWidth(row, RowLabelW - 12f, 13);

            for (int c = 0; c < mats.Count; c++)
            {
                int idx = r * mats.Count + c;
                int rr = r, cc = c;

                var cell = CreateUI("Cell" + rr + "_" + cc, grid.transform, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(CellX(c, halfW), y), new Vector2(CellW, CellH));

                var img = cell.AddComponent<Image>();
                img.sprite = UITheme.Rounded(96, 96, 6f);   // 【P413d】小圆角 6（与增益卡同一套语汇）
                img.type = Image.Type.Sliced;
                img.color = CellUnknown;
                img.raycastTarget = true;     // 显式声明：格子必须能收点击
                cellImgs[idx] = img;
                cellRects[idx] = cell.GetComponent<RectTransform>();

                // 【v0.2fm】不再是一块纯色：左侧 3px 状态色条 + 1px 细边
                var accent = CreateUI("Accent", cell.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(2.5f, 0f), new Vector2(3f, CellH - 8f));
                var accentImg = accent.AddComponent<Image>();
                accentImg.sprite = white;
                accentImg.color = new Color(0.55f, 0.68f, 0.82f, 0.55f);
                accentImg.raycastTarget = false;
                cellAccents[idx] = accentImg;

                var cellOl = cell.AddComponent<Outline>();
                cellOl.effectColor = new Color(1f, 1f, 1f, 0.10f);
                cellOl.effectDistance = new Vector2(1f, -1f);
                cellEdges[idx] = cellOl;

                var btn = cell.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                btn.onClick.AddListener(() => SetDetail(rr, cc));
                cellBtns[idx] = btn;

                // 【方案 A】英文名一律单行：去掉 bestFit（它会选“两行放得下”而不是“缩到一行”），
                //   改 Overflow + 调用处 TextFit.Fit 兜底。内边距 22/14 → 12/12：文字区 121×36 且严格居中。
                var txt = CreateLabel(cell.transform, "T", "?", L.IsEN ? CellFontEn : CellFontZh, FontStyle.Bold, ColInk, TextAnchor.MiddleCenter);
                SetRect(txt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                txt.rectTransform.offsetMin = new Vector2(12f, PadY);
                txt.rectTransform.offsetMax = new Vector2(-12f, -PadY);
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                txt.lineSpacing = 1.05f;
                txt.resizeTextForBestFit = false;
                cellTexts[idx] = txt;

                // 【B3 同批】悬停：放大 1.05 + 外发光 + 描边转金；选中由 SetDetail 落亮边
                var hv = cell.AddComponent<CodexCellHover>();
                hv.rt = cell.GetComponent<RectTransform>();
                hv.edge = cellOl;
                hv.edgeOff = new Color(1f, 1f, 1f, 0.10f);
            }
        }

        // ---- 敌人页：整块居中（三段各自居中，左右留白）
        enemyPanel = CreateUI("EnemyPanel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(GridW, GridH));
        enemyText = CreateLabel(enemyPanel.transform, "T", "", 20, FontStyle.Normal, ColInk, TextAnchor.UpperCenter);
        SetRect(enemyText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        enemyText.rectTransform.offsetMin = new Vector2(90f, 20f);
        enemyText.rectTransform.offsetMax = new Vector2(-90f, -20f);
        enemyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        enemyText.verticalOverflow = VerticalWrapMode.Overflow;
        enemyText.lineSpacing = 1.10f;
        enemyText.supportRichText = true;

        // ---- 词条页：3 行 × 2 列
        matPanel = CreateUI("MatPanel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(GridW, GridH));
        BuildMatCells();

        // ---- 战绩页：左右两栏
        statsPanel = CreateUI("StatsPanel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(GridW, GridH));
        BuildStatsPanel();

        // ---- 成就页（N4 · 2026-11-28）：2 列 × 10 行，纯展示、不吃手柄格子导航
        achPanel = CreateUI("AchPanel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(GridW, GridH));
        BuildAchPanel();

        enemyPanel.SetActive(false);
        matPanel.SetActive(false);
        statsPanel.SetActive(false);
        achPanel.SetActive(false);

        // ---- 底部详情：紧贴卡片下沿，**两行居中**（鼎文：靠左不好看）
        detailText = CreateLabel(root.transform, "Detail", L.T("点任意格子查看详情"), 21, FontStyle.Normal,
            ColGray, TextAnchor.MiddleCenter);
        SetRect(detailText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -352f), new Vector2(1240f, 58f));
        detailText.horizontalOverflow = HorizontalWrapMode.Wrap;
        detailText.verticalOverflow = VerticalWrapMode.Overflow;
        detailText.lineSpacing = 1.15f;
        detailText.supportRichText = true;

        closeText = CreateLabel(root.transform, "Close", L.T("点空白处 / Esc 关闭"), 17, FontStyle.Normal,
            Hex("#6E6A62"), TextAnchor.MiddleRight);
        SetRect(closeText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -404f), new Vector2(1240f, 24f));

        root.SetActive(false);
        built = true;
    }

    static float CellX(int c, float halfW)
    {
        return -halfW + RowLabelW + 10f + c * (CellW + GapX) + CellW * 0.5f;
    }

    // ------------------------------------------------------------
    // 敌人页（居中三段）
    // ------------------------------------------------------------

    void RefreshEnemyTab()
    {
        if (enemyText == null) return;
        string[] names = { L.T("突袭兵"), L.T("盾卫 · 法师 · 召唤者"), L.T("巨像") };
        string[] tips =
        {
            L.T("成群、跑得快；先清边缘，别被绕后"),
            L.T("盾兵要绕后打（正面减伤 60%）；法师优先点掉"),
            L.T("免疫控制（冰冻/减速无效）+ 骨甲（每次受伤 −35%，狙击无视）\n换高单发或穿透")
        };
        string[] firstSeen = { L.T("第 1 层"), L.T("第 2 层"), L.T("第 2 层（分波起）") };

        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 3; i++)
        {
            bool seen = MetaProgress.EnemySeen((EnemyKind)i);
            if (seen)
            {
                sb.AppendLine("<size=28><b><color=#EFE4C8>" + names[i] + "</color></b></size>");
                sb.AppendLine("<color=#9A968E>" + L.T("首次出现") + "　" + firstSeen[i] + "</color>");
                sb.AppendLine("<color=#D9B36A>" + tips[i] + "</color>");
            }
            else
            {
                sb.AppendLine("<size=28><b><color=#6E6A62>？？？</color></b></size>");
                sb.AppendLine("<color=#6E6A62>" + L.T("继续通关就会遇到") + "</color>");
            }
            if (i < 2) sb.AppendLine("<size=12> </size>");   // 【P413d】段间留白改小间隔，整块压进卡片内
        }
        enemyText.text = sb.ToString();
        FitEnemyText();   // 【S3·B03b】解锁新怪后文字变长，重新压字号
    }

    // ------------------------------------------------------------
    // 词条页（3 行 × 2 列）
    // ------------------------------------------------------------

    /// <summary>
    /// 【B3 预览】6 套材料格方案：
    ///   A 族 = 单行 6 格（960 宽），B 族 = 3 列 × 2 行；
    ///   1 = 纯净格 / 2 = 图标格 / 3 = 进度格。
    /// </summary>
    /// <summary>
    /// 【B3 定稿 · 3 列 × 2 行 · 图标格】材料页与图鉴同一套语汇（150×58 / 16px 级字号 / 冷蓝灰格底）。
    ///   单元：格底 `#10161E` + 1px `#2A3644` 描边 + 左 26×26 材料色方块（压暗 45%）
    ///         + 材料名 15px + 右上解锁状态 + 右下「已发现 / 总数」。
    ///   详细信息（说明 / 路线 / 进度）走底部详情行，点格子才显示。
    /// </summary>
    void BuildMatCells()
    {
        int n = mats.Count;
        matName = new Text[n];
        matStat = new Text[n];
        matDesc = new Text[n];
        matAccent = new Image[n];
        matRoutes = new Text[n];
        matBarFill = new Image[n];
        matIconTxt.Clear();

        const float CW = 150f, CHH = 58f, GAPX = 12f, GAPY = 18f;

        for (int i = 0; i < n; i++)
        {
            int col = i % 3, row = i / 3;
            float x = (col - 1) * (CW + GAPX);
            float y = (row == 0 ? 1f : -1f) * (CHH + GAPY) * 0.5f;

            var cell = CreateUI("Mat" + i, matPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, y), new Vector2(CW, CHH));

            var bg = cell.AddComponent<Image>();
            bg.sprite = UITheme.Rounded(96, 96, 4f);    // 【P413d】小圆角 4，与图鉴格统一
            bg.type = Image.Type.Sliced;
            bg.color = Hex("#10161E");
            bg.raycastTarget = true;

            var ol = cell.AddComponent<Outline>();
            ol.effectColor = Hex("#2A3644");
            ol.effectDistance = new Vector2(1f, -1f);

            int idx = i;
            var btn = cell.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => ShowMatDetail(idx));
            btn.onClick.AddListener(UiSfx.Click);

            // 【2026-11-15 · 手柄 4tab】登记进材料页导航集合
            if (matBtns == null || matBtns.Length != n) { matBtns = new Button[n]; matImgs = new Image[n]; }
            matBtns[i] = btn;
            matImgs[i] = bg;

            // 左侧材料色方块
            var icon = CreateUI("Icon", cell.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(26f, 0f), new Vector2(26f, 26f));
            var ig = icon.AddComponent<Image>();
            ig.sprite = UITheme.Rounded(64, 64, 4f);
            ig.type = Image.Type.Sliced;
            ig.color = Hex("#1A2230");
            ig.raycastTarget = false;
            var it = CreateLabel(icon.transform, "I", "", 13, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter);
            SetRect(it.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            matIconTxt.Add(it);

            matAccent[i] = null;

            // 【修·溢字】三槽位必须互不重叠：名 46..104 / 状态 108..142 / 计数 108..142（上下两行）
            matName[i] = CreateLabel(cell.transform, "N", "", 14, FontStyle.Bold, ColInk, TextAnchor.MiddleLeft);
            SetRect(matName[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(75f, 1f), new Vector2(58f, 22f));

            // 右缘必须 ≤ 格半宽 75 − 6 留白 → 中心 52（-23 偏移），区间 110..144（左缘起算）
            matStat[i] = CreateLabel(cell.transform, "S", "", 10, FontStyle.Normal, Hex("#8E8A82"), TextAnchor.MiddleRight);
            SetRect(matStat[i].rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-23f, 13f), new Vector2(34f, 16f));

            matRoutes[i] = CreateLabel(cell.transform, "R", "", 11, FontStyle.Bold, ColGold, TextAnchor.MiddleRight);
            SetRect(matRoutes[i].rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-23f, -13f), new Vector2(34f, 16f));

            // 说明不在格内显示（走详情行），留个空对象占位保持接口
            matDesc[i] = CreateLabel(cell.transform, "D", "", 10, FontStyle.Normal, ColGray, TextAnchor.MiddleCenter);
            SetRect(matDesc[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 999f), new Vector2(10f, 10f));

            if (System.Environment.GetEnvironmentVariable("GB_CODEXDBG") == "1")
            {
                Debug.Log("[MATSLOT] cell" + i + " w=" + CW
                    + " name=" + RectSpan(matName[i].rectTransform, CW)
                    + " stat=" + RectSpan(matStat[i].rectTransform, CW)
                    + " routes=" + RectSpan(matRoutes[i].rectTransform, CW));
            }

            var dummy = CreateUI("BarFill", cell.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 999f), new Vector2(2f, 2f));
            var di = dummy.AddComponent<Image>();
            di.color = ColGold;
            di.raycastTarget = false;
            matBarFill[i] = di;
        }
    }

    /// <summary>把一个 Text 在父格里的横向占用区间打印成「左..右」（格宽 cw，局部 x 从左缘算）。</summary>
    static string RectSpan(RectTransform rt, float cw)
    {
        if (rt == null) return "-";
        Vector2 amin = rt.anchorMin, amax = rt.anchorMax;
        float left = (amin.x - 0.5f) * cw + rt.anchoredPosition.x - rt.sizeDelta.x * rt.pivot.x;
        float right = left + rt.sizeDelta.x;
        return left.ToString("0") + ".." + right.ToString("0");
    }

    /// <summary>【实测】真点一遍：融合格 → 材料格，把详情行内容打进日志。</summary>
    public void DebugClickAll()
    {
        Refresh();
        ShowTab(0);
        if (cellBtns != null && cellBtns.Length > 7 && cellBtns[7] != null)
        {
            cellBtns[7].onClick.Invoke();
            Debug.Log("[CLICK] 融合格#7 → " + (detailText != null ? detailText.text : "null"));
        }
        ShowTab(2);
        if (matName != null)
        {
            for (int i = 0; i < matName.Length; i++)
            {
                if (matName[i] == null) continue;
                Button b = matName[i].transform.parent.GetComponent<Button>();
                if (b == null) { Debug.Log("[CLICK] 材料#" + i + " 没挂 Button"); continue; }
                b.onClick.Invoke();
                Debug.Log("[CLICK] 材料#" + i + " → " + (detailText != null ? detailText.text.Replace("\n", " / ") : "null"));
            }
        }
        ShowTab(2);
    }

    /// <summary>【i18n-2 取证】选中第 i 个材料并**保持**选中态（DebugClickAll 末尾会 ShowTab 重置，拍不到）。
    ///   专供 GB_CODEXMAT：验「3 行详情 + 右下关闭提示」在英文下不重叠。</summary>
    public void DebugSelectMaterial(int i)
    {
        ShowTab(2);
        ShowMatDetail(i);
        Debug.Log("[CODEX] 选中材料#" + i + " → " + (detailText != null ? detailText.text.Replace("\n", " / ") : "null"));
    }

    /// <summary>【B3】点材料格 → 底部详情行：名称 / 说明 / 路线 / 进度。</summary>
    void ShowMatDetail(int i)
    {
        if (detailText == null || mats == null || i < 0 || i >= mats.Count) return;
        FusionMaterial m = mats[i];
        if (m == null) return;

        bool unlocked = MetaUnlock.IsMaterialUnlocked(m.id);
        int total = 0, found = 0;
        WeaponDatabase db = DB;
        if (db != null && db.recipes != null)
        {
            for (int k = 0; k < db.recipes.Count; k++)
            {
                FusionRecipe rec = db.recipes[k];
                if (rec == null || rec.materialId != m.id) continue;
                total++;
                if (FusionCodex.Has(rec.resultId)) found++;
            }
        }

        string txt = "<b>" + L.T(m.displayName) + "</b>　"
            + (unlocked ? "<color=#7ED88B>" + L.T("已解锁") + "</color>"
                        : "<color=#D24B45>" + L.T("未解锁 · 去军械库") + "</color>");
        if (!string.IsNullOrEmpty(m.description))
            txt += "\n" + L.T(m.description);
        txt += "\n" + L.T("可用 {0} 条路线 · 已发现 {1} / {2}", total, found, total);
        detailText.text = txt;
    }

    void RefreshMatTab()
    {
        if (matName == null) return;
        WeaponDatabase db = DB;
        for (int i = 0; i < matName.Length; i++)
        {
            var m = mats[i];
            if (m == null) continue;
            bool unlocked = MetaUnlock.IsMaterialUnlocked(m.id);

            matName[i].text = L.T(m.displayName);
            matName[i].color = unlocked ? ColInk : Hex("#8E8A82");
            matStat[i].text = unlocked ? L.T("已解锁") : L.T("未解锁");
            matStat[i].color = unlocked ? ColGreen : ColRed;
            if (matAccent[i] != null) matAccent[i].color = unlocked ? ColGold : ColRed;
            matDesc[i].text = string.IsNullOrEmpty(m.description) ? "" : L.T(m.description);

            // 材料色块：用材料自己的 cardColor 压暗，中间放首字
            if (i < matIconTxt.Count && matIconTxt[i] != null && matName[i].transform.parent != null)
            {
                var iconImg = matName[i].transform.parent.Find("Icon");
                if (iconImg != null)
                {
                    var im = iconImg.GetComponent<Image>();
                    if (im != null)
                    {
                        Color mc = m.cardColor;
                        im.color = unlocked
                            ? new Color(mc.r * 0.55f, mc.g * 0.55f, mc.b * 0.55f, 1f)
                            : Hex("#161C24");
                    }
                }
                string nmT = L.T(m.displayName);
                matIconTxt[i].text = string.IsNullOrEmpty(nmT) ? "?" : nmT.Substring(0, 1);
                matIconTxt[i].color = unlocked ? ColGold : Hex("#5E6670");
            }

            // 可用路线 / 已发现
            int total = 0, found = 0;
            if (db != null && db.recipes != null)
            {
                for (int k = 0; k < db.recipes.Count; k++)
                {
                    FusionRecipe rec = db.recipes[k];
                    if (rec == null || rec.materialId != m.id) continue;
                    total++;
                    if (FusionCodex.Has(rec.resultId)) found++;
                }
            }
            matRoutes[i].text = total > 0 ? found + " / " + total : "—";
            matRoutes[i].color = ColGold;

            if (matBarFill[i] != null)
            {
                float ratio = total > 0 ? (float)found / total : 0f;
                matBarFill[i].rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, 150f * ratio), 0f);
            }
        }
    }

    // ------------------------------------------------------------
    // 战绩页（左右两栏）
    // ------------------------------------------------------------

    // ==================== 成就页（N4 · 2026-11-28）====================
    //  20 条 × 2 列（左 0~9，右 10~19）。每行：左色条（金=已达成 / 暗灰=未达成）
    //  + 名字 + 条件 + 右侧进度。数据全部来自 Achievements / SaveData，**不新增存档字段**。
    //  单局内条件（7/8/9/10/11/12/18）没有跨局进度，只显示条件文字。

    static readonly string[] AchCondZh =
    {
        "完成第一局", "首次通关", "到达第 3 层", "到达第 5 层", "累计通关 10 次", "累计游玩 50 局", "累计击杀 5000",
        "单层不受任何伤害", "单局击杀 5 只守卫长", "首领战全程不挨打", "20 分钟内通关", "单局融合 5 次", "单局材料峰值 ≥ 240",
        "5 把基础枪都用过", "图鉴收录全部 3 种敌人", "图鉴收录全部材料", "解锁军械库全部 7 个节点", "累计残响 5000",
        "单局以血换弹 3 次", "连续 10 局未通关后仍继续",
    };

    /// <summary>【N4 · 2026-11-28】把单行文本逐级缩字号塞进给定宽度（19 → minSize），不换行、不挪版式。</summary>
    static void FitLabelWidth(Text t, float maxW, int minSize)
    {
        if (t == null) return;
        int fs = t.fontSize;
        while (fs > minSize && t.preferredWidth > maxW)
        {
            fs--;
            t.fontSize = fs;
        }
    }

    void BuildAchPanel()
    {
        achNameTexts = new Text[Achievements.Count];
        achCondTexts = new Text[Achievements.Count];
        achProgTexts = new Text[Achievements.Count];
        achBgs = new Image[Achievements.Count];
        achAccents = new Image[Achievements.Count];

        // 【2026-11-28 · 鼎文实机反馈】成就页左右太宽（整块 1160，离卡片边只剩 70）：
        //   要求「左右一共缩小 35%」→ 总宽 1160 × 0.65 = 754（rowW 560×0.65≈364、列距 40×0.65≈26）。
        //   字号同时降一档（名 15→14、条件 12→11、进度 13→12），保证英文长句仍装得下。
        const float rowW = 364f, rowH = 42f, colGap = 26f, rowGap = 4f;
        for (int i = 0; i < Achievements.Count; i++)
        {
            int col = i / 10, row = i % 10;
            float x = (col == 0) ? -(rowW + colGap) * 0.5f : (rowW + colGap) * 0.5f;
            float y = 214f - row * (rowH + rowGap);

            var rowGo = CreateUI("Ach" + i, achPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, y), new Vector2(rowW, rowH));
            var bg = rowGo.AddComponent<Image>();
            bg.sprite = white;
            bg.color = Hex("#141A23");
            bg.raycastTarget = false;
            achBgs[i] = bg;

            // 左侧 4px 色条（锚到行左缘，随行高拉伸）
            var acc = CreateUI("Accent", rowGo.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(4f, 0f));
            var arrt = acc.GetComponent<RectTransform>();
            arrt.pivot = new Vector2(0f, 0.5f);
            arrt.offsetMin = new Vector2(0f, 0f);
            arrt.offsetMax = new Vector2(4f, 0f);
            var accImg = acc.AddComponent<Image>();
            accImg.sprite = white;
            accImg.color = Hex("#2C3542");
            accImg.raycastTarget = false;
            achAccents[i] = accImg;

            achNameTexts[i] = CreateLabel(rowGo.transform, "N", "", 14, FontStyle.Bold, ColInk, TextAnchor.MiddleLeft);
            SetRect(achNameTexts[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-72f, 9f), new Vector2(196f, 20f));
            achNameTexts[i].horizontalOverflow = HorizontalWrapMode.Overflow;

            achCondTexts[i] = CreateLabel(rowGo.transform, "C", "", 11, FontStyle.Normal, Hex("#6E7783"), TextAnchor.MiddleLeft);
            SetRect(achCondTexts[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-52f, -10f), new Vector2(236f, 18f));
            achCondTexts[i].horizontalOverflow = HorizontalWrapMode.Overflow;

            achProgTexts[i] = CreateLabel(rowGo.transform, "P", "", 12, FontStyle.Bold, ColGray, TextAnchor.MiddleRight);
            SetRect(achProgTexts[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(134f, 0f), new Vector2(76f, 20f));
        }
    }

    void RefreshAchTab()
    {
        if (achNameTexts == null) return;
        for (int i = 0; i < Achievements.Count; i++)
        {
            bool on = Achievements.IsUnlocked(i);
            achNameTexts[i].text = L.T(Achievements.NamesZh[i]);
            achCondTexts[i].text = L.T(AchCondZh[i]);

            int cur, max;
            AchProgress(i, out cur, out max);
            if (on) achProgTexts[i].text = L.T("已达成");
            else if (max > 0) achProgTexts[i].text = cur + " / " + max;
            else achProgTexts[i].text = "";

            achNameTexts[i].color = on ? ColInk : Hex("#7E8894");
            achCondTexts[i].color = on ? Hex("#8FA8C4") : Hex("#6E7783");
            achProgTexts[i].color = on ? ColGold : ColGray;
            achBgs[i].color = on ? Hex("#1B2532") : Hex("#141A23");
            achAccents[i].color = on ? ColGold : Hex("#2C3542");
        }
        Debug.Log("[图鉴] 成就页 已达成 " + Achievements.UnlockedCount + "/" + Achievements.Count);
    }

    /// <summary>成就进度（跨局可数的才有 max>0）。与 `Achievements.CheckRunEnd` 的判定口径逐条对齐。</summary>
    static void AchProgress(int i, out int cur, out int max)
    {
        var d = SaveSystem.Data;
        cur = 0; max = 0;
        switch (i)
        {
            case 0: cur = d.totalRuns; max = 1; break;
            case 1: cur = d.totalWins; max = 1; break;
            case 2: cur = d.bestLevel; max = 3; break;
            case 3: cur = d.bestLevel; max = 5; break;
            case 4: cur = d.totalWins; max = 10; break;
            case 5: cur = d.totalRuns; max = 50; break;
            case 6: cur = d.totalKills; max = 5000; break;
            case 13:
                max = 5;
                if (d.gunUseCount != null)
                    for (int g = 0; g < 5 && g < d.gunUseCount.Length; g++) if (d.gunUseCount[g] > 0) cur++;
                break;
            case 14:
                max = System.Enum.GetValues(typeof(EnemyKind)).Length;
                for (int k = 0; k < max; k++) if (MetaProgress.EnemySeen((EnemyKind)k)) cur++;
                break;
            case 15:
            {
                var wdb = Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
                if (wdb != null && wdb.materials != null)
                {
                    max = wdb.materials.Count;
                    for (int m = 0; m < wdb.materials.Count; m++)
                    {
                        var mm = wdb.materials[m];
                        if (mm != null && MetaUnlock.IsMaterialUnlocked(mm.id)) cur++;
                    }
                }
                break;
            }
            case 16:
                max = 7;
                for (int b = 0; b < 7; b++) if ((d.unlockMask & (1 << b)) != 0) cur++;
                break;
            case 17: cur = d.echoTotalLifetime; max = 5000; break;
            case 19: cur = d.consecutiveLosses; max = 10; break;
            default: break;   // 7/8/9/10/11/12/18：单局内条件，不显示进度
        }
        if (max > 0 && cur > max) cur = max;
    }

    void BuildStatsPanel()
    {
        // ---- 顶部三块大数字（鼎文：太简约，上方要加内容）
        string[] kpiNames = { L.T("最高层"), L.T("通关次数"), L.T("累计击杀") };
        kpiValues = new Text[3];
        for (int i = 0; i < 3; i++)
        {
            float x = -380f + i * 380f;
            kpiValues[i] = CreateLabel(statsPanel.transform, "K" + i, "-", 34, FontStyle.Bold,
                i == 0 ? ColBlue : (i == 1 ? Hex("#E8C87A") : ColInk), TextAnchor.MiddleCenter);
            SetRect(kpiValues[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 180f), new Vector2(340f, 44f));

            var lab = CreateLabel(statsPanel.transform, "KL" + i, kpiNames[i], 15, FontStyle.Normal,
                ColGray, TextAnchor.MiddleCenter);
            SetRect(lab.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 145f), new Vector2(340f, 24f));
        }

        // 分隔线
        var div = CreateUI("Div", statsPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 120f), new Vector2(1120f, 1f));
        var divImg = div.AddComponent<Image>();
        divImg.sprite = white;
        divImg.color = Hex("#2A3644");
        divImg.raycastTarget = false;

        var leftHead = CreateLabel(statsPanel.transform, "LH", L.T("【记录】"), 19, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft);
        SetRect(leftHead.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-484f, 88f), new Vector2(232f, 28f));

        // 【2026-11-01 · 四轮】左栏改 2 列 × 3 行数据小块。
        //   原来「标签在左、数值在右」两端对齐：总局数(51px 宽) 与 205 之间空 200px，视线要横跳；
        //   左沿还在 -600（离面板边仅 20px）显得整块贴左。
        //   现在：标签与数值同块内上下叠（间距 6px），6 块等宽天然对齐，整块从 -560 起（留 60px）。
        string[] labels = { L.T("总局数"), L.T("通关率"), L.T("最高分"), L.T("每局平均击杀"), L.T("当前残响"), L.T("平均局时长") };
        statLabels = new Text[labels.Length];
        statValues = new Text[labels.Length];
        recCtx = new Text[labels.Length];
        recBars = new Image[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            int col = i % 2, row = i / 2;
            float bx = (col == 0 ? -435f : -165f);
            float by = 36f - row * 82f;

            // 【2026-11-01 · 五轮】一块三层：标签 / 大数字 / 语境 + 微型量表
            //   原来只有「标签 + 数字」，只回答"多少"，没回答"所以呢"。
            var blk = CreateUI("RecBlk" + i, statsPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(bx, by), new Vector2(250f, 74f));
            var bimg = blk.AddComponent<Image>();
            bimg.sprite = white;
            bimg.color = Hex("#161E29");
            bimg.raycastTarget = false;

            statLabels[i] = CreateLabel(blk.transform, "L", labels[i], 15, FontStyle.Normal,
                ColGray, TextAnchor.MiddleLeft);
            SetRect(statLabels[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 27f), new Vector2(216f, 20f));

            statValues[i] = CreateLabel(blk.transform, "V", "-", 22, FontStyle.Bold,
                ColInk, TextAnchor.MiddleLeft);
            SetRect(statValues[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 3f), new Vector2(216f, 24f));

            var ctx = CreateLabel(blk.transform, "C", "", 12, FontStyle.Normal,
                Hex("#7E8894"), TextAnchor.MiddleLeft);
            SetRect(ctx.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -19f), new Vector2(216f, 16f));
            recCtx[i] = ctx;

            var gbg = CreateUI("GBg", blk.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -32f), new Vector2(216f, 3f));
            var gbgImg = gbg.AddComponent<Image>();
            gbgImg.sprite = white;
            gbgImg.color = Hex("#0E141C");
            gbgImg.raycastTarget = false;

            var gfill = CreateUI("GFill", gbg.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(216f, 0f));
            var gimg = gfill.AddComponent<Image>();
            gimg.sprite = white;
            gimg.color = ColGold;
            gimg.raycastTarget = false;
            var grt = gfill.GetComponent<RectTransform>();
            grt.pivot = new Vector2(0f, 0.5f);
            grt.offsetMin = new Vector2(0f, 0f);
            grt.offsetMax = new Vector2(0f, 0f);
            recBars[i] = gimg;
        }

        var rightHead = CreateLabel(statsPanel.transform, "RH", L.T("【最近 5 局】"), 19, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft);
        SetRect(rightHead.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(340f, 88f), new Vector2(520f, 28f));

        statRunRows = new Text[5];
        statBars = new Image[5];
        for (int i = 0; i < 5; i++)
        {
            float y = 44f - i * 42f;

            // 行首竖条：高度按层数（1~5 层 -> 8~38px），底对齐
            var bar = CreateUI("SB" + i, statsPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(88f, y), new Vector2(5f, 20f));
            var bimg = bar.AddComponent<Image>();
            bimg.sprite = white;
            bimg.color = Hex("#E8C87A");
            bimg.raycastTarget = false;
            statBars[i] = bimg;

            statRunRows[i] = CreateLabel(statsPanel.transform, "SR" + i, "", 17, FontStyle.Normal,
                ColInk, TextAnchor.MiddleLeft);
            SetRect(statRunRows[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(350f, y), new Vector2(500f, 28f));
        }

        // 底部收集行
        collectText = CreateLabel(statsPanel.transform, "Collect", "", 16, FontStyle.Normal,
            ColGray, TextAnchor.MiddleCenter);
        SetRect(collectText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -196f), new Vector2(1120f, 26f));
    }

    void RefreshStatsTab()
    {
        var d = SaveSystem.Data;
        if (d == null || statValues == null) return;
        SaveSystem.EnsureMetaDefaults(d);

        int total = d.totalRuns;
        float rate = total > 0 ? (100f * d.totalWins / total) : 0f;
        int unlocked = 0;
        for (int i = 0; i < MetaUnlock.Nodes.Length; i++)
            if (MetaUnlock.IsUnlocked(MetaUnlock.Nodes[i].node)) unlocked++;

        if (kpiValues != null)
        {
            kpiValues[0].text = "<color=#8FB8E8>" + d.bestLevel + "</color><size=18><color=#6E7A88> / 5</color></size>";
            kpiValues[1].text = d.totalWins.ToString();
            kpiValues[2].text = d.totalKills.ToString("N0");
        }

        // 【2026-11-01 · 六轮】删掉「平均层数」——runsAtLevel 只累计了 11 局（总局数 205），
        //   按总局数加权算出来是 0.2，属于假数据。换成「平均局时长」：最近 5 局秒数求平均，真实可用。
        int avgKill = d.totalKills / Mathf.Max(1, total);
        float avgTime = 0f;
        {
            int cnt = 0;
            if (d.recentRuns != null)
                for (int i = 0; i < d.recentRuns.Length; i++)
                    if (d.recentRuns[i] != null) { avgTime += d.recentRuns[i].seconds; cnt++; }
            avgTime = cnt > 0 ? avgTime / cnt : 0f;
        }

        statValues[0].text = total.ToString();
        statValues[1].text = "<color=#E8C87A>" + rate.ToString("F0") + "%</color>";
        statValues[2].text = d.bestScore.ToString("N0");
        statValues[3].text = avgKill.ToString("N0");
        statValues[4].text = "<color=#E8C87A>" + d.echo + "</color>";
        statValues[5].text = avgTime > 0 ? FmtTime(avgTime) : "—";

        // ---- 语境行 + 微型量表（第三层：所以呢）
        // 最近 5 局最长
        float longest = 0f;
        int lastKills = 0;
        if (d.recentRuns != null)
        {
            for (int i = 0; i < d.recentRuns.Length; i++)
            {
                var rr2 = d.recentRuns[i];
                if (rr2 == null) continue;
                if (rr2.seconds > longest) longest = rr2.seconds;
                if (i == 0) lastKills = rr2.kills;
            }
        }

        // 下一项解锁
        string nextTxt = "";
        float echoRatio = 0f;
        int nextCost = 0;
        bool allUnlocked = true;
        for (int i = 0; i < MetaUnlock.Nodes.Length; i++)
        {
            if (MetaUnlock.IsUnlocked(MetaUnlock.Nodes[i].node)) continue;
            allUnlocked = false;
            nextCost = MetaUnlock.Nodes[i].cost;
            int lack = Mathf.Max(0, nextCost - d.echo);
            nextTxt = L.T("下一项：{0} {1}", L.T(MetaUnlock.Nodes[i].title), nextCost)
                + (lack > 0 ? L.T("（还差 {0}）", lack) : L.T("（已够）"));
            echoRatio = nextCost > 0 ? Mathf.Clamp01((float)d.echo / nextCost) : 0f;
            break;
        }
        if (allUnlocked) { nextTxt = L.T("军械库已全解锁"); echoRatio = 1f; }

        if (recCtx != null)
        {
            recCtx[0].text = longest > 0 ? L.T("最近 5 局最长 {0}", FmtTime(longest)) : L.T("还没有记录");
            recCtx[1].text = L.T("目标 20% · 5% 算上手");
            recCtx[2].text = L.T("历史最佳 · 第 {0} 层", d.bestLevel);
            recCtx[3].text = lastKills > 0
                ? L.T("上一局 {0}", lastKills) + (lastKills >= avgKill ? " <color=#8FD18F>↑</color>" : " <color=#C96A5A>↓</color>")
                : L.T("还没有记录");
            recCtx[4].text = nextTxt;
            recCtx[5].text = longest > 0 ? L.T("最近 5 局 · 最长 {0}", FmtTime(longest)) : L.T("还没有记录");
        }

        if (recBars != null)
        {
            // 只有两项有**真实目标**：通关率→20%、残响→下一项解锁价。
            //   其余四项画成空槽（满宽暗色）—— 不编造"目标 200 局"这种假刻度。
            SetRatio(0, 1f, Hex("#232C38"));
            SetRatio(1, Mathf.Clamp01(rate / 20f), Hex("#E8C87A"));
            SetRatio(2, 1f, Hex("#232C38"));
            SetRatio(3, 1f, Hex("#232C38"));
            SetRatio(4, echoRatio, Hex("#E8C87A"));
            SetRatio(5, 1f, Hex("#232C38"));
        }

        if (collectText != null)
            collectText.text = L.T("军械库 {0} / {1}", "<color=#D9B36A>" + unlocked + "</color>", MetaUnlock.Nodes.Length)
                + "　·　" + L.T("融合图鉴 {0} / {1}", "<color=#D9B36A>" + FusionCodex.Count + "</color>", FusionCodex.Total(DB));

        if (statRunRows == null) return;
        int shown = 0;
        if (d.recentRuns != null)
        {
            for (int i = 0; i < d.recentRuns.Length && shown < statRunRows.Length; i++)
            {
                var r = d.recentRuns[i];
                if (r == null) continue;
                string line = L.T("第 {0} 层", "<color=#8FB8E8>" + r.level + "</color>")
                    + "　<size=16>" + Mathf.RoundToInt(r.seconds) + "s</size>"
                    + "　" + L.T("{0} 杀", r.kills)
                    + "　" + (r.win ? "<color=#E8C87A>" + L.T("通关") + "</color>" : "<color=#7A7670>" + L.T("阵亡") + "</color>")
                    + "　<size=16><color=#8FD18F>+" + r.echo + "</color></size>";
                statRunRows[shown].text = line;
                statRunRows[shown].gameObject.SetActive(true);
                if (statBars != null && statBars[shown] != null)
                {
                    statBars[shown].gameObject.SetActive(true);
                    float h = 8f + Mathf.Clamp(r.level, 1, 5) * 6f;
                    statBars[shown].rectTransform.sizeDelta = new Vector2(5f, h);
                    statBars[shown].color = r.win ? Hex("#E8C87A") : Hex("#54606E");
                }
                shown++;
            }
        }
        for (int i = shown; i < statRunRows.Length; i++)
        {
            statRunRows[i].text = i == 0 ? "<color=#6E6A62>" + L.T("（还没有记录）") + "</color>" : "";
            statRunRows[i].gameObject.SetActive(i == 0);
            if (statBars != null && statBars[i] != null) statBars[i].gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------
    // 本局进度（原来靠遮罩透出 HUD，遮罩不透明后必须自己显示）
    // ------------------------------------------------------------

    void RefreshProgress()
    {
        if (progressText == null) return;
        LevelDirector ld = FindObjectOfType<LevelDirector>();
        if (ld == null || !ld.IsRunning)
        {
            progressText.text = L.T("未开局");
            return;
        }
        int lv = ld.WaveLevel > 0 ? ld.WaveLevel : 1;
        progressText.text = L.T("第 {0} 关 / 共 {1} 关", "<color=#8FB8E8>" + lv + "</color>", ld.LevelCount())
            + L.T("　波 {0}/{1}", ld.WaveNo, ld.WaveTotal)
            + L.T("　场上 {0} 只", ld.AliveEnemies());
    }

    // ------------------------------------------------------------
    // 融合页刷新 + 点格子
    // ------------------------------------------------------------

    void Refresh()
    {
        WeaponDatabase db = DB;
        if (db == null || cellTexts == null)
            return;

        EnsureRarityTiers();

        for (int r = 0; r < bases.Count; r++)
        {
            for (int c = 0; c < mats.Count; c++)
            {
                int idx = r * mats.Count + c;
                WeaponDefinition w = db.ResolveFusion(bases[r].id, mats[c].id);
                if (w == null)
                {
                    cellImgs[idx].color = ColCellEmpty;
                    cellTexts[idx].text = "";
                    if (cellAccents != null && cellAccents[idx] != null)
                        cellAccents[idx].color = new Color(0f, 0f, 0f, 0f);
                    if (cellBtns[idx] != null) cellBtns[idx].interactable = false;
                    continue;
                }
                if (cellBtns[idx] != null) cellBtns[idx].interactable = true;

                if (FusionCodex.Has(w.id))
                {
                    // 【B3 同批】不再用每把枪自己的色填满（30 格十几种色会花）：
                    //   统一格底 + 稀有度 4 档只作用在左竖条与字色
                    Color rar = RarityColor(w.cardColor);
                    cellImgs[idx].color = ColCell;
                    cellTexts[idx].fontSize = L.IsEN ? CellFontEn : CellFontZh;   // 【方案 A】先回基准字号，否则反复刷新会越缩越小
                    cellTexts[idx].text = L.T(w.displayName);
                    TextFit.Fit(cellTexts[idx], CellW - 24f, 11);
                    cellTexts[idx].color = rar;
                    if (cellAccents[idx] != null) cellAccents[idx].color = rar;
                }
                else
                {
                    cellImgs[idx].color = CellUnknown;
                    cellTexts[idx].fontSize = L.IsEN ? CellFontEn : CellFontZh;
                    cellTexts[idx].text = "?";
                    cellTexts[idx].color = CellUnknownInk;
                    if (cellAccents[idx] != null) cellAccents[idx].color = new Color(0.42f, 0.46f, 0.52f, 0.45f);
                }
            }
        }

        detailText.text = L.T("点任意格子查看详情");
        LogRaritySpread();
    }

    void SetDetail(int r, int c)
    {
        WeaponDatabase db = DB;
        if (db == null || r < 0 || r >= bases.Count || c < 0 || c >= mats.Count)
        {
            Debug.Log("[图鉴·点击] 无效格 r=" + r + " c=" + c + "（db=" + (db != null) + "）");
            return;
        }

        WeaponDefinition w = db.ResolveFusion(bases[r].id, mats[c].id);
        if (w == null)
        {
            detailText.text = L.T("（表里没有这条组合）");
            Debug.Log("[图鉴·点击] r=" + r + " c=" + c + " 无配方");
            return;
        }

        // 【2026-11-01 · 三轮】两行居中：第一行配方与结果，第二行效果说明。
        //   配色全部提亮一档（深蓝灰底上原来的灰压不住）。
        string head = "<color=#EDE7DA>" + L.T(bases[r].displayName) + "</color>"
            + "<color=#7C8794>　＋　</color>"
            + "<color=#EDE7DA>" + L.T(mats[c].displayName) + "</color>"
            + "<color=#7C8794>　→　</color>";
        if (FusionCodex.Has(w.id))
            detailText.text = head + "<size=26><b><color=#F5D98F>" + L.T(w.displayName) + "</color></b></size>"
                + "\n<size=18><color=#C6C2B8>" + L.T(w.description).Replace("\n", "　") + "</color></size>";
        else
            detailText.text = head + "<size=26><b><color=#8A857C>" + L.T("？？？") + "</color></b></size>"
                + "\n<size=18><color=#8A857C>" + L.T("还没解锁这条路线 —— 拿到材料后在局内融合一次即可记录") + "</color></size>";

        Debug.Log("[图鉴·点击] r=" + r + " c=" + c + " → " + bases[r].displayName + "+" + mats[c].displayName
            + " = " + (FusionCodex.Has(w.id) ? w.displayName : "？"));
        // GB_CODEX_LOG=1 才打全文（默认只打一行）
        if (System.Environment.GetEnvironmentVariable("GB_CODEX_LOG") == "1")
            Debug.Log("[图鉴·详情全文] " + detailText.text);
    }

    /// <summary>【自测】对第 n 个格子做一次真实射线 + 点击，把命中对象与结果打进日志。</summary>
    void RunClickTest(int n)
    {
        if (cellRects == null || EventSystem.current == null) return;
        int idx = Mathf.Clamp(n * 7 + 3, 0, cellRects.Length - 1);
        RectTransform rt = cellRects[idx];
        if (rt == null) return;

        Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, rt.position);
        var ped = new PointerEventData(EventSystem.current) { position = sp };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(ped, hits);

        string top = hits.Count > 0 ? hits[0].gameObject.name : "(无)";
        Debug.Log("[图鉴·点击测试] 格#" + idx + " 屏幕点 " + sp.ToString("F0")
            + " 命中顶端=" + top + " 命中数=" + hits.Count);
        if (hits.Count > 0)
            ExecuteEvents.Execute(hits[0].gameObject, ped, ExecuteEvents.pointerClickHandler);
        Debug.Log("[图鉴·点击测试] 触发后详情＝" + (detailText != null ? detailText.text : "null"));
    }

    // ------------------------------------------------------------
    // 小工具
    // ------------------------------------------------------------

    GameObject CreateUI(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchored, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchored;
        rt.sizeDelta = size;
        return go;
    }

    void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchored, Vector2 size)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchored;
        rt.sizeDelta = size;
    }

    Text CreateLabel(Transform parent, string name, string content, int size, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.text = content;
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = align;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = true;      // 显式表态：本面板全靠富文本上色
        text.raycastTarget = false;
        return text;
    }

    void SetRatio(int i, float r, Color c)
    {
        if (recBars == null || i >= recBars.Length || recBars[i] == null) return;
        recBars[i].color = c;
        recBars[i].rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, RecBarW * r), 0f);
    }

    static string FmtTime(float sec)
    {
        int s = Mathf.RoundToInt(sec);
        return (s / 60) + ":" + (s % 60).ToString("00");
    }

    static Color Hex(string s)
    {
        Color c;
        if (ColorUtility.TryParseHtmlString(s, out c)) return c;
        return Color.magenta;
    }

    static Sprite MakeWhiteSprite()
    {
        var tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
}

/// <summary>【B3 同批】图鉴格子悬停：放大 1.05 + 描边转金（缓动，不抖动）。</summary>
public class CodexCellHover : UnityEngine.MonoBehaviour,
    UnityEngine.EventSystems.IPointerEnterHandler,
    UnityEngine.EventSystems.IPointerExitHandler
{
    public RectTransform rt;
    public UnityEngine.UI.Outline edge;
    public Color edgeOff = new Color(1f, 1f, 1f, 0.10f);
    static readonly Color EdgeOn = new Color(0.91f, 0.76f, 0.42f, 0.95f);

    bool on;
    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { on = true; }
    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { on = false; }

    void Update()
    {
        if (rt == null) return;
        float target = on ? 1.05f : 1f;
        float s = Mathf.Lerp(rt.localScale.x, target, Time.unscaledDeltaTime * 16f);
        if (Mathf.Abs(s - target) < 0.002f) s = target;
        rt.localScale = new Vector3(s, s, 1f);
        if (edge != null) edge.effectColor = on ? EdgeOn : edgeOff;
    }
}
