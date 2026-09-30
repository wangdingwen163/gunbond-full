using System;
using UnityEngine;
using UnityEngine.UI;

public class BuffChoiceUI : MonoBehaviour
{
    public static BuffChoiceUI instance;

    GameObject panel;
    GameObject[] cards = new GameObject[3];
    Text[] playerTitles = new Text[3];
    Text[] playerDescs = new Text[3];
    Text[] enemyTexts = new Text[3];
    BuffOffer[] currentOffers;
    Font uiFont;
    Sprite whiteSprite;
    bool built;
    CanvasGroup inputGroup;
    float inputUnlockAt;

    public static void EnsureExists()
    {
        if (instance != null)
            return;

        var go = new GameObject("BuffChoiceUI");
        instance = go.AddComponent<BuffChoiceUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    void Update()
    {
        if (!built)
            TryBuild();

        if (!built || panel == null)
            return;

        if (panel.activeSelf)
        {
            UpdateInputGate();
            HandleKeys();
            return;
        }

        if (BuffRuntime.pendingOffers <= 0)
            return;

        if (OtherMenuOpen())
            return;

        var player = FindObjectOfType<playerh>();
        if (player != null && player.ispd)
            return;

        ShowOffers();
    }

    bool OtherMenuOpen()
    {
        if (CoverUI.IsShowing || PauseMenu.isOpen || GunSelectUI.IsShowing)
            return true;

        if (UpgradeManager.instance == null)
            return false;

        if (UpgradeManager.instance.chooseGunPanel != null &&
            UpgradeManager.instance.chooseGunPanel.activeInHierarchy)
            return true;

        if (UpgradeManager.instance.secondSelectPanel != null &&
            UpgradeManager.instance.secondSelectPanel.activeInHierarchy)
            return true;

        return false;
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
    }

    Font LoadChineseFont()
    {
        string[] preferred =
        {
            "Microsoft YaHei",
            "微软雅黑",
            "Microsoft YaHei UI",
            "SimHei",
            "Noto Sans CJK SC"
        };

        var installed = Font.GetOSInstalledFontNames();
        for (int i = 0; i < preferred.Length; i++)
        {
            for (int j = 0; j < installed.Length; j++)
            {
                if (string.Equals(installed[j], preferred[i], StringComparison.OrdinalIgnoreCase))
                    return Font.CreateDynamicFontFromOSFont(preferred[i], 24);
            }
        }

        Text[] texts = FindObjectsOfType<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].font != null &&
                texts[i].font.name.IndexOf("MSYH", StringComparison.OrdinalIgnoreCase) >= 0)
                return texts[i].font;
        }

        Font res = Resources.Load<Font>("Fonts & Materials/MSYH");
        if (res != null)
            return res;

        return Resources.GetBuiltinResource<Font>("Arial.ttf");
    }

    static Sprite MakeWhiteSprite()
    {
        var tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    void Build(Transform canvas)
    {
        panel = CreateUI("BuffChoicePanel", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var overlay = panel.AddComponent<Image>();
        overlay.sprite = whiteSprite;
        overlay.color = new Color(0f, 0f, 0f, 0.72f);
        overlay.raycastTarget = true;

        var nestedCanvas = panel.AddComponent<Canvas>();
        nestedCanvas.overrideSorting = true;
        nestedCanvas.sortingOrder = 200;
        panel.AddComponent<GraphicRaycaster>();
        inputGroup = panel.AddComponent<CanvasGroup>();

        var title = CreateLabel(panel.transform, "Title", "选择一项增益", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(900f, 56f));

        var hint = CreateLabel(panel.transform, "Hint", "玩家增益会永久保留，同时会强化一种敌人", 20, FontStyle.Normal, new Color(0.85f, 0.85f, 0.85f), TextAnchor.MiddleCenter);
        SetRect(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1000f, 36f));

        float[] xs = { -430f, 0f, 430f };
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            cards[i] = CreateCard(panel.transform, xs[i], out playerTitles[i], out playerDescs[i], out enemyTexts[i]);
            var btn = cards[i].GetComponent<Button>();
            btn.onClick.AddListener(() => Choose(index));
        }

        var skip = CreateButton(panel.transform, "跳过", new Vector2(0f, 70f), new Vector2(280f, 64f), new Color(0.25f, 0.25f, 0.28f, 0.95f));
        skip.onClick.AddListener(Skip);

        panel.SetActive(false);
    }

    GameObject CreateCard(Transform parent, float x, out Text pTitle, out Text pDesc, out Text enemyText)
    {
        var card = CreateUI("BuffCard", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 10f), new Vector2(380f, 500f));
        var img = card.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = new Color(0.12f, 0.14f, 0.18f, 0.96f);

        var btn = card.AddComponent<Button>();
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.97f, 1f, 1f);
        colors.pressedColor = new Color(0.75f, 0.85f, 0.95f, 1f);
        colors.selectedColor = Color.white;
        btn.colors = colors;
        btn.targetGraphic = img;

        var outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.75f, 1f, 0.7f);
        outline.effectDistance = new Vector2(3f, -3f);

        var layout = card.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 22, 22);
        layout.spacing = 10;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        pTitle = CreateLabel(card.transform, "PTitle", "玩家增益", 26, FontStyle.Bold, new Color(0.45f, 0.95f, 0.7f), TextAnchor.MiddleCenter);
        AddLayout(pTitle.gameObject, 40);

        pDesc = CreateLabel(card.transform, "PDesc", "", 20, FontStyle.Normal, Color.white, TextAnchor.UpperCenter);
        AddLayout(pDesc.gameObject, 90);

        var line = CreateUI("Line", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 3f));
        var lineImg = line.AddComponent<Image>();
        lineImg.sprite = whiteSprite;
        lineImg.color = new Color(1f, 1f, 1f, 0.22f);
        lineImg.raycastTarget = false;
        AddLayout(line, 4);

        var enemyTag = CreateLabel(card.transform, "EnemyTag", "敌人副作用", 18, FontStyle.Bold, new Color(1f, 0.55f, 0.4f), TextAnchor.MiddleCenter);
        AddLayout(enemyTag.gameObject, 28);

        enemyText = CreateLabel(card.transform, "EDesc", "", 20, FontStyle.Normal, new Color(1f, 0.82f, 0.78f), TextAnchor.UpperCenter);
        AddLayout(enemyText.gameObject, 220);

        return card;
    }

    static void AddLayout(GameObject go, float height)
    {
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleHeight = 0;
    }

    Button CreateButton(Transform parent, string label, Vector2 anchored, Vector2 size, Color color)
    {
        var go = CreateUI("SkipButton", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), anchored, size);
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.highlightedColor = new Color(0.45f, 0.45f, 0.5f, 1f);
        colors.pressedColor = new Color(0.2f, 0.2f, 0.22f, 1f);
        btn.colors = colors;

        var text = CreateLabel(go.transform, "Text", label, 28, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;

        return btn;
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
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    void ShowOffers()
    {
        currentOffers = BuffRuntime.RollThreeOffers();
        for (int i = 0; i < 3; i++)
        {
            if (currentOffers == null || i >= currentOffers.Length)
                continue;

            var o = currentOffers[i];
            playerTitles[i].text = o.playerTitle;
            playerDescs[i].text = o.playerDesc;
            enemyTexts[i].text = o.enemyTitle + "\n\n" + o.enemyDesc;
        }

        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
        BuffRuntime.uiOpen = true;
        Time.timeScale = 0f;
        LockInput();
    }

    // 面板弹出的那一瞬间，玩家往往正按着 Fire1（鼠标左键）
    // 如果不管，抬手/下一次点击会直接点中光标下的卡片 -> 误触。
    void LockInput()
    {
        inputUnlockAt = Time.unscaledTime + 0.25f;
        if (inputGroup != null)
        {
            inputGroup.interactable = false;
            inputGroup.blocksRaycasts = false;
        }
    }

    void UpdateInputGate()
    {
        if (inputGroup == null)
            return;

        bool locked = Time.unscaledTime < inputUnlockAt
                      || Input.GetButton("Fire1")
                      || Input.GetMouseButton(0);

        inputGroup.interactable = !locked;
        inputGroup.blocksRaycasts = !locked;
    }

    void HandleKeys()
    {
        if (Time.unscaledTime < inputUnlockAt)
            return;

        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            Choose(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            Choose(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            Choose(2);
        else if (Input.GetKeyDown(KeyCode.Space))
            Skip();
    }

    void Choose(int index)
    {
        if (currentOffers == null || index < 0 || index >= currentOffers.Length)
            return;

        BuffRuntime.ApplyOffer(currentOffers[index]);
        Close();
    }

    void Skip()
    {
        Close();
    }

    public void HideImmediate()
    {
        if (panel != null)
            panel.SetActive(false);
        BuffRuntime.uiOpen = false;
        currentOffers = null;
    }

    void Close()
    {
        if (BuffRuntime.pendingOffers > 0)
            BuffRuntime.pendingOffers--;

        if (panel != null)
            panel.SetActive(false);

        BuffRuntime.uiOpen = false;
        currentOffers = null;

        if (BuffRuntime.pendingOffers <= 0)
            Time.timeScale = 1f;
        else
            ShowOffers();
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}
