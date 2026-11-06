using UnityEngine;
using UnityEngine.UI;

/// <summary>【v0.2e P0-c】教学切片 —— 不切场景，就在第 1 关里做 4 步。
///
/// 【为什么要这个】试玩 6 人里 **5/5 都走了 `skip_from_cover`**（封面点「开始」直接跳过
///   那张静态教程页），而其中 3 人「完全没玩过游戏，不知道要移动」。结果他们站在原地
///   被兔子咬死，日志里表现为一串 10 秒 0 杀的短局。妮妮问卷 Q7 原话：
///   「不知道下一步做什么」。
///
/// 【为什么不是视频】视频无法验证「他学会了没有」，而 G2 第三闸门要的正是这个。
///   切片每完成一步都往日志写 `[RUN] tut step=N`，下一轮直接能回答「卡在第几步」。
///
/// 【流程】前 3 步（移动 / 转向 / 开火）在导演 Idle 期间完成，敌人不刷；
///   第 3 步做完才放行 `LevelDirector.CanStartRun()`，第 4 步（打死 3 只）在第一波里完成。
///   全程不给伤害来源，玩家不会被教学里的怪打死。
///
/// 【跳过】保留按钮，但要二次确认 —— 硬核玩家不会被烦到，完全不懂的人也不会误跳。
/// </summary>
[DisallowMultipleComponent]
public class TutorialSlice : MonoBehaviour
{
    public static TutorialSlice instance;

    const string PrefKey = "gb_tut_v1";
    const string EnvForce = "GB_H_TUT";
    const string EnvReset = "GB_H_TUTRESET";

    /// <summary>前 3 步是否已完成 —— LevelDirector.CanStartRun() 直接读它。</summary>
    public static bool GateOpen { get; private set; }

    // ---- 探针用只读口 ----
    public static int StepsDone;
    public static string CurrentStep { get { return instance == null ? "null" : instance.st.ToString(); } }
    public static bool IsDone { get { return instance != null && instance.st == TutorialSlice.St.Done; } }
    public static bool UiBuilt { get { return instance != null && instance.uiReady; } }

    enum St { Off, Move, Turn, Shoot, Kill, Done }

    St st = St.Off;
    bool forced;          // GB_H_TUT=1：无视 PlayerPrefs，强制跑一遍
    bool uiReady;

    // 进度基线
    Vector3 lastPos;
    float lastYaw;
    float dist;
    float yawSum;
    int shots0;
    int kills0;

    GameObject rootGO, cardGO, confirmGO;
    RectTransform cardRT, confirmRT;
    Text mainText, subText;
    GameObject keycapRow;
    RectTransform skipRT, confirmSkipRT, confirmBackRT;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; GateOpen = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { Ensure(); }

    public static void Ensure()
    {
        if (instance != null) return;
        var go = new GameObject("TutorialSlice");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TutorialSlice>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;

        forced = System.Environment.GetEnvironmentVariable(EnvForce) == "1";
        if (System.Environment.GetEnvironmentVariable(EnvReset) == "1")
        {
            PlayerPrefs.DeleteKey(PrefKey);
            PlayerPrefs.Save();
            Debug.Log("[TUT] PlayerPrefs 已清空（GB_H_TUTRESET=1）");
        }

        // 【重要】旧探针兼容：任何 GB_H_xxx=1 的存在都视为「探针模式」，直接放行。
        //   否则教学切片会把所有历史探针卡在 Phase.Idle，整批回归失效。
        if (!forced)
        {
            bool anyProbe = false;
            foreach (System.Collections.DictionaryEntry kv in System.Environment.GetEnvironmentVariables())
            {
                string k = kv.Key as string;
                if (k != null && k.StartsWith("GB_H_") && (kv.Value as string) == "1") { anyProbe = true; break; }
            }
            if (anyProbe)
            {
                GateOpen = true;
                st = St.Done;
                Debug.Log("[TUT] 检测到 GB_H_* 探针环境变量 -> 跳过教学；要测教学请用 GB_H_TUT=1");
                return;
            }
        }

        if (!forced && PlayerPrefs.GetInt(PrefKey, 0) == 1)
        {
            GateOpen = true;
            st = St.Done;      // 老玩家：直接放行，不建 UI
            return;
        }

        st = St.Move;
        Debug.Log("[RUN] tut start");
    }

    // ============================================================
    // 主循环
    // ============================================================
    void Update()
    {
        if (st == St.Off || st == St.Done) return;

        bool playable = GameManager.State == GameState.Playing
                        && !CoverUI.IsShowing && !GunSelectUI.IsShowing
                        && !PauseMenu.isOpen && !BuffRuntime.uiOpen
                        && !ResultScreenUI.isOpen;

        if (st == St.Kill && ResultScreenUI.isOpen) { HideAll(); return; }

        if (!uiReady) { if (playable) BuildUI(); else return; }
        rootGO.SetActive(playable);
        if (!playable) return;

        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null) TickProgress(pl);
        TickClicks();
        RefreshText();
    }

    void TickProgress(GameObject pl)
    {
        Vector3 p = pl.transform.position;
        float yaw = pl.transform.eulerAngles.y;

        if (st == St.Move || st == St.Turn)
        {
            Vector3 d = p - lastPos; d.y = 0f;
            dist += d.magnitude;
        }
        if (st == St.Turn)
            yawSum += Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw));

        lastPos = p;
        lastYaw = yaw;

        switch (st)
        {
            case St.Move:
                if (dist >= 3f) Advance(1, "tut step=1 dist=" + dist.ToString("F1"));
                break;
            case St.Turn:
                if (yawSum >= 90f) Advance(2, "tut step=2 yaw=" + yawSum.ToString("F0"));
                break;
            case St.Shoot:
                if (WeaponRuntime.ShotsFired - shots0 >= 5)
                    Advance(3, "tut step=3 shots=" + (WeaponRuntime.ShotsFired - shots0));
                break;
            case St.Kill:
                if (ScoreBoard.scroes / 10 < kills0) kills0 = ScoreBoard.scroes / 10;   // 分数被重置时重新立底
                int k = ScoreBoard.scroes / 10 - kills0;
                if (k >= 3) Advance(4, "tut step=4 kills=" + k);
                break;
        }
    }

    void Advance(int step, string log)
    {
        Debug.Log("[RUN] " + log);
        StepsDone = step;
        if (step == 1) { st = St.Turn; ResetTurnBaseline(); }
        else if (step == 2) { st = St.Shoot; shots0 = WeaponRuntime.ShotsFired; }
        else if (step == 3)
        {
            // 第 3 步完成 -> 放行导演，进入第一波，开始等 3 个击杀
            GateOpen = true;
            kills0 = ScoreBoard.scroes / 10;
            st = St.Kill;
            Debug.Log("[RUN] tut gate open -> 放行第 1 关");
        }
        else Finish("done");
    }

    void ResetTurnBaseline()
    {
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null) lastYaw = pl.transform.eulerAngles.y;
        yawSum = 0f;
    }

    void Finish(string reason)
    {
        Debug.Log("[RUN] tut done reason=" + reason);
        GateOpen = true;
        st = St.Done;
        StepsDone = 4;
        PlayerPrefs.SetInt(PrefKey, 1);
        PlayerPrefs.Save();
        HideAll();
    }

    void HideAll()
    {
        if (rootGO != null) rootGO.SetActive(false);
    }

    // ============================================================
    // 文案
    // ============================================================
    void RefreshText()
    {
        if (mainText == null) return;
        bool showKeycap = st == St.Move;
        if (keycapRow != null && keycapRow.activeSelf != showKeycap) keycapRow.SetActive(showKeycap);

        switch (st)
        {
            case St.Move:
                mainText.text = "用 WASD 走动一下";
                subText.text = "走 3 米就行（现在没有敌人）";
                break;
            case St.Turn:
                mainText.text = "移动鼠标 —— 准星跟着走，角色会转向";
                subText.text = "转够一个直角就行";
                break;
            case St.Shoot:
                mainText.text = "按鼠标左键 射击";
                subText.text = "打 5 发就好";
                break;
            case St.Kill:
                mainText.text = "打死 3 个突袭兵";
                int k = Mathf.Max(0, ScoreBoard.scroes / 10 - kills0);
                subText.text = "进度 " + Mathf.Min(3, k) + "/3　·　WASD 走位，别站着被咬";
                break;
        }
    }

    // ============================================================
    // 点击（不用 GraphicRaycaster，自己打点，避免挡 UI）
    // ============================================================
    void TickClicks()
    {
        if (!Input.GetMouseButtonDown(0)) return;
        Vector2 mp = Input.mousePosition;

        if (confirmGO != null && confirmGO.activeSelf)
        {
            if (Hit(confirmSkipRT, mp)) { Debug.Log("[RUN] tut skip confirm=1"); Finish("skip"); }
            else if (Hit(confirmBackRT, mp)) { confirmGO.SetActive(false); Debug.Log("[RUN] tut skip confirm=0"); }
            return;
        }
        if (skipRT != null && Hit(skipRT, mp) && cardGO != null && cardGO.activeSelf)
        {
            confirmGO.SetActive(true);
            return;
        }
    }

    static bool Hit(RectTransform rt, Vector2 screen)
    {
        if (rt == null) return false;
        var canvas = rt.GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(rt, screen, cam);
    }

    // ============================================================
    // UI
    // ============================================================
    void BuildUI()
    {
        uiReady = true;

        var canvasGO = new GameObject("TutCanvas", typeof(Canvas));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 800;
        // 不挂 GraphicRaycaster —— 点击靠 TickClicks 手打，绝不挡别的 UI
        // 挂 Scaler：卡片按 1600x900 设计，低分辨率/小窗不会溢出屏幕
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        rootGO = canvasGO;

        // ---- 主卡片（底部居中）----
        cardGO = NewRect("TutCard", canvasGO.transform);
        cardRT = cardGO.GetComponent<RectTransform>();
        cardRT.anchorMin = new Vector2(0.5f, 0f);
        cardRT.anchorMax = new Vector2(0.5f, 0f);
        cardRT.pivot = new Vector2(0.5f, 0f);
        cardRT.anchoredPosition = new Vector2(0f, 96f);
        cardRT.sizeDelta = new Vector2(980f, 190f);
        var bg = cardGO.AddComponent<Image>();
        bg.color = new Color(0.04f, 0.05f, 0.07f, 0.82f);
        bg.raycastTarget = false;

        mainText = NewText(cardGO.transform, "Main", 36, FontStyle.Bold,
                           new Vector2(0f, 0.50f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        mainText.rectTransform.offsetMin = new Vector2(24f, 4f);
        mainText.rectTransform.offsetMax = new Vector2(-24f, -4f);
        mainText.alignment = TextAnchor.MiddleCenter;
        mainText.color = new Color(1f, 0.96f, 0.86f, 1f);

        subText = NewText(cardGO.transform, "Sub", 22, FontStyle.Normal,
                          new Vector2(0f, 0.22f), new Vector2(1f, 0.50f), Vector2.zero, Vector2.zero);
        subText.rectTransform.offsetMin = new Vector2(24f, 2f);
        subText.rectTransform.offsetMax = new Vector2(-24f, -2f);
        subText.alignment = TextAnchor.MiddleCenter;
        subText.color = new Color(0.72f, 0.80f, 0.92f, 1f);

        BuildKeycaps(cardGO.transform);

        // ---- 跳过（卡片右上角，小字）----
        var skipGO = NewRect("TutSkip", cardGO.transform);
        skipRT = skipGO.GetComponent<RectTransform>();
        skipRT.anchorMin = skipRT.anchorMax = new Vector2(1f, 1f);
        skipRT.pivot = new Vector2(1f, 1f);
        skipRT.anchoredPosition = new Vector2(-10f, -6f);
        skipRT.sizeDelta = new Vector2(128f, 30f);
        var skipTxt = NewText(skipGO.transform, "T", 18, FontStyle.Normal,
                              Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        skipTxt.text = "跳过教学 ›";
        skipTxt.alignment = TextAnchor.MiddleCenter;
        skipTxt.color = new Color(0.62f, 0.68f, 0.78f, 0.9f);

        // ---- 二次确认 ----
        confirmGO = NewRect("TutConfirm", canvasGO.transform);
        confirmRT = confirmGO.GetComponent<RectTransform>();
        confirmRT.anchorMin = confirmRT.anchorMax = new Vector2(0.5f, 0.5f);
        confirmRT.pivot = new Vector2(0.5f, 0.5f);
        confirmRT.sizeDelta = new Vector2(760f, 300f);
        var cbg = confirmGO.AddComponent<Image>();
        cbg.color = new Color(0.04f, 0.05f, 0.07f, 0.94f);
        cbg.raycastTarget = false;

        var q = NewText(confirmGO.transform, "Q", 30, FontStyle.Bold,
                        new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0f, -14f), new Vector2(-60f, 0f));
        q.text = "确定跳过教学吗？";
        q.alignment = TextAnchor.MiddleCenter;
        q.color = new Color(1f, 0.96f, 0.86f, 1f);

        var q2 = NewText(confirmGO.transform, "Q2", 22, FontStyle.Normal,
                         new Vector2(0f, 0.5f), new Vector2(1f, 0.75f), new Vector2(0f, -8f), new Vector2(-60f, 0f));
        q2.text = "按 W 就能走，先试 10 秒？";
        q2.alignment = TextAnchor.MiddleCenter;
        q2.color = new Color(0.72f, 0.80f, 0.92f, 1f);

        confirmBackRT = NewButton(confirmGO.transform, "继续教学", new Vector2(-170f, -92f),
                                  new Color(0.72f, 0.28f, 0.08f, 0.95f));
        confirmSkipRT = NewButton(confirmGO.transform, "确定跳过", new Vector2(170f, -92f),
                                  new Color(0.28f, 0.28f, 0.32f, 0.95f));

        confirmGO.SetActive(false);
        RefreshText();

        // 进度基线：一建好 UI 就取当前值，否则第一帧会拿原点算出巨大位移
        var pl0 = GameObject.FindGameObjectWithTag("Player");
        if (pl0 != null)
        {
            lastPos = pl0.transform.position;
            lastYaw = pl0.transform.eulerAngles.y;
        }
        dist = 0f;
        yawSum = 0f;
        shots0 = WeaponRuntime.ShotsFired;
    }

    void BuildKeycaps(Transform parent)
    {
        keycapRow = NewRect("Keys", parent);
        var rt = keycapRow.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 6f);
        rt.sizeDelta = new Vector2(360f, 34f);

        string[] keys = { "W", "A", "S", "D" };
        for (int i = 0; i < keys.Length; i++)
        {
            var k = NewRect("K" + keys[i], keycapRow.transform);
            var krt = k.GetComponent<RectTransform>();
            krt.anchorMin = krt.anchorMax = new Vector2(0.5f, 0.5f);
            krt.pivot = new Vector2(0.5f, 0.5f);
            float x = (i - 1.5f) * 66f;
            // W 在上面一排，A S D 在下面 —— 但卡片只有 38px 高，改成同一排、W 抬高一点
            krt.anchoredPosition = new Vector2(x, keys[i] == "W" ? 6f : -6f);
            krt.sizeDelta = new Vector2(50f, 30f);

            var img = k.AddComponent<Image>();
            img.color = new Color(0.92f, 0.92f, 0.94f, 0.95f);
            img.raycastTarget = false;

            var t = NewText(k.transform, "L", 20, FontStyle.Bold,
                            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            t.text = keys[i];
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(0.08f, 0.08f, 0.10f, 1f);
        }
    }

    static GameObject NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static Text NewText(Transform parent, string name, int size, FontStyle style,
                        Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        if (sizeDelta != Vector2.zero) rt.sizeDelta = sizeDelta;
        else { rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }

        var t = go.AddComponent<Text>();
        t.font = CjkFont.Get();
        t.fontSize = size;
        t.fontStyle = style;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = true;
        return t;
    }

    static RectTransform NewButton(Transform parent, string label, Vector2 pos, Color color)
    {
        var go = NewRect("Btn_" + label, parent);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(240f, 62f);

        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;

        var t = NewText(go.transform, "T", 24, FontStyle.Bold,
                        Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        t.text = label;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        return rt;
    }
}
