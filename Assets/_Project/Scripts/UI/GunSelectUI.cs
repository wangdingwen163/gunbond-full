using System;
using UnityEngine;
using UnityEngine.UI;

public class GunSelectUI : MonoBehaviour
{
    public static GunSelectUI instance;

    public static bool IsShowing
    {
        get
        {
            return instance != null && instance.root != null && instance.root.activeSelf;
        }
    }

    GameObject root;
    GameObject firstPanel;
    GameObject fusionPanel;
    Transform fusionRow;
    Font uiFont;
    Sprite whiteSprite;
    bool built;

    /// <summary>【P2-B · M4】武器总表（唯一数据源）。</summary>
    static WeaponDatabase Database
    {
        get { return GunManager.instance != null ? GunManager.instance.Database : null; }
    }
    // ---- 输入护栏（刻意不碰 GraphicRaycaster / CanvasGroup）----
    float openedAt = -999f;
    bool mouseArmed;

    void ArmPanel()
    {
        openedAt = Time.unscaledTime;
        mouseArmed = !Input.GetButton("Fire1") && !Input.GetMouseButton(0);
    }

    void ArmMouseIfNeeded()
    {
        if (mouseArmed)
            return;
        if (Time.unscaledTime > openedAt + 0.12f && Input.GetMouseButtonDown(0))
            mouseArmed = true;
    }

    bool CanClick()
    {
        return mouseArmed && Time.unscaledTime > openedAt + 0.12f;
    }

    void HandleKeys()
    {
        int n = -1;
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) n = 0;
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) n = 1;
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) n = 2;
        else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) n = 3;

        if (n < 0)
            return;

        if (fusionPanel != null && fusionPanel.activeSelf)
        {
            WeaponDatabase db = Database;
            if (db != null)
            {
                string baseId = UpgradeManager.instance != null ? UpgradeManager.instance.CurrentGunId : null;
                var options = db.OptionsFor(baseId);
                if (n < options.Count)
                    PickFusionDirect(options[n].id);
            }
        }
        else if (firstPanel != null && firstPanel.activeSelf)
        {
            PickFirstDirect(n);
        }
    }


    public static void EnsureExists()
    {
        if (instance != null)
            return;
        var go = new GameObject("GunSelectUI");
        instance = go.AddComponent<GunSelectUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        TryBuild();
    }

    void Update()
    {
        if (!built)
            TryBuild();

        if (root == null || !root.activeSelf)
            return;

        ArmMouseIfNeeded();
        HandleKeys();
    }

    void TryBuild()
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return;

        // 【M4 修复】武器数据表可能还没就绪：
        //   MaterialWallet.Awake() 会创建本 UI，而它比同一物体上的 GunManager.Awake() 更早执行
        //   → 此刻 GunManager.instance 还是 null → Database == null。
        // 绝不能在这一刻把 built 置真：否则开局面板一张卡都没有 → 玩家选不了枪 →
        // ShowFirst() 已经把 Time.timeScale 设成 0 → 整个游戏卡死。
        // （2026-10-04 实测踩到：画面彻底不动）
        // 什么都不做，等 Update() 下一帧再试。
        if (Database == null)
            return;

        uiFont = LoadChineseFont();
        whiteSprite = MakeWhiteSprite();
        Build(canvas.transform);
        built = true;
        if (root != null)
            root.SetActive(false);
    }

    void Build(Transform canvas)
    {
        root = CreateUI("GunSelectRoot", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var nested = root.AddComponent<Canvas>();
        nested.overrideSorting = true;
        nested.sortingOrder = 320;
        root.AddComponent<GraphicRaycaster>();

        var dim = root.AddComponent<Image>();
        dim.sprite = whiteSprite;
        dim.color = new Color(0.05f, 0.05f, 0.06f, 0.82f);
        dim.raycastTarget = true;

        firstPanel = CreateUI("FirstSelect", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        fusionPanel = CreateUI("FusionSelect", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var title = CreateLabel(firstPanel.transform, "Title", "选择初始枪械", 42, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(900f, 50f));

        var hint = CreateLabel(firstPanel.transform, "Hint", "材料达到 50 时可与另一把枪合成", 22, FontStyle.Normal,
            new Color(0.78f, 0.76f, 0.7f), TextAnchor.MiddleCenter);
        SetRect(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(1000f, 32f));

        // 【P2-B · M4】开局四选一完全由数据表决定（starterWeapons 的顺序 = 从左到右）
        var starters = Database != null ? Database.starterWeapons : null;
        if (starters != null)
        {
            float step = 410f;
            float left = -((starters.Count - 1) * step) * 0.5f;
            for (int i = 0; i < starters.Count; i++)
            {
                WeaponDefinition d = starters[i];
                if (d == null)
                    continue;
                int idx = i;
                CreateGunCard(firstPanel.transform, new Vector2(left + step * idx, 20f),
                    d.displayName, d.description, d.cardColor, () => PickFirst(idx));
            }
            Debug.Log("[GunSelectUI] 开局卡片 " + starters.Count + " 张（数据表已就绪）");
        }
        else
        {
            Debug.LogError("[GunSelectUI] 数据表里没有 starterWeapons → 开局会没有可选的枪");
        }

        var fTitle = CreateLabel(fusionPanel.transform, "FTitle", "合成第二把枪", 42, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(fTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(900f, 50f));

        var fHint = CreateLabel(fusionPanel.transform, "FHint", "消耗 35 材料，与当前枪械合成", 22, FontStyle.Normal,
            new Color(0.78f, 0.76f, 0.7f), TextAnchor.MiddleCenter);
        SetRect(fHint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(1000f, 32f));

        fusionRow = CreateUI("FusionRow", fusionPanel.transform, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f),
            Vector2.zero, new Vector2(1200f, 420f)).transform;

        fusionPanel.SetActive(false);
    }

    public void ShowFirst()
    {
        if (!built)
            TryBuild();

        // 【M4 修复】面板没建起来时绝不锁 timeScale —— 那会把游戏卡死。
        if (!built || root == null)
        {
            Debug.LogError("[GunSelectUI] 开局面板没能建起来（武器数据表未就绪？）→ 不锁 timeScale，避免卡死");
            return;
        }

        if (UpgradeManager.instance != null)
        {
            if (UpgradeManager.instance.chooseGunPanel != null)
                UpgradeManager.instance.chooseGunPanel.SetActive(false);
            if (UpgradeManager.instance.secondSelectPanel != null)
                UpgradeManager.instance.secondSelectPanel.SetActive(false);
        }

        root.SetActive(true);
        firstPanel.SetActive(true);
        fusionPanel.SetActive(false);
        Time.timeScale = 0f;
        ArmPanel();
    }

    public void ShowFusion()
    {
        if (!built)
            TryBuild();
        if (!built || root == null)
            return;

        RebuildFusion();
        root.SetActive(true);
        firstPanel.SetActive(false);
        fusionPanel.SetActive(true);
        Time.timeScale = 0f;
        ArmPanel();
    }

    public void Hide()
    {
        if (root != null)
            root.SetActive(false);
    }

    void PickFirst(int id)
    {
        if (!CanClick())
            return;
        PickFirstDirect(id);
    }

    void PickFirstDirect(int id)
    {
        if (UpgradeManager.instance != null)
            UpgradeManager.instance.ChooseGun(id);
        Hide();
    }

    void PickFusion(string code)
    {
        if (!CanClick())
            return;
        PickFusionDirect(code);
    }

    void PickFusionDirect(string code)
    {
        if (UpgradeManager.instance != null)
            UpgradeManager.instance.SecondSelect(code);
        Hide();
    }

    void RebuildFusion()
    {
        for (int i = fusionRow.childCount - 1; i >= 0; i--)
            Destroy(fusionRow.GetChild(i).gameObject);

        // 【P2-B · M4】选项 = 当前枪在融合表里能配出的结果，卡片文案也从表里来
        WeaponDatabase db = Database;
        if (db == null)
            return;

        string baseId = UpgradeManager.instance != null ? UpgradeManager.instance.CurrentGunId : null;
        var defs = db.OptionsFor(baseId);
        float step = 430f;
        float left = -((defs.Count - 1) * step) * 0.5f;
        for (int i = 0; i < defs.Count; i++)
        {
            WeaponDefinition d = defs[i];
            if (d == null)
                continue;
            CreateGunCard(fusionRow, new Vector2(left + step * i, 0f),
                d.displayName, d.description, d.cardColor, () => PickFusion(d.id));
        }
    }

    // 【P2-B · M4】原 FusionOptions() 硬编码表已删除
    //   —— 融合选项现在来自 WeaponDatabase.OptionsFor(当前枪 id)，文案/颜色也从表里取。

    void CreateGunCard(Transform parent, Vector2 pos, string title, string desc, Color color, UnityEngine.Events.UnityAction onClick)
    {
        var card = CreateUI(title, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(260f, 340f));
        var img = card.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = new Color(0.13f, 0.13f, 0.15f, 0.98f);

        var outline = card.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(3f, -3f);

        var btn = card.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.highlightedColor = new Color(0.92f, 0.9f, 0.86f, 1f);
        colors.pressedColor = new Color(0.75f, 0.72f, 0.68f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);

        var bar = CreateUI("Bar", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(220f, 8f));
        var barImg = bar.AddComponent<Image>();
        barImg.sprite = whiteSprite;
        barImg.color = color;
        barImg.raycastTarget = false;

        var t = CreateLabel(card.transform, "T", title, 28, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(260f, 50f));

        var d = CreateLabel(card.transform, "D", desc, 20, FontStyle.Normal, new Color(0.88f, 0.86f, 0.8f), TextAnchor.UpperCenter);
        SetRect(d.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(250f, 180f));
        d.horizontalOverflow = HorizontalWrapMode.Wrap;
        d.verticalOverflow = VerticalWrapMode.Overflow;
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
}
