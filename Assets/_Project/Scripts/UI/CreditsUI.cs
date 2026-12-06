// 【2026-11-14 · A1 / G4】游戏内致谢页。
//   为什么必须有：LuckiestGuy 字体是 Apache License 2.0，**要求署名**；而工程里除了它，
//   KayKit / Kenney / Noto Sans SC 也都需要一条可查的归属记录（CC0 与 OFL 虽不强制署名，
//   但上架审核看的是"你能不能立刻答出这个素材凭什么能用"）。
//   入口：封面右下角「致谢」（在「操作说明」左边）；游戏内任意面板都能 EnsureExists 调起。
//   关闭：B / Esc / 点「返回」。
//   自测：GB_CREDITSHOT=1 → 开机直接打开并截图到 uishop/credits.png，然后退出。
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public class CreditsUI : MonoBehaviour
{
    public static CreditsUI instance;
    public static bool IsOpen { get { return instance != null && instance.isOpen; } }

    bool built, isOpen;
    Canvas canvas;
    GameObject panel;
    Button backBtn;   // 【gh22】返回按钮（供鼠标兑底判定）
    float openAt;     // 【gh23】开页时刻：开页那一帧的 A/B 不能立刻把页面关掉

    static void Log(string s) { Debug.Log("[CREDITS] " + s); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_CREDITSHOT") != "1") return;
        var go = new GameObject("CreditsUI");
        DontDestroyOnLoad(go);
        var ui = go.AddComponent<CreditsUI>();
        ui.StartCoroutine(ui.ShotRoutine());
    }

    void Awake()
    {
        L.OnChanged -= OnLangChanged;
        L.OnChanged += OnLangChanged;
    }

    void OnDestroy()
    {
        PauseHub.Release("credits");   // 【S3·B18】兜底
        L.OnChanged -= OnLangChanged;
    }

    public static void EnsureExists()
    {
        if (instance != null) return;
        var go = new GameObject("CreditsUI");
        instance = go.AddComponent<CreditsUI>();
    }

    public static void OpenCredits()
    {
        EnsureExists();
        instance.Open();
    }

    public void Open()
    {
        // 【gh23】画布被销毁过（例如切语言销毁重建中途又被点开）→ 重建，别让 isOpen=true 却什么都不显示
        if (canvas == null || panel == null) built = false;
        if (!built) Build();
        if (panel != null) panel.SetActive(true);
        isOpen = true;
        openAt = Time.unscaledTime;
        PauseHub.Acquire("credits");
        PadFocus.Consume();   // 【gh23】开页这一下的手柄按键不再交给别的面板
        Log("打开致谢页 frame=" + Time.frameCount);
    }

    public void Close()
    {
        if (!isOpen) return;   // 【gh23】幂等：鼠标兑底和 Button.onClick 同帧触发时只处理一次
        if (panel != null) panel.SetActive(false);
        isOpen = false;
        PauseHub.Release("credits");
        Log("关闭致谢页 frame=" + Time.frameCount);
    }

    void Update()
    {
        if (!isOpen) return;

        // 【gh23 · 真凶修复】用 A 打开致谢页时，CoverUI.Update 先执行（onClick → Open），
        //   本函数后执行，同一帧里 PadDown(PadA) 仍然是 true ⇒ 刚打开就被自己关掉，
        //   屏幕上什么都不发生（玩家读作「点不进去」）。开页 0.2s 内的按键一律不算关闭。
        if (Time.unscaledTime - openAt < 0.2f) return;

        // 【gh23】万一画布被外部关掉了，isOpen 却还是 true → 自愈，别留一个黑洞状态
        if (canvas != null && !canvas.gameObject.activeInHierarchy)
        {
            Open();
            return;
        }

        // 【gh22 · 2026-11-28】鼠标兑底：鼎文反馈「致谢页按钮失灵」（点返回没反应，只能按 A 退）。
        //   探针实测 EventSystem 命中链正常（Back 是最上层、interactable、强制 click 能关），
        //   说明是「真鼠标事件没走到 Button」这一类环境问题。这里直接用 Input + 矩形判定兜一层，
        //   不依赖 EventSystem / Raycaster / 层级顺序；Close() 是幂等的，两条路都触发也不会出错。
        if (Input.GetMouseButtonDown(0) && backBtn != null)
        {
            Vector2 mp = Input.mousePosition;
            var rt = backBtn.transform as RectTransform;
            if (rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, mp, null))
            {
                Log("关闭致谢页（鼠标直接命中兑底）");
                Close();
                UiSfx.Click();
                return;
            }
        }
        // 【2026-11-15 · 手柄】原来只认 B / Esc：玩家按 A（确认）或 Start（返回）毫无反应，
        //   实机被读成「致谢页手柄控制不对」。现在四个键都能退，并且打日志便于验收。
        bool padA = InputHub.PadDown(InputHub.PadA);
        bool padStart = InputHub.PadDown(InputHub.PadStart);
        if (InputHub.Down(KeyCode.Escape, InputHub.PadB) || padA || padStart)
        {
            Log("关闭致谢页（" + (padA ? "手柄 A" : padStart ? "手柄 Start" : "B / Esc") + "）");
            Close();
            PadFocus.Consume();   // 【gh23】同一帧别让封面再吃一次 A/B
            UiSfx.Click();
        }
    }

    // ==================== 构建 ====================

    /// <summary>【S2-c · 2026-11-25】语言变了：销毁重建（本页全部是构建期拼好的静态文案）。</summary>
    void OnLangChanged()
    {
        bool wasOpen = isOpen;
        if (canvas != null)
        {
            LTexts.Forget(canvas.transform);
            Destroy(canvas.gameObject);
        }
        canvas = null; panel = null; built = false;
        if (wasOpen) Open();
    }

    void Build()
    {
        var go = new GameObject("CreditsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 6000;          // 压过封面(4000)/暂停(5000)
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1600f, 900f);
        sc.matchWidthOrHeight = 0.5f;

        // 遮罩
        panel = NewUI("Dim", go.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var dim = panel.AddComponent<Image>();
        // 【S3·N3】0.92 → 0.995：8% 透过率同样会让战斗 HUD 透出来，被卡片切成半截深色大字。
        dim.color = new Color(0.02f, 0.025f, 0.035f, 0.995f);

        // 卡片
        // 【版式 v10 · 鼎文】卡片宽度按**内容**定，不按两条装饰细线定：
        //   两栏内容实占 1047px（436..1483）+ 左右各留 100px ⇒ 1247px = 1039 卡单位
        var card = NewUI("Card", panel.transform, C, C, Vector2.zero, new Vector2(1039f, 820f));
        var cardImg = card.AddComponent<Image>();
        UITheme.Card(cardImg, UITheme.RadiusL, new Color(0.086f, 0.098f, 0.120f, 0.99f));
        var ol = card.AddComponent<Outline>();
        ol.effectColor = UITheme.Edge;
        ol.effectDistance = new Vector2(UITheme.EdgeWidth, -UITheme.EdgeWidth);

        Label(card.transform, "Title", L.T("致 谢 · CREDITS"), 40, FontStyle.Bold, UITheme.Gold,
            new Vector2(0f, 338f), new Vector2(900f, 52f), TextAnchor.MiddleCenter);
        Label(card.transform, "Sub", L.T("这些人和这些工具，让 GUNBOND 得以存在"), 18, FontStyle.Normal,
            UITheme.TextSecondary, new Vector2(0f, 296f), new Vector2(900f, 30f), TextAnchor.MiddleCenter);

        Rule(card.transform, 268f);

        // 【2026-11-14 · 版式 v2】鼎文实测反馈：左栏字多、末两行压到内容；竖线太靠右没起到分隔作用。
        //   改法：栏宽从 520/520 改成**左 660 / 右 420**（卡片内宽 1120 = 660+40+420），
        //   左栏多承担一段（Unity），右栏合并成 5 段；分隔线移到 x=+120（两栏正中间）。
        // 【版式 v3】用实测像素反推：左栏文字实际只到 x=844（屏幕），右栏从 1142 起，
        //   两者视觉中点 ≈993 → 竖线放这里才像"分隔"；栏宽同步收成 左560 / 右460。
        // 【版式 v5】按实测文字宽度反算"整版居中"：左栏实宽 ≈550px、右栏 ≈320px，
        //   卡片内宽 1440px → 左右各留 120px 边距、中间留 330px 槽，
        //   于是左栏起 360、右栏起 1240、竖线 1075（= 360+550+165），整版视觉中心回到 960。
        const float colL = -187f, colR = 366f, divX = 134f;

        Label(card.transform, "H1", L.T("第三方素材 · THIRD-PARTY"), 18, FontStyle.Bold, UITheme.GoldBright,
            new Vector2(colL, 215f), new Vector2(500f, 28f), TextAnchor.MiddleCenter);
        Label(card.transform, "H2", L.T("自制内容 · ORIGINAL"), 18, FontStyle.Bold, UITheme.GoldBright,
            new Vector2(316f, 215f), new Vector2(340f, 28f), TextAnchor.MiddleCenter);
        VLine(card.transform, divX);
        Rule(card.transform, 193f, 480f, -187f);
        Rule(card.transform, 193f, 239f, 316f);

        // 【S2-c · 2026-11-25】不再写成一整块大字符串：那样整段只能当一个 key，
        //   而且里面混着产品名（不该翻）和中文说明（要翻）。改成逐行拼：Gold() 负责金名，L.T 只管中文。
        string left =
            Gold("KayKit") + " — Skeletons · Dungeon · Adventurers\n" +
            L.T("Kay Lousberg（kaylousberg.com）· CC0 1.0 · 敌人模型 · 场景件 · 动画") + "\n\n" +
            Gold("Kenney") + " — Cube Pets · Mini Dungeon · Mini Forest · Blaster Kit\n" +
            L.T("（kenney.nl）· CC0 1.0 · 熊敌人 · 场景件 · 枪械件") + "\n\n" +
            Gold("Kenney") + " — " + L.T("音效五包：impact · interface · digital · sci-fi · rpg") + "\n" +
            L.T("CC0 1.0 · 枪声 · 拾取 · 界面反馈") + "\n\n" +
            Gold("Noto Sans SC") + " — Google / Adobe · SIL OFL 1.1\n" +
            L.T("中文界面字体（许可全文随包：OFL-NotoSansSC.txt）") + "\n\n" +
            Gold("LuckiestGuy") + " — " + L.T("Astigmatic（Google Fonts）") + "\n" +
            L.T("Apache License 2.0 · HUD 数字与英文标题 · 原件 LICENSE.txt 随包") + "\n\n" +
            Gold("Unity") + " — TextMeshPro · URP · Input System\n" +
            L.T("Unity Technologies · 随编辑器授权附带");

        string right =
            Gold(L.T("全部枪械开火音")) + L.T("（5 把枪 × 3 变体）") + "\n" +
            L.T("程序化合成：噪声主体 + 低频冲击 + 尾音") + "\n\n" +
            Gold(L.T("BGM 四首")) + " — " + L.T("菜单 / 战斗 / 深层 / 首领") + "\n" +
            L.T("程序化作曲，首尾回卷无缝循环") + "\n\n" +
            Gold(L.T("环境音 · 霜冻射击音")) + "\n" +
            L.T("运行期实时合成") + "\n\n" +
            Gold(L.T("敌人受伤 / 死亡音")) + "\n" +
            L.T("程序化合成：骨骼咔嗒与塌散") + "\n\n" +
            Gold(L.T("爆炸与击杀碎片特效 · UI 准星")) + "\n" +
            L.T("程序化生成贴图与材质") + "\n\n" +
            Gold(L.T("全部界面 · 数值 · 关卡 · 代码")) + "\n" +
            L.T("本作自制");

        var colLText = Label(card.transform, "ColL", left, 14, FontStyle.Normal, UITheme.TextPrimary,
            new Vector2(colL, -58.5f), new Vector2(500f, 420f), TextAnchor.UpperLeft, 1.0416f, true);
        var colRText = Label(card.transform, "ColR", right, 14, FontStyle.Normal, UITheme.TextPrimary,
            new Vector2(colR, -58.5f), new Vector2(340f, 420f), TextAnchor.UpperLeft, 1.038f, true);
        FitCreditsColumn(colLText);
        FitCreditsColumn(colRText);

        Rule(card.transform, -250f);
        Label(card.transform, "Lic", L.T("CC0 1.0 · SIL OFL 1.1 · Apache License 2.0 许可全文随游戏附带（LICENSES 目录）"),
            15, FontStyle.Normal, UITheme.TextMuted, new Vector2(0f, -278f), new Vector2(880f, 24f), TextAnchor.MiddleCenter);
        Label(card.transform, "Ai", L.T("本作未使用生成式 AI 生成的美术与音频素材"),
            15, FontStyle.Normal, UITheme.TextMuted, new Vector2(0f, -306f), new Vector2(880f, 24f), TextAnchor.MiddleCenter);

        // 返回按钮
        var btnGo = NewUI("Back", card.transform, C, C, new Vector2(0f, -358f), new Vector2(240f, 54f));
        var bimg = btnGo.AddComponent<Image>();
        bimg.sprite = UITheme.Rounded(64, 64, UITheme.RadiusBtn);
        bimg.type = Image.Type.Sliced;
        bimg.color = UITheme.BgButton;
        var btn = btnGo.AddComponent<Button>();
        backBtn = btn;   // 【gh22】供 Update() 的鼠标兑底做矩形判定
        btn.targetGraphic = bimg;
        btn.onClick.AddListener(Close);
        btn.onClick.AddListener(UiSfx.Click);
        var col = btn.colors;
        col.highlightedColor = UITheme.BgButtonHot;
        col.pressedColor = new Color(0.76f, 0.74f, 0.70f, 1f);
        btn.colors = col;
        Label(btnGo.transform, "T", L.T("返 回  （A / B / Esc）"), 18, FontStyle.Bold, UITheme.TextPrimary,
            Vector2.zero, new Vector2(230f, 40f), TextAnchor.MiddleCenter);

        panel.SetActive(false);
        built = true;
        Log("致谢页构建完成");
    }

    // ==================== 小工具 ====================

    /// <summary>金名（素材包/产品名，不翻译）。</summary>
    static string Gold(string s) { return "<color=#FAD068>" + s + "</color>"; }

    /// <summary>【S2-c】英文列比中文长：现量行高，超过块高（420）就收字号，最低 11。</summary>
    void FitCreditsColumn(Text t)
    {
        if (t == null) return;
        float limit = t.rectTransform.sizeDelta.y > 1f ? t.rectTransform.sizeDelta.y : 420f;
        for (int fs = t.fontSize; fs > 11; fs--)
        {
            t.fontSize = fs;
            if (t.preferredHeight <= limit) return;
        }
        Debug.LogWarning("[CREDITS] 栏高仍超：" + t.name + " 需 " + t.preferredHeight.ToString("0")
            + " > " + limit.ToString("0") + "（字号已到 11）");
    }

    static readonly Vector2 C = new Vector2(0.5f, 0.5f);

    static GameObject NewUI(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = amin; rt.anchorMax = amax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        if (size != Vector2.zero) rt.sizeDelta = size;
        else { rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
        return go;
    }

    static Text Label(Transform parent, string name, string text, int size, FontStyle style, Color color,
        Vector2 pos, Vector2 box, TextAnchor anchor, float lineSpacing = 1f, bool rich = false)
    {
        var go = NewUI(name, parent, C, C, pos, box);
        var t = go.AddComponent<Text>();
        t.font = CjkFont.Get();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = anchor;
        t.lineSpacing = lineSpacing;
        t.supportRichText = rich;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static void Rule(Transform parent, float y)
    {
        Rule(parent, y, 875f, 0f);   // 1050px：卡片 1247px 内宽，左右各留 ~98px
    }

    static void Rule(Transform parent, float y, float width, float x)
    {
        var go = NewUI("Rule", parent, C, C, new Vector2(x, y), new Vector2(width, 1f));
        var img = go.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0.09f);
        img.raycastTarget = false;
    }

    static void VLine(Transform parent, float x)
    {
        // 竖线夹在两条长细线之间：上端 y=258、下端 y=800（各留 40px），不再贴住下细线
        var go = NewUI("VLine", parent, C, C, new Vector2(x, 9f), new Vector2(2f, 452f));
        var img = go.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0.13f);
        img.raycastTarget = false;
    }

    // ==================== 自测截图 ====================

    IEnumerator ShotRoutine()
    {
        yield return new WaitForSecondsRealtime(1.5f);
        Open();
        yield return new WaitForSecondsRealtime(0.8f);

        string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "uishop");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "credits.png");
        ScreenCapture.CaptureScreenshot(path);
        Log("截图写入 " + path);
        yield return new WaitForSecondsRealtime(1.2f);
        Log("自测结束");
        Application.Quit();
    }
}
