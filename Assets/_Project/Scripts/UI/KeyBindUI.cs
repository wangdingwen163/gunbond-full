using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>【v0.2dh】按键设置面板（UGUI 版，支持手柄导航）。
///
/// 【为什么从 IMGUI 重写】
///   v0.2dg 的 OnGUI 版本鼠标能用、键盘能改，但手柄在面板里寸步难行 ——
///   摇杆移不动光标，等于「有手柄的人改不了手柄键位」。
///   UGUI + EventSystem 才能吃到 Unity 的选择焦点体系；导航再自己补一层，
///   因为默认的 StandaloneInputModule 只认 Vector/Submit/Cancel 三个轴，
///   而这三个轴默认只挂了键盘。
///
/// 【导航规则】
///   LB / 左摇杆向上   → 上一格
///   RB / 左摇杆向下   → 下一格
///   A                → 按下当前格
///   B / Esc          → 正在捕获则取消；否则关闭面板
///   鼠标照样能点（点哪格就选中哪格）
///
/// 【捕获】
///   点键位格 → 「按任意键…」→ 下一个按下的键盘键/手柄键生效。
///   开面板那一下的按键不算（0.15s 武装延迟），否则点确认的 A 会立刻被绑上去。
/// </summary>
public class KeyBindUI : MonoBehaviour
{
    static KeyBindUI instance;
    public static bool IsOpen { get { return instance != null && instance.open; } }

    bool open;
    bool built;
    GameObject root;
    Canvas canvas;

    readonly Button[] keyBtns = new Button[Bindings.Count];
    readonly Button[] padBtns = new Button[Bindings.Count];
    readonly Text[] keyLabels = new Text[Bindings.Count];
    readonly Text[] padLabels = new Text[Bindings.Count];
    readonly List<Button> nav = new List<Button>();

    // 【A5b】分组发丝线 + 冲突红边
    Image hairKey, hairPad;
    Color[] keyEdge0, padEdge0;
    int clashKeyCount, clashPadCount;

    Button resetBtn, closeBtn;
    Text flashText;
    string flash;
    float flashUntil;

    int navSel = -1;
    int capturing = -1;
    // 【v0.2fy】这次点的是哪一栏：false=键盘格，true=手柄格。
    //   以前两栏共用一个 capturing，捕获时不分栏位 → 键盘格按手柄键会写进手柄栏，
    //   手上的格子纹丝不动，看起来就是"没反应"。
    bool capturingPad;
    float captureAt;
    bool autoShown;
    bool previewArmed = true;

    void previewKeyClashPreviewLog()
    {
        Debug.Log("[A5b] 预览：把「射击」画成冲突红边（仅视觉，键位未改）");
        if (keyLabels != null) RefreshLabels();
    }

    Sprite whiteSprite;
    float lastStickY;

    // ---------------- 生命周期 ----------------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void BootReg()
    {
        if (instance != null) return;
        var go = new GameObject("KeyBindUI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<KeyBindUI>();
    }

    public static void Show()
    {
        if (instance == null) BootReg();
        if (instance == null) return;
        instance.open = true;
        instance.capturing = -1;
        if (!instance.built) instance.Build();
        if (instance.root != null)
        {
            instance.root.SetActive(true);
            PanelFade.In(instance.root);   // 【C3】0.15s 淡入（Canvas 根，只淡入不位移）
            // 【P4-13】整页缩 12%（只缩整体，不缩字号，保持可读）
            instance.root.transform.localScale = new Vector3(0.88f, 0.88f, 1f);
        }
        instance.RefreshLabels();
        instance.SelectNav(0);
        // 【v0.2fg】武装延迟：打开面板的那一下 A 不能在下一帧又被 TickNavigate 读到，
        //   否则会立刻触发第一行 → 直接进「捕获」，玩家会以为面板自己乱跳。
        instance.navArmAt = Time.unscaledTime + 0.25f;
        Debug.Log("[BIND] 打开按键设置");
    }

    public static void Hide()
    {
        if (instance == null) return;
        instance.open = false;
        instance.capturing = -1;
        if (instance.root != null) instance.root.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        // 【v0.2fg】按键设置是「替换」暂停面板开的，关掉要把暂停面板放回来
        if (PauseMenu.instance != null) PauseMenu.instance.OnKeyBindClosed();
    }

    void Update()
    {
        // 【自测】GB_KEYBINDTEST=1：开局 2 秒自动打开面板（截图验收布局用）
        if (previewArmed && System.Environment.GetEnvironmentVariable("GB_BINDCLASH") == "1")
        {
            previewArmed = false;
            previewKeyClash = 0;
            previewKeyClashPreviewLog();
        }

        if (!autoShown && System.Environment.GetEnvironmentVariable("GB_KEYBINDTEST") == "1"
            && Time.unscaledTime > 2f)
        {
            autoShown = true;
            Show();
            Debug.Log("[BIND] 自测：自动打开按键设置面板");
        }

        if (Input.GetKeyDown(KeyCode.F8))
        {
            if (open) Hide(); else Show();
        }
        if (!open) return;

        if (capturing >= 0) { TickCapture(); return; }
        TickNavigate();

        // 关闭：B / Esc
        if (InputHub.PadDown(InputHub.PadB) || Input.GetKeyDown(KeyCode.Escape))
        {
            Hide();
            return;
        }
    }

    // ---------------- 捕获 ----------------

    void TickCapture()
    {
        if (Time.unscaledTime < captureAt) return;   // 武装延迟：别把「点格子那一下」绑上去

        int cap = capturing;

        // 【v0.2fy】键盘/鼠标 扫描上界必须是 330，不是 350。
        //   Unity 的 KeyCode.JoystickButton0 = 330（330~337 = A/B/X/Y/LB/RB/Back/Start）。
        //   原来写 i < 350 会把这 8 个手柄键也当键盘键扫进来，于是
        //   「点键盘格 → 按 Y」被写成 keys[i] = JoystickButton3，手柄栏一个字没变。
        const int KeyScanEnd = (int)KeyCode.JoystickButton0;

        for (int i = 1; i < KeyScanEnd; i++)
        {
            KeyCode k = (KeyCode)i;
            if (!Input.GetKeyDown(k)) continue;

            if (k == KeyCode.Escape) { CancelCapture(); return; }

            if (capturingPad)
            {
                // 选手柄格却按了键盘键：不改写，只提示（继续等手柄键）
                Flash(L.T("这是键盘键 —— 请点左边的「键盘」那一格"));
                Debug.Log("[BIND] 串台：手柄格收到键盘键 " + k + "，已忽略");
                return;
            }

            Bindings.SetKey(Bindings.ActionAt(cap), k);
            Flash(L.T("「{0}」键盘键 → {1}", Bindings.NameAt(cap), Bindings.KeyName(k)));
            Debug.Log("[BIND] 键盘 " + Bindings.NameAt(cap) + " = " + k);
            EndCapture();
            return;
        }

        // 手柄按钮 0~9
        for (int b = 0; b < 10; b++)
        {
            if (!InputHub.PadDown(b)) continue;

            if (b == InputHub.PadB) { CancelCapture(); return; }   // B 取消，别绑成「取消键」

            if (!capturingPad)
            {
                // 选键盘格却按了手柄键：不改写，只提示（继续等键盘键）
                Flash(L.T("这是手柄键 —— 请点右边的「手柄」那一格"));
                Debug.Log("[BIND] 串台：键盘格收到手柄键 " + Bindings.PadName(b) + "，已忽略");
                return;
            }

            Bindings.SetPad(Bindings.ActionAt(cap), b);
            Flash(L.T("「{0}」手柄键 → {1}", Bindings.NameAt(cap), Bindings.PadName(b)));
            Debug.Log("[BIND] 手柄 " + Bindings.NameAt(cap) + " = " + Bindings.PadName(b));
            EndCapture();
            return;
        }
    }

    void CancelCapture()
    {
        Flash(L.T("已取消"));
        EndCapture();
    }

    void EndCapture()
    {
        capturing = -1;
        RefreshLabels();
        SelectNav(navSel);
    }

    // ---------------- 导航 ----------------

    float navArmAt;

    void TickNavigate()
    {
        // 【v0.2fg】刚打开的一小段时间内不响应导航/确认（吃掉「打开它的那一次 A」）
        if (Time.unscaledTime < navArmAt)
        {
            lastStickY = InputHub.Move.y;
            return;
        }

        float vy = InputHub.Move.y;   // 左摇杆（也含 WS，键鼠用户顺手）
        bool down = vy > 0.55f && lastStickY <= 0.55f;
        bool up = vy < -0.55f && lastStickY >= -0.55f;
        lastStickY = vy;

        if (InputHub.PadDown(InputHub.PadLB) || up) Step(-1);
        if (InputHub.PadDown(InputHub.PadRB) || down) Step(+1);

        if (InputHub.PadDown(InputHub.PadA) && navSel >= 0 && navSel < nav.Count)
        {
            Button b = nav[navSel];
            if (b != null && b.interactable) b.onClick.Invoke();
        }
    }

    void Step(int d)
    {
        if (nav.Count == 0) return;
        if (navSel < 0) navSel = 0;
        else navSel = ((navSel + d) % nav.Count + nav.Count) % nav.Count;
        SelectNav(navSel);
    }

    void SelectNav(int idx)
    {
        if (idx < 0 || idx >= nav.Count) return;
        navSel = idx;
        if (EventSystem.current != null && nav[idx] != null)
            EventSystem.current.SetSelectedGameObject(nav[idx].gameObject);
    }

    // ---------------- 文案 ----------------

    void RefreshLabels()
    {
        for (int i = 0; i < Bindings.Count; i++)
        {
            // 【v0.2fy】只有正在捕获的那一栏显示提示，另一栏照常显示当前键值
            if (keyLabels[i] != null)
                keyLabels[i].text = (capturing == i && !capturingPad) ? L.T("按键盘…") : Bindings.KeyNameAt(i);
            if (padLabels[i] != null)
                padLabels[i].text = (capturing == i && capturingPad) ? L.T("按手柄…") : Bindings.PadNameAt(i);
        }
        ApplyClashMarks();
    }

    /// <summary>【A5b】冲突红边：同一个键被两个动作抢，或者撞到界面保留键（A 确认 / B 返回）。</summary>
    void ApplyClashMarks()
    {
        if (keyEdge0 == null) return;
        clashKeyCount = 0; clashPadCount = 0;
        for (int i = 0; i < Bindings.Count; i++)
        {
            bool ck = ClashKey(i), cp = ClashPad(i);
            if (ck) clashKeyCount++;
            if (cp) clashPadCount++;

            var ko = keyBtns[i] != null ? keyBtns[i].GetComponent<Outline>() : null;
            if (ko != null)
            {
                ko.effectColor = ck ? ClashColor : keyEdge0[i];
                ko.effectDistance = new Vector2(ck ? 2.2f : 1.5f, ck ? -2.2f : -1.5f);
            }
            var po = padBtns[i] != null ? padBtns[i].GetComponent<Outline>() : null;
            if (po != null)
            {
                po.effectColor = cp ? ClashColor : padEdge0[i];
                po.effectDistance = new Vector2(cp ? 2.2f : 1.5f, cp ? -2.2f : -1.5f);
            }
        }
        Debug.Log("[A5b] 冲突检查：键盘 " + clashKeyCount + " 处 · 手柄 " + clashPadCount + " 处");
    }

    static readonly Color ClashColor = new Color(0.93f, 0.30f, 0.26f, 0.95f);
    static readonly int[] UiReservedPads = { InputHub.PadA, InputHub.PadB };

    /// <summary>「暂停」这一条本来就该用 Esc / Start，不参与冲突判定。</summary>
    static bool IsPauseIdx(int i) { return Bindings.ActionAt(i) == GameAction.Pause; }

    bool ClashKey(int i)
    {
        if (previewKeyClash == i) return true;
        if (IsPauseIdx(i)) return false;
        KeyCode k = Bindings.KeyRawAt(i);
        if (k == KeyCode.None) return false;
        if ((int)k >= (int)KeyCode.JoystickButton0) return false;   // 【v0.2fy】手柄码不算键盘键
        if (k == KeyCode.F8) return true;                       // 调试面板开关
        for (int j = 0; j < Bindings.Count; j++)                 // 同键互抢（防御：改键会交换，正常恒 0）
            if (j != i && Bindings.KeyRawAt(j) == k) return true;
        return false;
    }

    bool ClashPad(int i)
    {
        if (IsPauseIdx(i)) return false;
        int p = Bindings.PadRawAt(i);
        if (p < 0) return false;
        for (int r = 0; r < UiReservedPads.Length; r++)          // 撞界面键：A 确认 / B 返回
            if (p == UiReservedPads[r]) return true;
        for (int j = 0; j < Bindings.Count; j++)
            if (j != i && Bindings.PadRawAt(j) == p) return true;
        return false;
    }

    static int previewKeyClash = -1;   // 【验收用】GB_BINDCLASH=1 → 0（只看红边，不改键位）

    void Flash(string msg)
    {
        flash = msg;
        flashUntil = Time.unscaledTime + 2.5f;
        if (flashText != null) flashText.text = msg;
    }

    // ---------------- 构建 ----------------

    void Build()
    {
        built = true;
        whiteSprite = WhiteSprite();

        var canvasGo = new GameObject("KeyBindCanvas", typeof(RectTransform));
        canvasGo.layer = 5;
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 3200;   // 压过暂停菜单（PauseMenu 用的是默认层）

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = canvasGo;

        // 背板
        var dim = NewUI("Dim", canvasGo.transform);
        Place(dim, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000f, 4000f));
        var dimImg = dim.AddComponent<Image>();
        dimImg.sprite = whiteSprite;
        dimImg.color = new Color(0f, 0f, 0f, 0.82f);
        dimImg.raycastTarget = true;

        // 卡片
        var card = NewUI("Card", canvasGo.transform);
        Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 640f));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = whiteSprite;
        cardImg.color = new Color(0.10f, 0.10f, 0.12f, 0.98f);
        var col = card.AddComponent<Outline>();
        col.effectColor = new Color(0.95f, 0.72f, 0.28f, 0.45f);
        col.effectDistance = new Vector2(2f, -2f);

        var title = NewText(card.transform, "Title", L.T("按键设置"), 38, FontStyle.Bold,
            new Color(1f, 0.90f, 0.60f), TextAnchor.MiddleCenter);
        Place(title, new Vector2(0.5f, 0.5f), new Vector2(0f, 268f), new Vector2(800f, 48f));

        var hint = NewText(card.transform, "Hint",
            L.T("左边格收键盘/鼠标键　·　右边格收手柄键　·　撞车自动交换"),
            18, FontStyle.Normal, new Color(0.68f, 0.66f, 0.62f), TextAnchor.MiddleCenter);
        // 【S2-c · 方案 A】只留"点哪格"这条本职信息，单行：中文 511px / 英文 545px（822 框富余）。
        //   手柄操作（LB/RB 移动 · A 确认 · B 返回）归到底部全局提示带 —— 与其它 8 个页面同一套规则。
        Place(hint, new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(860f, 30f));
        TextFit.Fit(hint, 820f, 15);   // 兼底：以后文案变长也不会冲出卡片

        // 列头
        var c0 = NewText(card.transform, "ColAction", L.T("动作"), 18, FontStyle.Bold,
            new Color(0.75f, 0.75f, 0.72f), TextAnchor.MiddleLeft);
        // 【P4-13】动作↔键盘 间距 20（原 60），键盘↔手柄 间距 60
        // 【P4-13】三列中心 −220 / −40 / +220（宽 200）→ 整组 640 仍居中，左右各留 130 内边距
        Place(c0, new Vector2(0.5f, 0.5f), new Vector2(-220f, 176f), new Vector2(200f, 26f));
        var c1 = NewText(card.transform, "ColKey", L.T("键盘"), 18, FontStyle.Bold,
            new Color(0.75f, 0.75f, 0.72f), TextAnchor.MiddleCenter);
        Place(c1, new Vector2(0.5f, 0.5f), new Vector2(-40f, 176f), new Vector2(200f, 26f));
        var c2 = NewText(card.transform, "ColPad", L.T("手柄"), 18, FontStyle.Bold,
            new Color(0.75f, 0.75f, 0.72f), TextAnchor.MiddleCenter);
        Place(c2, new Vector2(0.5f, 0.5f), new Vector2(220f, 176f), new Vector2(200f, 26f));

        // 【A5b】键盘 / 手柄 两组标题下发丝线（这条线是"分组"的视觉凭据，原来两列只是并排文字）
        hairKey = UITheme.Hairline(card.transform, 168f, 0.34f, "HairKey");
        Place(hairKey.gameObject, new Vector2(0.5f, 0.5f), new Vector2(-40f, 158f), new Vector2(168f, 1f));
        hairPad = UITheme.Hairline(card.transform, 168f, 0.34f, "HairPad");
        Place(hairPad.gameObject, new Vector2(0.5f, 0.5f), new Vector2(220f, 158f), new Vector2(168f, 1f));

        nav.Clear();

        for (int i = 0; i < Bindings.Count; i++)
        {
            int captured = i;
            float y = 118f - i * 76f;

            var name = NewText(card.transform, "N" + i, Bindings.NameAt(i), 24, FontStyle.Normal,
                new Color(0.94f, 0.93f, 0.90f), TextAnchor.MiddleLeft);
            Place(name, new Vector2(0.5f, 0.5f), new Vector2(-220f, y), new Vector2(200f, 40f));

            // 【v0.2fy】两栏各自记住来源，串台只提示不改写
            //   两个 bool 都不再被赋值（常量捕获），避免两个闭包共享同一个变量
            bool keyCol = false, padCol = true;
            keyBtns[i] = NewButton(card.transform, "K" + i, Bindings.KeyNameAt(i),
                new Vector2(-40f, y), new Vector2(200f, 52f), new Color(0.20f, 0.22f, 0.26f, 1f),
                () => BeginCapture(captured, keyCol));
            keyLabels[i] = keyBtns[i].GetComponentInChildren<Text>();
            nav.Add(keyBtns[i]);

            padBtns[i] = NewButton(card.transform, "P" + i, Bindings.PadNameAt(i),
                new Vector2(220f, y), new Vector2(200f, 52f), new Color(0.20f, 0.26f, 0.22f, 1f),
                () => BeginCapture(captured, padCol));
            padLabels[i] = padBtns[i].GetComponentInChildren<Text>();
            nav.Add(padBtns[i]);
        }

        keyEdge0 = new Color[Bindings.Count];
        padEdge0 = new Color[Bindings.Count];
        for (int i = 0; i < Bindings.Count; i++)
        {
            var ko = keyBtns[i].GetComponent<Outline>();
            var po = padBtns[i].GetComponent<Outline>();
            keyEdge0[i] = ko != null ? ko.effectColor : Color.white;
            padEdge0[i] = po != null ? po.effectColor : Color.white;
        }

        flashText = NewText(card.transform, "Flash", "", 20, FontStyle.Normal,
            new Color(0.62f, 0.85f, 1f), TextAnchor.MiddleCenter);
        Place(flashText, new Vector2(0.5f, 0.5f), new Vector2(0f, -196f), new Vector2(900f, 30f));

        resetBtn = NewButton(card.transform, "Reset", L.T("恢复默认"),
            new Vector2(-150f, -262f), new Vector2(240f, 54f), new Color(0.28f, 0.28f, 0.32f, 1f),
            () =>
            {
                Bindings.ResetDefaults();
                capturing = -1;
                RefreshLabels();
                Flash(L.T("已恢复默认"));
            });
        nav.Add(resetBtn);

        closeBtn = NewButton(card.transform, "Close", L.T("关闭"),
            new Vector2(150f, -262f), new Vector2(240f, 54f), new Color(0.34f, 0.20f, 0.18f, 1f),
            Hide);
        nav.Add(closeBtn);

        root.SetActive(open);

        // 【S2-c · 2026-11-25】语言变了：整只重建（本页含动作名/键名/列头，且按键名来自 Bindings）
        L.OnChanged -= OnLangChanged;
        L.OnChanged += OnLangChanged;
    }

    void OnLangChanged()
    {
        if (!built) return;
        bool wasOpen = open;
        LTexts.Forget(canvas != null ? canvas.transform : null);
        if (canvas != null) Destroy(canvas.gameObject);
        canvas = null; root = null; built = false;
        if (wasOpen) Show();
    }

    void OnDestroy()
    {
        L.OnChanged -= OnLangChanged;
    }

    void BeginCapture(int i, bool padColumn)
    {
        capturing = i;
        capturingPad = padColumn;
        captureAt = Time.unscaledTime + 0.15f;
        RefreshLabels();
        Flash(L.T("正在改「{0}·{1}」——按{2}，Esc 取消", Bindings.NameAt(i), padColumn ? L.T("手柄") : L.T("键盘"),
            padColumn ? L.T("手柄键") : L.T("键盘/鼠标键")));
        Debug.Log("[BIND] 开始捕获 " + Bindings.NameAt(i) + (padColumn ? "（手柄栏）" : "（键盘栏）"));
    }

    // ---------------- 小工具 ----------------

    static Sprite WhiteSprite()
    {
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var px = new Color32[16];
        for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
    }

    GameObject NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        return go;
    }

    Text NewText(Transform parent, string name, string content, int size, FontStyle style,
        Color color, TextAnchor anchor)
    {
        var go = NewUI(name, parent);
        var t = go.AddComponent<Text>();
        t.font = CjkFont.Get();
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = anchor;
        t.text = content;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    Button NewButton(Transform parent, string name, string label, Vector2 pos, Vector2 size,
        Color color, UnityAction onClick)
    {
        var go = NewUI(name, parent);
        Place(go, new Vector2(0.5f, 0.5f), pos, size);

        // 【P4-13 · A5】每个键位格做成小卡片：圆角 + 1px 边 + 选中竖条，
        //   不再是一块纯色方块（原来只有底色差，手柄选中几乎看不出来）。
        var img = go.AddComponent<Image>();
        img.raycastTarget = true;
        var btn = go.AddComponent<Button>();
        UIButtons.Style(btn, img, label);
        btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(UiSfx.Click);

        var t = NewText(go.transform, "T", label, UITheme.FontBody, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleCenter);
        Place(t, new Vector2(0.5f, 0.5f), Vector2.zero, size);

        return btn;
    }

    void Place(Component c, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        if (c == null) return;
        Place(c.gameObject, anchor, pos, size);
    }

    void Place(GameObject go, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = go.GetComponent<RectTransform>();
        if (rt == null) return;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
