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
    public static bool IsOpen;

    /// <summary>无头自动选择：0=强化 1=补给 2=修补；-1 = 不自动。</summary>
    public static int autoPickOption = 2;

    public int hudSortingOrder = 150;

    const float AutoPickDelay = 2f;

    GameObject panel;
    bool built;
    Font font;
    Sprite white;
    Text titleText;
    Text subText;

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
            Debug.Log("[P3-11] 无头自动选关间休整 = " + autoPickOption);
            Pick(autoPickOption);
            return;
        }

        if (probePending && Time.unscaledTime >= probeAt)
        {
            probePending = false;
            ProbeClick();
        }

        if (Input.GetKeyDown(KeyCode.Alpha1)) Pick(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2)) Pick(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3)) Pick(2);
    }

    /// <summary>关清波后由 LevelDirector 调。no = 0 基。</summary>
    public void Open(int no, int total)
    {
        if (!built) Build();
        if (panel == null) return;

        if (titleText != null) titleText.text = "第 " + (no + 1) + " 关 · 完成";
        if (subText != null)
            subText.text = "休整：挑一样再上路　（" + (no + 1) + " / " + total + " 关）";

        // 【P3-12】修补选项动态文案：满血时明说「会折算成料」，避免死选项
        Transform rep = panel.transform.Find("Card/Opt2/N");
        if (rep != null)
        {
            Text rtx = rep.GetComponent<Text>();
            if (rtx != null)
            {
                PlayerHealth rph = Object.FindObjectOfType<PlayerHealth>();
                int rm = (LevelDirector.instance != null) ? LevelDirector.instance.repairToMaterial : 15;
                rtx.text = (rph == null || rph.starthealth >= rph.OverhealHpMax)
                    ? ("血量已满 → 折算 +" + rm + " 料") : "回一口血（可超血），保命";
            }
        }

        panel.SetActive(true);
        IsOpen = true;
        openedAt = Time.unscaledTime;
        autoPicked = false;
        BuffRuntime.uiOpen = true;
        UiSfx.Open();
        probePending = true;
        probeAt = Time.unscaledTime + 0.25f;   // 等布版落定再探
        Debug.Log("[P3-11] 关间休整打开：第 " + (no + 1) + " 关（autoPick=" + autoPickOption + "）");
    }

    public void Close()
    {
        if (panel != null) panel.SetActive(false);
        IsOpen = false;
        BuffRuntime.uiOpen = false;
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
        }
        catch (System.Exception e)
        {
            Debug.Log("[P3-11b] 探针异常：" + e.Message);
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
        crt.sizeDelta = new Vector2(860f, 580f);
        Image cardImg = card.AddComponent<Image>();
        cardImg.sprite = white;
        cardImg.color = new Color(0.10f, 0.10f, 0.12f, 0.96f);

        titleText = MakeLabel(card.transform, "Title", "第 1 关 · 完成", 44, FontStyle.Bold,
            new Color(1f, 0.88f, 0.5f), new Vector2(0f, -46f), new Vector2(800f, 56f));
        subText = MakeLabel(card.transform, "Sub", "", 22, FontStyle.Normal,
            new Color(0.85f, 0.83f, 0.80f), new Vector2(0f, -106f), new Vector2(800f, 32f));

        string[] labels = { "强化 · 三选一", "补给 · +20 料", "修补 · +25 血" };
        string[] notes = { "变强的同时，敌人也会跟着变强", "换成子弹（这关不强化）", "回一口血，保命" };
        Color[] cols = {
            new Color(0.32f, 0.42f, 0.62f, 1f),
            new Color(0.30f, 0.42f, 0.32f, 1f),
            new Color(0.48f, 0.34f, 0.30f, 1f)
        };

        for (int i = 0; i < 3; i++)
        {
            int captured = i;
            MakeButton(card.transform, "Opt" + i, labels[i], notes[i], cols[i],
                new Vector2(0f, -170f - i * 116f), new Vector2(760f, 96f),
                () => Pick(captured));
        }

        MakeLabel(card.transform, "Hint", "（按 1 / 2 / 3 也行）", 18, FontStyle.Normal,
            new Color(0.7f, 0.68f, 0.65f), new Vector2(0f, -520f), new Vector2(600f, 26f));

        panel.SetActive(false);
    }

    Button MakeButton(Transform parent, string name, string label, string note, Color color,
        Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = go.AddComponent<Image>();
        img.sprite = white;
        img.color = color;
        img.raycastTarget = true;

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.92f, 0.90f, 0.85f, 1f);
        cb.pressedColor = new Color(0.70f, 0.68f, 0.64f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(UiSfx.Click);

        MakeLabel(go.transform, "L", label, 30, FontStyle.Bold, new Color(1f, 0.97f, 0.92f),
            new Vector2(0f, -12f), new Vector2(size.x - 40f, 40f));
        MakeLabel(go.transform, "N", note, 18, FontStyle.Normal, new Color(0.92f, 0.90f, 0.86f),
            new Vector2(0f, -54f), new Vector2(size.x - 40f, 28f));

        return btn;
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
