using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu instance;
    public static bool isOpen;
    bool quitTested;   // 【gh27】GB_QUITTEST 只跑一次

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
        isOpen = false;
    }

    GameObject panel;
    GameObject hotkeyBtn;
    Text volumeValueText;
    Slider volumeSlider;
    Font uiFont;
    Sprite whiteSprite;
    bool built;
    bool codexOpen;   // 【P3-8】图鉴是否由暂停菜单打开（打开时收起暂停面板，绕开跨画布排序）

    // 【v0.2fg】手柄焦点环（继续 / 重新开始 / 按键设置 / 返回初始界面 / 退出游戏）
    readonly System.Collections.Generic.List<Button> padBtns =
        new System.Collections.Generic.List<Button>();
    readonly System.Collections.Generic.List<Color> padBaseColors =
        new System.Collections.Generic.List<Color>();
    int padSel = -1;
    Text padHint;

    // 【S2-a · 2026-11-25】语言开关
    //   runtimeTexts/runtimeKeys = 本面板所有「中文原文 → 运行时文本」的登记表，
    //   语言一变就整表重刷（面板是运行期新建的，不能靠预制体重载）。
    readonly System.Collections.Generic.List<Text> runtimeTexts =
        new System.Collections.Generic.List<Text>();
    readonly System.Collections.Generic.List<string> runtimeKeys =
        new System.Collections.Generic.List<string>();
    Button langZhBtn, langEnBtn;

    // 【v0.2gb·退出二次确认】2026-11-20 真机取证：手柄在暂停菜单按 LB，焦点按
    //   `(padSel + n - 1) % n` 直接从「继续」跳到**最后一项「退出游戏」**，
    //   再按一次 A 整局瞬间没了，而且残响没结算（echo 42348 一分没涨）。
    //   现在：第一下只改文案，3 秒内再按一次才真退。
    Text quitLabel;
    float quitArmedUntil;
    const float QuitConfirmSec = 3f;

    void RegisterPad(Button b, Color c)
    {
        if (b == null) return;
        padBtns.Add(b);
        padBaseColors.Add(c);
    }

    void ApplyPadHighlight()
    {
        for (int i = 0; i < padBtns.Count; i++)
        {
            Button b = padBtns[i];
            if (b == null) continue;
            bool on = (i == padSel);
            b.transform.localScale = on ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
            var img = b.GetComponent<Image>();
            if (img != null && i < padBaseColors.Count)
                img.color = on ? Color.Lerp(padBaseColors[i], Color.white, 0.4f) : padBaseColors[i];
        }
    }

    int lastEscFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        EnsureExists();
    }

    public static void EnsureExists()
    {
        if (instance != null)
            return;

        var go = new GameObject("PauseMenu");
        instance = go.AddComponent<PauseMenu>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        isOpen = false;
        TryBuild();
    }

    void Update()
    {
        if (!built)
            TryBuild();

        // 【v0.2gb】二次确认超时 / 面板已关 → 文案回滚（否则「再按一次确认退出」会留到下次暂停）
        if (quitArmedUntil > 0f && (!isOpen || Time.unscaledTime >= quitArmedUntil))
        {
            quitArmedUntil = 0f;
            if (quitLabel != null) quitLabel.text = L.T("退出游戏");
        }

        if (PressedEsc())
            HandleEsc();

        // 【gh27 · 2026-11-28】自测：GB_QUITTEST=1 → 打开暂停、按一次退出，
        //   把「上膛」与「回滚」两句的实际文案打进日志（中英各跑一次就能验收）。
        if (!quitTested && built && panel != null && Time.unscaledTime > 3f
            && System.Environment.GetEnvironmentVariable("GB_QUITTEST") == "1")
        {
            quitTested = true;
            Pause();
            QuitPressed();
            Debug.Log("[QUITTEST] 语言=" + L.Current + " 上膛文案=「"
                + (quitLabel != null ? quitLabel.text : "null") + "」");
            quitArmedUntil = 0f;
            if (quitLabel != null) quitLabel.text = L.T("退出游戏");
            Debug.Log("[QUITTEST] 回滚文案=「" + (quitLabel != null ? quitLabel.text : "null") + "」");
            Resume();
        }

        if (!debugKeepHotkey && hotkeyBtn != null)
            hotkeyBtn.SetActive(!isOpen && CanPause());

        // 【v0.2fg】暂停菜单手柄焦点环：LB/RB 切按钮 · A 确认 · B 返回游戏
        if (isOpen && PadFocus.Can("pause") && padBtns.Count > 0)
        {
            int n = padBtns.Count;
            bool moved = false;
            if (InputHub.PadDown(InputHub.PadLB))
            {
                padSel = (padSel < 0) ? n - 1 : (padSel + n - 1) % n;
                moved = true;
            }
            if (InputHub.PadDown(InputHub.PadRB))
            {
                padSel = (padSel < 0) ? 0 : (padSel + 1) % n;
                moved = true;
            }
            if (padSel < 0 && InputHub.UsingGamepad)
            {
                padSel = 0;
                moved = true;
            }
            if (moved)
            {
                ApplyPadHighlight();
                UiSfx.Click();
            }

            if (padSel >= 0 && InputHub.PadDown(InputHub.PadA))
            {
                Button b = padBtns[padSel];
                if (b != null && b.interactable)
                {
                    b.onClick.Invoke();
                }
            }
            if (InputHub.PadDown(InputHub.PadB))
            {
                Resume();
            }
        }
    }

    void OnGUI()
    {
        // 【v0.2dh】按键设置面板开着时，Esc 归面板处理（否则一次 Esc 关两层）
        if (KeyBindUI.IsOpen) return;

        Event e = Event.current;
        if (e == null || e.type != EventType.KeyDown)
            return;

        if (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.BackQuote)
        {
            HandleEsc();
            e.Use();
        }
    }

    bool PressedEsc()
    {
        // 【v0.2dh】面板开着时不响应暂停键
        if (KeyBindUI.IsOpen)
            return false;

        // 【v0.2de】走 InputHub：Esc / ` / Cancel / 手柄 Start
        // 【v0.2dg】暂停键改由 Bindings 管（默认 Esc / 手柄 Start，可改键）
        if (InputHub.Down(GameAction.Pause))
            return true;
        if (InputHub.Down(KeyCode.BackQuote))
            return true;
        try
        {
            if (Input.GetButtonDown("Cancel"))
                return true;
        }
        catch (ArgumentException)
        {
        }
        return false;
    }

    void HandleEsc()
    {
        if (Time.frameCount == lastEscFrame)
            return;
        // 【P2-C3】图鉴面板刚吃掉这一次 Esc → 别再关暂停菜单（否则一次 Esc 关两层）
        if (CodexUI.lastEscFrame == Time.frameCount)
            return;
        lastEscFrame = Time.frameCount;

        if (!built)
            TryBuild();
        if (!built)
            return;

        if (isOpen)
            Resume();
        else if (CanPause())
            Pause();
    }

    bool CanPause()
    {
        if (ResultScreenUI.isOpen)   // 【P2.5-82】结算屏开着时 Esc 不该再叠一层暂停
            return false;
        if (CoverUI.IsShowing || GunSelectUI.IsShowing)
            return false;

        var player = FindObjectOfType<PlayerHealth>();
        if (player == null || player.ispd)
            return false;

        // 【P4-5d】uiOpen 只是门闩。若它卡在 true 而对应面板其实不在屏上
        //   （11-01 实测：父画布被教程流程整块关掉）⇒ 再拦 Esc 就把玩家彻底锁死，
        //   既点不动也退不出。
        if (BuffRuntime.uiOpen)
        {
            if (IntermissionUI.IsLive || BuffChoiceUI.IsLive)
                return false;
            Debug.LogWarning("[PauseMenu] uiOpen=true 但没有任何面板活着 → 放行 Esc");
        }

        if (UpgradeManager.instance != null)
        {
            if (UpgradeManager.instance.chooseGunPanel != null &&
                UpgradeManager.instance.chooseGunPanel.activeInHierarchy)
                return false;
            if (UpgradeManager.instance.secondSelectPanel != null &&
                UpgradeManager.instance.secondSelectPanel.activeInHierarchy)
                return false;
        }

        return true;
    }

    void TryBuild()
    {
        if (built)
            return;

        uiFont = LoadChineseFont();
        whiteSprite = MakeWhiteSprite();
        SetupOwnCanvas();
        Build();
        built = true;
        if (panel != null)
            panel.SetActive(false);
    }

    void SetupOwnCanvas()
    {
        var canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null)
            canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 5000;
        canvas.pixelPerfect = false;

        var scaler = gameObject.GetComponent<CanvasScaler>();
        if (scaler == null)
            scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (gameObject.GetComponent<GraphicRaycaster>() == null)
            gameObject.AddComponent<GraphicRaycaster>();
    }

    void Build()
    {
        panel = CreateUI("PausePanel", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var dim = panel.AddComponent<Image>();
        dim.sprite = whiteSprite;
        dim.color = new Color(0.012f, 0.016f, 0.024f, 1f);   // 【P4-13】0.72 → 实底：封面元素不再透出
        dim.raycastTarget = true;

        // 【S2-a · 2026-11-25】660 -> 680：为「语言」一行腾 20px（720p 下仍留 20px 上下边）
        var card = CreateUI("PauseCard", panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(560f, 680f));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = whiteSprite;
        cardImg.color = new Color(0.14f, 0.14f, 0.16f, 0.98f);

        var outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.42f, 0.12f, 0.7f);
        outline.effectDistance = new Vector2(2f, -2f);

        var title = CreateLabel(card.transform, "Title", "暂停", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -48f), new Vector2(400f, 50f));
        Reg(title, "暂停");

        var volLabel = CreateLabel(card.transform, "VolumeLabel", "音量", 24, FontStyle.Normal,
            new Color(0.9f, 0.9f, 0.9f), TextAnchor.MiddleLeft);
        SetRect(volLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(130f, -118f), new Vector2(120f, 36f));
        Reg(volLabel, "音量");

        volumeValueText = CreateLabel(card.transform, "VolumeValue", "100%", 24, FontStyle.Bold,
            new Color(0.95f, 0.72f, 0.35f), TextAnchor.MiddleRight);
        SetRect(volumeValueText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-60f, -118f), new Vector2(100f, 36f));

        volumeSlider = CreateVolumeSlider(card.transform);
        RefreshVolumeLabel(GameAudio.Volume);

        // 【S2-a · 2026-11-25】语言开关：音量下方一行「语言 [中文][English]」
        //   本行 y=-219（距卡片顶）：上距滑杆 18px、下距「继续」顶边 17px，
        //   与标题(-48)/音量(-118)/滑杆(-168) 的 50px 步进同节奏。
        var langLabel = CreateLabel(card.transform, "LangLabel", "语言", 24, FontStyle.Normal,
            new Color(0.9f, 0.9f, 0.9f), TextAnchor.MiddleLeft);
        SetRect(langLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(130f, -219f), new Vector2(120f, 40f));
        Reg(langLabel, "语言");
        // 两颗芯片右缘落在 x=270，与「音量 100%」同一条竖线（卡片右内边距 10px）
        langZhBtn = CreateLangChip(card.transform, "中文", new Vector2(-166f, -219f), 96f, L.Lang.ZH);
        langEnBtn = CreateLangChip(card.transform, "English", new Vector2(-59f, -219f), 98f, L.Lang.EN);

        Color cResume = new Color(0.72f, 0.28f, 0.08f, 0.95f);
        Color cRestart = new Color(0.28f, 0.28f, 0.3f, 0.95f);
        Color cKey = new Color(0.24f, 0.30f, 0.34f, 0.95f);
        Color cCover = new Color(0.22f, 0.22f, 0.24f, 0.95f);
        Color cQuit = new Color(0.34f, 0.16f, 0.16f, 0.95f);

        // 【v0.2fg】五个按钮都捕获下来，供手柄焦点环使用（顺序 = LB/RB 顺序）
        Button padResume = CreateMenuButton(card.transform, "继续", new Vector2(0f, 392f), cResume, Resume);
        Button padRestart = CreateMenuButton(card.transform, "重新开始", new Vector2(0f, 320f), cRestart, Restart);
        Button padKey = CreateMenuButton(card.transform, "按键设置", new Vector2(0f, 248f), cKey, OpenKeyBind);
        Button padCover = CreateMenuButton(card.transform, "返回初始界面", new Vector2(0f, 176f), cCover, ReturnToCover);
        RegBtn(padResume, "继续");
        RegBtn(padRestart, "重新开始");
        RegBtn(padKey, "按键设置");
        RegBtn(padCover, "返回初始界面");
        // 【v0.2gb】104 -> 88：和上面四项拉开 16px（原本只有 8px，视觉上连成一条），
        //   回调换成 QuitPressed（二次确认）。88 仍高于底部提示带（y=14，高 26）。
        Button padQuit = CreateMenuButton(card.transform, "退出游戏", new Vector2(0f, 88f), cQuit, QuitPressed);

        padBtns.Clear();
        padBaseColors.Clear();
        padSel = -1;
        RegisterPad(padResume, cResume);
        RegisterPad(padRestart, cRestart);
        RegisterPad(padKey, cKey);
        RegisterPad(padCover, cCover);
        RegisterPad(padQuit, cQuit);
        // 【S2-a】语言两颗芯片排在焦点环最后 —— 默认焦点仍是「继续」，
        //   手柄想改语言就 LB 一下从「继续」绕到最后。
        RegisterPad(langZhBtn, new Color(0.22f, 0.22f, 0.24f, 0.95f));
        RegisterPad(langEnBtn, new Color(0.22f, 0.22f, 0.24f, 0.95f));
        quitLabel = RegBtn(padQuit, "退出游戏");   // 【v0.2gb】二次确认要改文案（S2-a 起由登记表统一重刷）
        quitArmedUntil = 0f;

        // 【v0.2fg】手柄提示（原来界面上一句“按 Start 暂停”都没有，玩家找不到暂停）
        padHint = CreateLabel(card.transform, "PadHint", PadHintKey,
            16, FontStyle.Normal, new Color(0.62f, 0.64f, 0.68f), TextAnchor.MiddleCenter);
        Reg(padHint, PadHintKey);
        SetRect(padHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 14f), new Vector2(PadHintMaxWidth, 26f));

        hotkeyBtn = CreateHotkeyButton();
        hotkeyBtn.SetActive(false);

        // 【S2-a】语言切换后整面板重刷（L.SetLang 会广播 OnChanged）
        L.OnChanged -= RefreshTexts;
        L.OnChanged += RefreshTexts;
        RefreshLangChips();
        FitPadHint();

        // 【S2-a 自证】把语言行几何打进日志 —— 看不见图时也能验收不越界
        Debug.Log("[LANGSW] 卡片 " + card.GetComponent<RectTransform>().sizeDelta
            + "｜语言 label " + ROf(langLabel) + "｜中文 " + ROf(langZhBtn) + "｜English " + ROf(langEnBtn)
            + "｜默认焦点 " + (padBtns.Count > 0 ? padBtns[0].name : "无")
            + "｜当前 " + L.Current + " 英文表 " + L.TableCount + " 条");
    }

    /// <summary>【S2-a】把控件的位置/尺寸折成一行（anchoredPosition + sizeDelta）。</summary>
    static string ROf(Component c)
    {
        if (c == null) return "null";
        var rt = c.transform as RectTransform;
        if (rt == null) return "noRT";
        return "x" + rt.anchoredPosition.x.ToString("F0") + " y" + rt.anchoredPosition.y.ToString("F0")
            + " " + rt.sizeDelta.x.ToString("F0") + "x" + rt.sizeDelta.y.ToString("F0");
    }

    /// <summary>【v0.2fg】按键设置改成「替换」暂停面板：
    ///   原来直接 KeyBindUI.Show() 会让两个面板叠着 ——
    ///   ① 按键设置被暂停菜单挡住（跨画布 sortingOrder 不生效）
    ///   ② 中途还会把 pause 持有者释放掉，游戏继续跑，玩家设键时阵亡
    ///   现在：收起暂停面板 → 只显示按键设置；暂停持有者**全程不放**；关掉回到暂停面板。</summary>
    void OpenKeyBind()
    {
        if (panel != null)
            panel.SetActive(false);
        KeyBindUI.Show();
    }

    /// <summary>按键设置关闭 → 把暂停面板放回来（由 KeyBindUI.Hide 调用）。</summary>
    /// <summary>【2026-11-13 · 探针】强制把暂停键摆出来（正常游戏里靠 Update 的状态机显隐）。</summary>
    bool debugKeepHotkey;   // 探针用：Update 的状态机别再把它藏回去

    public void DebugShowHotkey()
    {
        debugKeepHotkey = true;
        // 探针里这个画面的父链可能还没激活 → 一并拉开，并把画布顶到最上层（只影响这次截图）
        gameObject.SetActive(true);
        var cv = GetComponent<Canvas>();
        if (cv == null) cv = GetComponentInParent<Canvas>();
        if (cv != null) { cv.enabled = true; cv.sortingOrder = 9500; }
        var cg = GetComponent<CanvasGroup>();
        if (cg != null) cg.alpha = 1f;

        if (hotkeyBtn == null) hotkeyBtn = CreateHotkeyButton();
        hotkeyBtn.transform.SetAsLastSibling();
        hotkeyBtn.SetActive(true);

        Vector3[] c = new Vector3[4];
        ((RectTransform)hotkeyBtn.transform).GetWorldCorners(c);
        Debug.Log("[HOTKEYTEST] 强制显示 hotkeyBtn 尺寸=" + ((RectTransform)hotkeyBtn.transform).sizeDelta
            + " canvas=" + (cv != null ? cv.name + "#" + cv.sortingOrder + " enabled=" + cv.enabled : "null")
            + " activeInHierarchy=" + hotkeyBtn.activeInHierarchy
            + " corners=(" + c[0].x.ToString("F0") + "," + c[0].y.ToString("F0") + ")-(" + c[2].x.ToString("F0") + "," + c[2].y.ToString("F0") + ")");

        // 逐子件报坐标：白底透明按钮上拍图无法量内部，改用几何自证
        foreach (Transform ch in hotkeyBtn.transform)
        {
            var crt3 = ch as RectTransform;
            if (crt3 == null) continue;
            Vector3[] cc = new Vector3[4];
            crt3.GetWorldCorners(cc);
            Debug.Log("[HOTKEYTEST]   " + ch.name + " x " + cc[0].x.ToString("F0") + ".." + cc[2].x.ToString("F0")
                + " y " + cc[0].y.ToString("F0") + ".." + cc[2].y.ToString("F0"));
        }
    }

    public void OnKeyBindClosed()
    {
        if (panel != null && isOpen)
            panel.SetActive(true);
    }

    GameObject CreateHotkeyButton()
    {
        // 【2026-11-14 定稿】乙横排：两竖杠 ｜ 1px 细竖线 ｜ Esc（鼎文 2026-11-14 通过）
        //   原「甲 纯图标 / 乙 图标+微字 / 丙 胶囊」三套与 GB_PAUSEBTN 开关已删除。
        var go = CreateUI("PauseHotkey", transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-16f, -16f), new Vector2(108f, 44f));
        go.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);

        var img = go.AddComponent<Image>();
        img.sprite = UITheme.Rounded(96, 48, 10f);
        img.type = Image.Type.Sliced;
        img.color = new Color(0.078f, 0.086f, 0.102f, 0.90f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() =>
        {
            if (CanPause())
                Pause();
        });
        UITheme.StyleButton(btn, img, UITheme.Kind.Secondary);

        // 两颗竖杠 = 暂停图标（不用字体，避免“⏸”缺字变方框）
        for (int i = 0; i < 2; i++)
        {
            var bar = CreateUI("Bar" + i, go.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(i == 0 ? -28f : -16f, 0f), new Vector2(6f, 18f));
            var bimg = bar.AddComponent<Image>();
            bimg.sprite = whiteSprite;
            bimg.color = new Color(1f, 0.96f, 0.90f, 0.95f);
            bimg.raycastTarget = false;
        }

        // 竖杠与 Esc 之间的 1px 细分隔线
        var div = CreateUI("Div", go.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-6f, 0f), new Vector2(1f, 18f));
        var dimg = div.AddComponent<Image>();
        dimg.sprite = whiteSprite;
        dimg.color = new Color(1f, 1f, 1f, 0.18f);
        dimg.raycastTarget = false;

        var cap = CreateLabel(go.transform, "Cap", "Esc", 13, FontStyle.Normal,
            new Color(0.86f, 0.83f, 0.78f, 0.92f), TextAnchor.MiddleCenter);
        SetRect(cap.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(17f, 0f), new Vector2(44f, 18f));
        return go;
    }

    Slider CreateVolumeSlider(Transform parent)
    {
        // 【P4-13 · 鼎文】音量：一行「音量」+ 细轨 4px + 圆点 14px + 右侧百分比
        //   原来的 22×36 白色大方块 + 满宽深底，看起来像没做完的调试控件。
        var root = CreateUI("VolumeSlider", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -168f), new Vector2(440f, 26f));

        // 五格刻度（▌▌▌▌▌ 的观感）：轨道上下各一根短竖线
        for (int t = 1; t <= 4; t++)
        {
            var tick = CreateUI("Tick" + t, root.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(440f * t / 5f, 0f), new Vector2(2f, 12f));
            var tickImg = tick.AddComponent<Image>();
            tickImg.sprite = whiteSprite;
            tickImg.color = new Color(1f, 1f, 1f, 0.10f);
            tickImg.raycastTarget = false;
        }

        var bg = CreateUI("Background", root.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 4f));
        Stretch(bg.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        var bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 0.5f);
        bgRt.anchorMax = new Vector2(1f, 0.5f);
        bgRt.sizeDelta = new Vector2(0f, 4f);
        var bgImg = bg.AddComponent<Image>();
        bgImg.sprite = UITheme.Rounded(64, 8, 2f);
        bgImg.type = Image.Type.Sliced;
        bgImg.color = new Color(1f, 1f, 1f, 0.12f);

        var fillArea = CreateUI("Fill Area", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(fillArea.GetComponent<RectTransform>(), 0f, 0f, 11f, 11f);
        var fill = CreateUI("Fill", fillArea.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(fill.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        var fillImg = fill.AddComponent<Image>();
        fillImg.sprite = UITheme.Rounded(64, 8, 2f);
        fillImg.type = Image.Type.Sliced;
        fillImg.color = new Color(0.851f, 0.660f, 0.300f, 1f);

        var handleArea = CreateUI("Handle Slide Area", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(handleArea.GetComponent<RectTransform>(), 7f, 7f, 0f, 0f);
        var handle = CreateUI("Handle", handleArea.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(14f, 14f));
        var handleImg = handle.AddComponent<Image>();
        handleImg.sprite = UITheme.Rounded(32, 32, 8f);
        handleImg.type = Image.Type.Sliced;
        handleImg.color = new Color(0.980f, 0.860f, 0.520f, 1f);

        var slider = root.AddComponent<Slider>();
        slider.fillRect = fill.GetComponent<RectTransform>();
        slider.handleRect = handle.GetComponent<RectTransform>();
        slider.targetGraphic = handleImg;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = GameAudio.Volume;
        slider.onValueChanged.AddListener(OnVolumeChanged);
        return slider;
    }

    void OnVolumeChanged(float value)
    {
        GameAudio.SetVolume(value);
        RefreshVolumeLabel(GameAudio.Volume);
    }

    void RefreshVolumeLabel(float value)
    {
        if (volumeValueText != null)
            volumeValueText.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    /// <summary>【S2-a 取证】外部（截图探针）触发一次语言切换，等价于点一下另一颗芯片。</summary>
    public void DebugToggleLanguage()
    {
        L.Toggle();
        Debug.Log("[LANGSW] 切换后 = " + L.Current + "（缺译 " + L.MissingCount + "）");
    }

    public void Pause()
    {
        if (panel == null)
            return;

        isOpen = true;
        if (hotkeyBtn != null)
            hotkeyBtn.SetActive(false);
        if (volumeSlider != null)
            volumeSlider.value = GameAudio.Volume;
        RefreshVolumeLabel(GameAudio.Volume);
        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
        PanelFade.In(panel);   // 【C3】0.15s 淡入 + 上浮 12px
        UiSfx.Open();   // 【P2.5-80】
        PauseHub.Acquire("pause");
    }

    public void Resume()
    {
        GameAudio.Save();
        isOpen = false;
        codexOpen = false;   // 【P3-8】
        if (panel != null)
            panel.SetActive(false);
        UiSfx.Close();   // 【P2.5-80】
        padSel = -1;
        PauseHub.Release("pause");
    }

    /// <summary>【P2-C3】打开融合图鉴。不改 timeScale（暂停已经是 0）。
    ///   【P3-8 / ISS-24】图鉴是**主画布下的嵌套 Canvas**，它的 sortingOrder 跨不到
    ///   暂停菜单这个**独立根画布**（5000）之上 —— 光调数字没用（实测暂停会压住图鉴）。
    ///   所以这里把暂停面板整体收起来、关图鉴时再恢复：不依赖跨画布排序，最稳。</summary>
    void OpenCodex()
    {
        codexOpen = true;
        if (panel != null)
            panel.SetActive(false);
        CodexUI.EnsureExists();
        if (CodexUI.instance != null)
            CodexUI.instance.Show();
        else
            OnCodexClosed();   // 图鉴建不出来就别把暂停面板锁没了
    }

    /// <summary>【P3-8】图鉴关闭时回调：把暂停面板恢复回屏幕。</summary>
    public void OnCodexClosed()
    {
        if (!codexOpen)
            return;
        codexOpen = false;
        if (panel != null)
        {
            panel.transform.SetAsLastSibling();
            panel.SetActive(true);
        }
    }

    /// <summary>【v0.2gb】退出游戏 = 按两次。第一下只上膛（改文案），3 秒内再按一次才真退。
    ///   为什么：手柄 LB 在暂停菜单里一步就能落到「退出游戏」，A 一下整局没了。</summary>
    void QuitPressed()
    {
        if (Time.unscaledTime < quitArmedUntil)
        {
            QuitGame();
            return;
        }
        quitArmedUntil = Time.unscaledTime + QuitConfirmSec;
        // 【gh27 · 2026-11-28】原文直写中文字面量 → 英文界面下出现「再按一次确认退出」。
        //   回滚那句（第 113 行）同理。译表里两条本来就有，只是调用没走 L.T。
        if (quitLabel != null) quitLabel.text = L.T("再按一次确认退出");
        Debug.Log("[PAUSE] 退出游戏：已上膛（" + QuitConfirmSec + "s 内再按一次才真退）");
    }

    /// <summary>【P2.5-77】退出游戏：编辑器里停播放，打包后 Application.Quit。</summary>
    void QuitGame()
    {
        // 【v0.2gb】退出也要结算：和「重开一局」同口径。
        //   AbandonRun 走 MetaProgress.OnRunAbandon —— 残响按 70% 入账 + 记进 recentRuns。
        //   旧版这里只有 GameAudio.Save() ⇒ 退出 = 这一局白打（实机：echo 42348 一分没涨）。
        if (LevelDirector.instance != null) LevelDirector.instance.AbandonRun("退出游戏");
        GameAudio.Save();
        isOpen = false;
        codexOpen = false;   // 【P3-8】
        if (panel != null)
            panel.SetActive(false);
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void Restart()
    {
        // 【2026-11-13 · C】重开 = 放弃本局：先把这局的残响按 70% 入账，否则玩家白打
        if (LevelDirector.instance != null) LevelDirector.instance.AbandonRun("重开一局");
        GameAudio.Save();
        isOpen = false;
        codexOpen = false;   // 【P3-8】
        // 【P2-C2c】不再 skip 封面。
        //   原来这里写 true，想"重开时直接进选枪"；但那条路径很脆：
        //   封面已隐藏 + timeScale=0，一旦开局面板没建起来（数据表/顺序问题）
        //   玩家就面对一个冻住、又没有任何可点东西的画面（顶文实测：
        //   "没有开始/进入教程/设置，点击玩的界面也没反应"）。
        //   改成跟首次开局走**同一条已知正常的路径**：显示封面 → 点“开始” → 进选枪。
        //   （另：CoverUI 里加了看门狗，即使将来再出现同类问题也不会卡死。）
        CoverUI.skipToGunSelect = false;
        MaterialWallet.mat = MaterialWallet.StartMaterial;
        ScoreBoard.scroes = 0;
        BuffRuntime.Reset();
        PauseHub.ForceResume("暂停菜单·重开一局");
        SceneManager.LoadScene(0);
    }

    void ReturnToCover()
    {
        // 【2026-11-13 · C】回封面同上
        if (LevelDirector.instance != null) LevelDirector.instance.AbandonRun("返回初始界面");
        GameAudio.Save();
        UiSfx.Back();   // 【P2.5-80】
        isOpen = false;
        codexOpen = false;   // 【P3-8】
        CoverUI.skipToGunSelect = false;
        MaterialWallet.mat = MaterialWallet.StartMaterial;
        ScoreBoard.scroes = 0;
        BuffRuntime.Reset();
        PauseHub.ForceResume("暂停菜单·回封面");
        // 【2026-11-01】回封面必须停环境音：AmbientDirector 是 DontDestroyOnLoad，
        //   以前只在开局停 → 退回封面后雨声还在响（鼎文：串音、有时来回串）
        AmbientDirector.StopAll();
        SceneManager.LoadScene(0);
    }

    // ============================================================
    // 【S2-a · 2026-11-25】语言开关
    //   位置：暂停面板「音量」下方一行「语言 [中文][English]」。
    //   切换走 L.SetLang —— 它内部会写存档 settings.language 并广播 OnChanged，
    //   本面板订阅后整面板重刷 ⇒ 切完即时变英文，重启/下一局仍是英文。
    //   英文表缺译时回落中文，不会空白（L.T 的约定）。
    // ============================================================
    // 【S2-a2 · 2026-11-25】提示行只留「游戏中按 Start 暂停」。
    //   原来那句把 LB/RB、A、B 也写进来了，跟屏幕底部的 PadHintBar 完全重复；
    //   更要命的是它长到中文 555px、英文 732px，而卡片只有 560px 宽
    //   （旧 rect 还给到 880 且 Overflow ⇒ 从不裁切，直接画到卡片外）。
    //   现在：文案去重 + rect 收到 520（卡片宽减 40 内边距）+ TextFit 自适应。
    const string PadHintKey = "游戏中按 Start 暂停";
    const float PadHintMaxWidth = 520f;
    const int PadHintBaseSize = 16;

    /// <summary>登记一段会随语言变化的文案（立即按当前语言写一次）。</summary>
    Text Reg(Text t, string key)
    {
        if (t == null) return null;
        t.text = L.T(key);
        runtimeTexts.Add(t);
        runtimeKeys.Add(key);
        return t;
    }

    /// <summary>登记一个按钮内部的标题文本。</summary>
    Text RegBtn(Button b, string key)
    {
        if (b == null) return null;
        return Reg(b.GetComponentInChildren<Text>(), key);
    }

    Button CreateLangChip(Transform parent, string label, Vector2 anchored, float width, L.Lang target)
    {
        var go = CreateUI("Lang_" + target, parent, new Vector2(1f, 1f), new Vector2(1f, 1f),
            anchored, new Vector2(width, 40f));
        var img = go.AddComponent<Image>();
        img.sprite = UITheme.Rounded(96, 40, 8f);
        img.type = Image.Type.Sliced;
        img.color = new Color(0.22f, 0.22f, 0.24f, 0.95f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => SwitchLang(target));
        btn.onClick.AddListener(UiSfx.Click);

        // 语言名用它自己的文字写死（不查表）：中文就叫「中文」，英文就叫「English」
        var t = CreateLabel(go.transform, "Text", label, 20, FontStyle.Bold,
            new Color(0.72f, 0.73f, 0.76f), TextAnchor.MiddleCenter);
        t.rectTransform.anchorMin = Vector2.zero;
        t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = Vector2.zero;
        t.rectTransform.offsetMax = Vector2.zero;
        return btn;
    }

    void SwitchLang(L.Lang target)
    {
        if (L.Current != target) L.SetLang(target);   // 广播 → RefreshTexts
        else RefreshLangChips();
        Debug.Log("[L] 暂停面板切换 → " + target + "（英文表 " + L.TableCount + " 条）");
    }

    void RefreshLangChips()
    {
        bool zh = L.Current == L.Lang.ZH;
        StyleLangChip(langZhBtn, zh);
        StyleLangChip(langEnBtn, !zh);
    }

    void StyleLangChip(Button b, bool on)
    {
        if (b == null) return;
        Color c = on ? new Color(0.72f, 0.28f, 0.08f, 0.95f) : new Color(0.22f, 0.22f, 0.24f, 0.95f);
        var img = b.GetComponent<Image>();
        if (img != null)
        {
            img.color = c;
            // 手柄高亮是拿 padBaseColors 叠加的 —— 底色变了要同步，否则高亮一过就回旧色
            int i = padBtns.IndexOf(b);
            if (i >= 0 && i < padBaseColors.Count) padBaseColors[i] = c;
        }
        var t = b.GetComponentInChildren<Text>();
        if (t != null) t.color = on ? Color.white : new Color(0.72f, 0.73f, 0.76f);
    }

    /// <summary>语言变化 → 本面板所有已登记文案重刷。</summary>
    void RefreshTexts()
    {
        for (int i = 0; i < runtimeTexts.Count; i++)
        {
            var t = runtimeTexts[i];
            if (t != null) t.text = L.T(runtimeKeys[i]);
        }
        quitArmedUntil = 0f;      // 退出二次确认的临时文案一并作废
        RefreshLangChips();
        FitPadHint();
    }

    /// <summary>【S2-a2】提示行：回原字号 → 量宽度 → 超了就缩，并把宽度打进日志自证。</summary>
    void FitPadHint()
    {
        if (padHint == null) return;
        padHint.fontSize = PadHintBaseSize;     // 不回原字号会越切越小
        float w = TextFit.Fit(padHint, PadHintMaxWidth);
        Debug.Log("[LANGSW] 提示行 " + w.ToString("F0") + "px / 上限 " + PadHintMaxWidth.ToString("F0")
            + "px｜字号 " + padHint.fontSize + "｜「" + padHint.text + "」");
    }

    Button CreateMenuButton(Transform parent, string label, Vector2 anchored, Color color, UnityEngine.Events.UnityAction onClick)
    {
        var go = CreateUI(label, parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            anchored, new Vector2(360f, 64f));
        // 【P4-13 · A4】接 UITheme：圆角深底 + 金细边（档位由 GB_THEME 控制）
        //   + 选中/悬停左侧 3px 金竖条 —— 手柄导航时「选中了但看不出」的老问题一并修掉。
        var img = go.AddComponent<Image>();
        var btn = go.AddComponent<Button>();
        // 【P4-13】唯一工厂：同名按钮全站同款
        UIButtons.Style(btn, img, label, UITheme.FontH1);
        btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(UiSfx.Click);   // 【P2.5-80】UI 点击音

        var text = CreateLabel(go.transform, "Text", label, UITheme.FontH1, FontStyle.Bold,
            UITheme.KindOf(label) == UITheme.Kind.Primary ? UITheme.TextOnGold : UITheme.TextPrimary,
            TextAnchor.MiddleCenter);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        return btn;
    }

    Font LoadChineseFont()
    {
        return CjkFont.Get();
    }

    static Sprite MakeWhiteSprite()
    {
        var tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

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

    static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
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
        text.font = uiFont;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = align;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    void OnDestroy()
    {
        PauseHub.Release("pause");   // 【S3·B18】兜底
        L.OnChanged -= RefreshTexts;
        if (instance == this)
        {
            instance = null;
            isOpen = false;
        }
    }
}
