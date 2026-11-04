using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu instance;
    public static bool isOpen;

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

        if (PressedEsc())
            HandleEsc();

        if (hotkeyBtn != null)
            hotkeyBtn.SetActive(!isOpen && CanPause());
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
        dim.color = new Color(0f, 0f, 0f, 0.72f);
        dim.raycastTarget = true;

        var card = CreateUI("PauseCard", panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(560f, 660f));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = whiteSprite;
        cardImg.color = new Color(0.14f, 0.14f, 0.16f, 0.98f);

        var outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.42f, 0.12f, 0.7f);
        outline.effectDistance = new Vector2(2f, -2f);

        var title = CreateLabel(card.transform, "Title", "暂停", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -48f), new Vector2(400f, 50f));

        var volLabel = CreateLabel(card.transform, "VolumeLabel", "音量", 24, FontStyle.Normal,
            new Color(0.9f, 0.9f, 0.9f), TextAnchor.MiddleLeft);
        SetRect(volLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(130f, -118f), new Vector2(120f, 36f));

        volumeValueText = CreateLabel(card.transform, "VolumeValue", "100%", 24, FontStyle.Bold,
            new Color(0.95f, 0.72f, 0.35f), TextAnchor.MiddleRight);
        SetRect(volumeValueText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-60f, -118f), new Vector2(100f, 36f));

        volumeSlider = CreateVolumeSlider(card.transform);
        RefreshVolumeLabel(GameAudio.Volume);

        CreateMenuButton(card.transform, "继续", new Vector2(0f, 392f),
            new Color(0.72f, 0.28f, 0.08f, 0.95f), Resume);
        // 【P2-C3】入口（D10）：暂停菜单里给一个完整图鉴
        // 【B 包】融合图鉴已挪出暂停菜单（出口：封面「图鉴」+ 死亡结算屏链接）
        //   腾出的位置让剩下 4 项均匀排开：392 / 314 / 236 / 158
        CreateMenuButton(card.transform, "重新开始", new Vector2(0f, 314f),
            new Color(0.28f, 0.28f, 0.3f, 0.95f), Restart);
        // 【v0.2dg】改键入口：插在中间，下面两项下移一格保持 78 间距
        CreateMenuButton(card.transform, "按键设置", new Vector2(0f, 236f),
            new Color(0.24f, 0.30f, 0.34f, 0.95f), KeyBindUI.Show);
        CreateMenuButton(card.transform, "返回初始界面", new Vector2(0f, 158f),
            new Color(0.22f, 0.22f, 0.24f, 0.95f), ReturnToCover);
        CreateMenuButton(card.transform, "退出游戏", new Vector2(0f, 80f),
            new Color(0.34f, 0.16f, 0.16f, 0.95f), QuitGame);

        hotkeyBtn = CreateHotkeyButton();
        hotkeyBtn.SetActive(false);
    }

    GameObject CreateHotkeyButton()
    {
        // 【P2-C5】pivot 也贴右上角：不管画布多宽多窄，按钮整体都留在屏内
        var go = CreateUI("PauseHotkey", transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-16f, -16f), new Vector2(150f, 48f));
        go.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = new Color(0.12f, 0.12f, 0.14f, 0.85f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() =>
        {
            if (CanPause())
                Pause();
        });

        var text = CreateLabel(go.transform, "Text", "暂停 Esc", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        return go;
    }

    Slider CreateVolumeSlider(Transform parent)
    {
        var root = CreateUI("VolumeSlider", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -168f), new Vector2(440f, 28f));

        var bg = CreateUI("Background", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(bg.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        var bgImg = bg.AddComponent<Image>();
        bgImg.sprite = whiteSprite;
        bgImg.color = new Color(0.08f, 0.08f, 0.09f, 1f);

        var fillArea = CreateUI("Fill Area", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(fillArea.GetComponent<RectTransform>(), 8f, 8f, 6f, 6f);
        var fill = CreateUI("Fill", fillArea.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(fill.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        var fillImg = fill.AddComponent<Image>();
        fillImg.sprite = whiteSprite;
        fillImg.color = new Color(0.85f, 0.42f, 0.12f, 1f);

        var handleArea = CreateUI("Handle Slide Area", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(handleArea.GetComponent<RectTransform>(), 8f, 8f, 0f, 0f);
        var handle = CreateUI("Handle", handleArea.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(22f, 36f));
        var handleImg = handle.AddComponent<Image>();
        handleImg.sprite = whiteSprite;
        handleImg.color = new Color(0.96f, 0.9f, 0.82f, 1f);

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

    /// <summary>【P2.5-77】退出游戏：编辑器里停播放，打包后 Application.Quit。</summary>
    void QuitGame()
    {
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

    Button CreateMenuButton(Transform parent, string label, Vector2 anchored, Color color, UnityEngine.Events.UnityAction onClick)
    {
        var go = CreateUI(label, parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            anchored, new Vector2(360f, 64f));
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.95f, 0.72f, 0.28f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.9f, 0.85f, 1f);
        colors.pressedColor = new Color(0.7f, 0.68f, 0.64f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(UiSfx.Click);   // 【P2.5-80】UI 点击音

        var text = CreateLabel(go.transform, "Text", label, 28, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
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
        if (instance == this)
        {
            instance = null;
            isOpen = false;
        }
    }
}
