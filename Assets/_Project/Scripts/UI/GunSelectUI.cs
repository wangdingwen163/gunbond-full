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

    /// <summary>【P2-B3】是否走数据表（GunManager 开关开着 + 已加载到表）。</summary>
    static bool DataDriven
    {
        get
        {
            GunManager gm = GunManager.instance;
            return gm != null && gm.UseDataDriven && gm.Database != null;
        }
    }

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
            int gun = UpgradeManager.instance != null ? UpgradeManager.instance.selectedGun : 0;
            var options = FusionOptions(gun);
            if (n < options.Length)
                PickFusionDirect(options[n].code);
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

        if (DataDriven)
        {
            // 【P2-B3】开局四选一也由数据表决定（starterWeapons 的顺序 = 从左到右）
            var starters = Database.starterWeapons;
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
        }
        else
        {
            CreateGunCard(firstPanel.transform, new Vector2(-620f, 20f), "榴弹发射器",
                "命中爆炸，范围伤害", new Color(0.72f, 0.42f, 0.12f, 0.95f), () => PickFirst(0));
            CreateGunCard(firstPanel.transform, new Vector2(-210f, 20f), "狙击枪",
                "穿透射击，远程点杀", new Color(0.22f, 0.42f, 0.62f, 0.95f), () => PickFirst(1));
            CreateGunCard(firstPanel.transform, new Vector2(210f, 20f), "突击步枪",
                "连射稳定，续航输出", new Color(0.28f, 0.55f, 0.32f, 0.95f), () => PickFirst(2));
            CreateGunCard(firstPanel.transform, new Vector2(620f, 20f), "火焰喷射器",
                "按住喷火，近距持续伤害\n射程可调", new Color(0.78f, 0.22f, 0.08f, 0.95f), () => PickFirst(3));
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
        if (root == null)
            return;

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
        if (root == null)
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

        // 【P2-B3】数据路径：选项 = 当前枪在融合表里能配出的结果，卡片文案也从表里来
        if (DataDriven)
        {
            string baseId = UpgradeManager.instance != null ? UpgradeManager.instance.CurrentGunId : null;
            var defs = Database.OptionsFor(baseId);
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
            return;
        }

        int gun = UpgradeManager.instance != null ? UpgradeManager.instance.selectedGun : 0;
        var options = FusionOptions(gun);
        float spacing = 430f;
        float startX = -((options.Length - 1) * spacing) * 0.5f;
        for (int i = 0; i < options.Length; i++)
        {
            var o = options[i];
            int idx = i;
            CreateGunCard(fusionRow, new Vector2(startX + spacing * idx, 0f), o.title, o.desc, o.color, () => PickFusion(o.code));
        }
    }

    struct FusionOpt
    {
        public string code;
        public string title;
        public string desc;
        public Color color;
    }

    static FusionOpt[] FusionOptions(int selected)
    {
        var ls = new FusionOpt
        {
            code = "LS",
            title = "狙击榴弹",
            desc = "指向准心的爆炸激光",
            color = new Color(0.55f, 0.35f, 0.18f, 0.95f)
        };
        var la = new FusionOpt
        {
            code = "LA",
            title = "突击榴弹",
            desc = "连射命中爆炸",
            color = new Color(0.5f, 0.45f, 0.18f, 0.95f)
        };
        var asg = new FusionOpt
        {
            code = "AS",
            title = "狙突击",
            desc = "穿透连射",
            color = new Color(0.25f, 0.48f, 0.5f, 0.95f)
        };
        var af = new FusionOpt
        {
            code = "AF",
            title = "火焰机枪",
            desc = "无喷火，击中点燃\n每秒 3 伤 · 伤害 7\n间隔 0.2 · 耗材 0.2",
            color = new Color(0.72f, 0.22f, 0.1f, 0.95f)
        };
        var sf = new FusionOpt
        {
            code = "SF",
            title = "火焰狙击枪",
            desc = "命中 12 伤，留下 2.5 秒火墙\n火墙每秒 3 伤 · 间隔 0.25\n耗材 0.8",
            color = new Color(0.78f, 0.28f, 0.08f, 0.95f)
        };
        var lf = new FusionOpt
        {
            code = "LF",
            title = "喷火榴弹",
            desc = "喷火伤害 2.5，烧死爆炸\n半径 3 · 爆炸伤 7\n间隔 0.1 · 耗材 0.15",
            color = new Color(0.7f, 0.18f, 0.08f, 0.95f)
        };

        switch (selected)
        {
            case 0:
                return new[] { ls, la, lf };
            case 1:
                return new[] { ls, asg, sf };
            case 2:
                return new[] { la, asg, af };
            case 3:
                return new[] { af, sf, lf };
            default:
                return new[] { ls, la, asg };
        }
    }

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
