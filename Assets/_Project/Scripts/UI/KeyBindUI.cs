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

    Button resetBtn, closeBtn;
    Text flashText;
    string flash;
    float flashUntil;

    int navSel = -1;
    int capturing = -1;
    float captureAt;
    bool autoShown;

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
        if (instance.root != null) instance.root.SetActive(true);
        instance.RefreshLabels();
        instance.SelectNav(0);
        Debug.Log("[BIND] 打开按键设置");
    }

    public static void Hide()
    {
        if (instance == null) return;
        instance.open = false;
        instance.capturing = -1;
        if (instance.root != null) instance.root.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void Update()
    {
        // 【自测】GB_KEYBINDTEST=1：开局 2 秒自动打开面板（截图验收布局用）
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

        // 键盘/鼠标：0~349（350 起是手柄按钮，单独扫）
        for (int i = 1; i < 350; i++)
        {
            KeyCode k = (KeyCode)i;
            if (!Input.GetKeyDown(k)) continue;

            if (k == KeyCode.Escape) { CancelCapture(); return; }

            Bindings.SetKey(Bindings.ActionAt(cap), k);
            Flash("「" + Bindings.NameAt(cap) + "」键盘键 → " + Bindings.KeyName(k));
            Debug.Log("[BIND] 键盘 " + Bindings.NameAt(cap) + " = " + k);
            EndCapture();
            return;
        }

        // 手柄按钮 0~9
        for (int b = 0; b < 10; b++)
        {
            if (!InputHub.PadDown(b)) continue;

            if (b == InputHub.PadB) { CancelCapture(); return; }   // B 取消，别绑成「取消键」

            Bindings.SetPad(Bindings.ActionAt(cap), b);
            Flash("「" + Bindings.NameAt(cap) + "」手柄键 → " + Bindings.PadName(b));
            Debug.Log("[BIND] 手柄 " + Bindings.NameAt(cap) + " = " + Bindings.PadName(b));
            EndCapture();
            return;
        }
    }

    void CancelCapture()
    {
        Flash("已取消");
        EndCapture();
    }

    void EndCapture()
    {
        capturing = -1;
        RefreshLabels();
        SelectNav(navSel);
    }

    // ---------------- 导航 ----------------

    void TickNavigate()
    {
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
            if (keyLabels[i] != null)
                keyLabels[i].text = (capturing == i) ? "按任意键…" : Bindings.KeyNameAt(i);
            if (padLabels[i] != null)
                padLabels[i].text = (capturing == i) ? "按手柄…" : Bindings.PadNameAt(i);
        }
    }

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
        Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1040f, 640f));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = whiteSprite;
        cardImg.color = new Color(0.10f, 0.10f, 0.12f, 0.98f);
        var col = card.AddComponent<Outline>();
        col.effectColor = new Color(0.95f, 0.72f, 0.28f, 0.45f);
        col.effectDistance = new Vector2(2f, -2f);

        var title = NewText(card.transform, "Title", "按键设置", 38, FontStyle.Bold,
            new Color(1f, 0.90f, 0.60f), TextAnchor.MiddleCenter);
        Place(title, new Vector2(0.5f, 0.5f), new Vector2(0f, 268f), new Vector2(800f, 48f));

        var hint = NewText(card.transform, "Hint",
            "点键位格后按下新键　·　手柄 LB/RB 或摇杆上下移动 · A 确认 · B 返回　·　撞车自动交换",
            18, FontStyle.Normal, new Color(0.68f, 0.66f, 0.62f), TextAnchor.MiddleCenter);
        Place(hint, new Vector2(0.5f, 0.5f), new Vector2(0f, 222f), new Vector2(960f, 30f));

        // 列头
        var c0 = NewText(card.transform, "ColAction", "动作", 18, FontStyle.Bold,
            new Color(0.75f, 0.75f, 0.72f), TextAnchor.MiddleLeft);
        Place(c0, new Vector2(0.5f, 0.5f), new Vector2(-420f, 176f), new Vector2(140f, 26f));
        var c1 = NewText(card.transform, "ColKey", "键盘", 18, FontStyle.Bold,
            new Color(0.75f, 0.75f, 0.72f), TextAnchor.MiddleCenter);
        Place(c1, new Vector2(0.5f, 0.5f), new Vector2(-60f, 176f), new Vector2(280f, 26f));
        var c2 = NewText(card.transform, "ColPad", "手柄", 18, FontStyle.Bold,
            new Color(0.75f, 0.75f, 0.72f), TextAnchor.MiddleCenter);
        Place(c2, new Vector2(0.5f, 0.5f), new Vector2(215f, 176f), new Vector2(180f, 26f));

        nav.Clear();

        for (int i = 0; i < Bindings.Count; i++)
        {
            int captured = i;
            float y = 118f - i * 76f;

            var name = NewText(card.transform, "N" + i, Bindings.NameAt(i), 24, FontStyle.Normal,
                new Color(0.94f, 0.93f, 0.90f), TextAnchor.MiddleLeft);
            Place(name, new Vector2(0.5f, 0.5f), new Vector2(-420f, y), new Vector2(160f, 40f));

            keyBtns[i] = NewButton(card.transform, "K" + i, Bindings.KeyNameAt(i),
                new Vector2(-60f, y), new Vector2(280f, 56f), new Color(0.20f, 0.22f, 0.26f, 1f),
                () => BeginCapture(captured));
            keyLabels[i] = keyBtns[i].GetComponentInChildren<Text>();
            nav.Add(keyBtns[i]);

            padBtns[i] = NewButton(card.transform, "P" + i, Bindings.PadNameAt(i),
                new Vector2(215f, y), new Vector2(180f, 56f), new Color(0.20f, 0.26f, 0.22f, 1f),
                () => BeginCapture(captured));
            padLabels[i] = padBtns[i].GetComponentInChildren<Text>();
            nav.Add(padBtns[i]);
        }

        flashText = NewText(card.transform, "Flash", "", 20, FontStyle.Normal,
            new Color(0.62f, 0.85f, 1f), TextAnchor.MiddleCenter);
        Place(flashText, new Vector2(0.5f, 0.5f), new Vector2(0f, -196f), new Vector2(900f, 30f));

        resetBtn = NewButton(card.transform, "Reset", "恢复默认",
            new Vector2(-150f, -262f), new Vector2(240f, 54f), new Color(0.28f, 0.28f, 0.32f, 1f),
            () =>
            {
                Bindings.ResetDefaults();
                capturing = -1;
                RefreshLabels();
                Flash("已恢复默认");
            });
        nav.Add(resetBtn);

        closeBtn = NewButton(card.transform, "Close", "关闭",
            new Vector2(150f, -262f), new Vector2(240f, 54f), new Color(0.34f, 0.20f, 0.18f, 1f),
            Hide);
        nav.Add(closeBtn);

        root.SetActive(open);
    }

    void BeginCapture(int i)
    {
        capturing = i;
        captureAt = Time.unscaledTime + 0.15f;
        RefreshLabels();
        Flash("正在改「" + Bindings.NameAt(i) + "」——按新键，Esc 取消");
        Debug.Log("[BIND] 开始捕获 " + Bindings.NameAt(i));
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

        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;
        img.raycastTarget = true;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.25f, 1.22f, 1.1f, 1f);
        cb.selectedColor = new Color(1.30f, 1.26f, 1.05f, 1f);
        cb.pressedColor = new Color(0.72f, 0.70f, 0.66f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(UiSfx.Click);

        var t = NewText(go.transform, "T", label, 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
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
