using UnityEngine;
using UnityEngine.UI;

/// <summary>【v0.2ea】首领登场字（方案 ①：碑式）。
///
/// 结构：BOSS 小标 11px（字距 4）→ 2px 红细线 → 40px 名字（字距 8）→ 2px 红细线 → 13px 副行
/// 时机：进首领阶段时播 2.2s，淡入 0.25s / 淡出 0.45s，同时整体 0.96 → 1 轻微放大。
/// 血条在这段播报期间保持隐藏，播完再出现，避免“名字和血条同时挤在一起”。
/// </summary>
public class BossIntroUI : MonoBehaviour
{
    public static BossIntroUI instance;

    GameObject root;
    CanvasGroup group;
    SpacedText tagText, nameText, subText;
    Image hairA, hairB;
    float shownAt, hold;
    bool pending;          // 等选枪界面关掉再播（GB_BOSSSKIP 时会被遮罩吞掉）
    float pendingQuiet;    // 界面关闭后累计的安静时长
    string pendingName, pendingSub;
    const float FadeIn = 0.25f;
    const float FadeOut = 0.45f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; }

    public static void EnsureExists()
    {
        if (instance != null) return;
        var go = new GameObject("BossIntroUI");
        instance = go.AddComponent<BossIntroUI>();
    }

    public static void Show(string bossName, string subtitle)
    {
        EnsureExists();
        if (instance != null) instance.Present(bossName, subtitle);
    }

    void Present(string n, string sub)
    {
        if (root == null) Build();
        if (root == null) return;

        // 【v0.2ef】一律先排队：StartBoss 可能早于选枪界面打开，
        //   立刻播会被遮罩吞掉（鼎文实测：登场字出现在开局画面上）
        pending = true;
        pendingName = n;
        pendingSub = sub;
        pendingQuiet = 0f;
        Debug.Log("[首领登场] 排队，等界面关闭并稳定后播放");
    }

    void Begin(string n, string sub)
    {
        nameText.Set(string.IsNullOrEmpty(n) ? "骷髅巨像" : n);
        subText.Set(string.IsNullOrEmpty(sub) ? "三阶段 · 免疫控制" : sub);

        root.SetActive(true);
        group.alpha = 0f;
        root.transform.localScale = Vector3.one * 0.96f;
        shownAt = Time.unscaledTime;
        hold = 3.0f;
        Debug.Log("[首领登场] " + nameText.Text + " · 宽 " + Mathf.Ceil(nameText.Width));
    }

    void Build()
    {
        var canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 2560;   // 在层名横幅 2550 之上、提示条 2600 之下

        var sc = gameObject.GetComponent<CanvasScaler>();
        if (sc == null) sc = gameObject.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1600f, 900f);
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        sc.matchWidthOrHeight = 0.5f;

        group = gameObject.GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        root = new GameObject("BossIntroRoot", typeof(RectTransform));
        var rt = root.GetComponent<RectTransform>();
        rt.SetParent(transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        // 【v0.2ed】挪到血条所在位置（104 起），避开上方「首领战」条（占 30~90）
        rt.anchoredPosition = new Vector2(0f, -104f);
        rt.sizeDelta = new Vector2(1100f, 150f);

        tagText = MakeSpaced("Tag", 11, 4f, new Color(0.886f, 0.376f, 0.322f), FontStyle.Bold);
        tagText.rect.anchoredPosition = new Vector2(0f, -8f);
        tagText.Set("B O S S");

        hairA = MakeHair("HairA", -32f);
        hairB = MakeHair("HairB", -100f);

        nameText = MakeSpaced("Name", 40, 8f, new Color(0.933f, 0.910f, 0.839f), FontStyle.Bold, true, true);
        nameText.rect.anchoredPosition = new Vector2(0f, -66f);

        subText = MakeSpaced("Sub", 13, 2f, new Color(0.808f, 0.706f, 0.667f), FontStyle.Normal);
        subText.rect.anchoredPosition = new Vector2(0f, -116f);

        root.SetActive(false);
    }

    SpacedText MakeSpaced(string name, int size, float sp, Color c, FontStyle st, bool shadow = false, bool outline = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(root.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        var comp = go.AddComponent<SpacedText>();
        comp.font = CjkFont.Get();
        comp.Configure(size, sp, c, st, shadow, outline);
        return comp;
    }

    Image MakeHair(string name, float y)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(root.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(520f, 2f);
        var img = go.AddComponent<Image>();
        img.sprite = SlashBand.HairFade();
        img.color = new Color(0.839f, 0.275f, 0.227f, 0.85f);
        img.raycastTarget = false;
        return img;
    }

    void Update()
    {
        if (pending)
        {
            bool blocked = GunSelectUI.IsShowing || BuffRuntime.uiOpen || PauseMenu.isOpen
                           || ResultScreenUI.isOpen || CoverUI.IsShowing;
            if (blocked) { pendingQuiet = 0f; return; }
            pendingQuiet += Time.unscaledDeltaTime;
            if (pendingQuiet < 0.35f) return;

            pending = false;
            if (root == null) Build();
            Begin(pendingName, pendingSub);
            return;
        }

        if (root == null || !root.activeSelf) return;

        float e = Time.unscaledTime - shownAt;

        // 淡入 + 轻微放大
        if (e < FadeIn)
        {
            float k = e / FadeIn;
            group.alpha = k;
            root.transform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, k);
            return;
        }
        root.transform.localScale = Vector3.one;
        group.alpha = 1f;

        if (e < hold) return;

        float k2 = (e - hold) / FadeOut;
        if (k2 < 1f)
        {
            group.alpha = 1f - k2;
            return;
        }
        root.SetActive(false);
    }
}
