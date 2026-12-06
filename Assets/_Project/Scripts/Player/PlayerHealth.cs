using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    public AudioClip playeraudioClip;
    private AudioSource playaudio;
    public int starthealth = 100;
    public int maxHealth = 100;
    public int fullMax = 100;
    public int armor;
    public int regenCurrent;
    public int regenMax;

    // 【M4 · 成就】受伤统计（本层 / 首领战）。无伤成就靠这两个值判。
    public static int DamageTakenThisFloor { get; private set; }
    public static int BossDamageTaken { get; private set; }
    public static void ResetFloorDamage() { DamageTakenThisFloor = 0; }
    public static void ResetRunDamage() { DamageTakenThisFloor = 0; BossDamageTaken = 0; }

    /// <summary>【P3-13】超血上限比例：回血可以超过上限（0.5 = 可到 150%）。
    ///   起因（鼎文 2026-10-13 反馈）：满血时吃红心 100% 浪费 → 应该能高于 100。
    ///   设为 0 = 退回旧行为（满血白吃）。</summary>
    public float overhealCap = 0.5f;

    /// <summary>【P3-13】普通血可以堆到的最大值 = fullMax × (1 + overhealCap)。默认 150。</summary>
    public int OverhealHpMax
    {
        get { return fullMax + Mathf.RoundToInt(fullMax * Mathf.Max(0f, overhealCap)); }
    }

    /// <summary>【P3-14b】超血衰减：距上次「补血」超过本秒数后，超出的部分开始衰减。
    ///   ★ 挨打**不再**重置计时（P3-14 老实现里 0.5s 一次的挨打会永久推迟窗口 ⇒ 衰减从不触发）。</summary>
    public float overhealDecayDelay = 8f;
    /// <summary>【P3-14b】超血衰减速度（每秒扣多少）。2 → 1：红心收入约 0.4~0.8 HP/s，
    ///   衰减快过收入就永远攒不起来。只会扣到 maxHealth 为止，不动普通血。</summary>
    public float overhealDecayRate = 1f;
    float overhealAccumulator;
    float lastTopUpTime = -999f;

    // 【P3-14b】超血可视化：超血待衰减=青蓝，正在衰减=橙色+↓，还没开始掉时显示剩余秒数
    Color baseHealthColor = Color.white;
    Color overhealHudColor = new Color(0.42f, 0.85f, 1f, 1f);
    Color decayHudColor = new Color(1f, 0.62f, 0.2f, 1f);
    bool overhealHudOn;
    int overhealHudKey = int.MinValue;

    // 【P3-14c】L1 拾取飘字 / L2 数字弹跳 / L4 一次性说明
    float hudPunch;
    Vector3 hudBaseScale = Vector3.one;
    GameObject overhealHint;
    float overhealHintHideAt;
    static bool overhealHintEverShown;

    public bool ispd = false;
    private Animator animator;
    private PlayerMovement playerMovement;
    private float lastHurtTime = -999f;
    private float regenAccumulator;

    public Text playerhealth;
    public Text hujiaText;
    public Text huixueText;
    public Image damageimage;
    private bool damage = false;
    public Color flashcolor = new Color(1f, 0f, 0f, 0.1f);

    private void Awake()
    {
        playaudio = GetComponent<AudioSource>();
        animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);  // 【P2.5-④】Animator 已搬到模型根
        playerMovement = GetComponent<PlayerMovement>();

        fullMax = starthealth;
        maxHealth = starthealth;
        BindHudTexts();
        if (playerhealth != null) baseHealthColor = playerhealth.color;   // 【P3-14b】记住原色，衰减结束后复原
        if (playerhealth != null) hudBaseScale = playerhealth.rectTransform.localScale;   // 【P3-14c】L2 原始缩放
        RefreshHealthUI();

        if (playaudio == null)
            playaudio = gameObject.AddComponent<AudioSource>();

        // 【P2-C5】受伤红屏（场景里叫 damim）原来尺寸远超屏幕
        //   （实测 4422x2184 px，是屏幕的 3 倍）→ 拉回正好铺满，并且**不抢点击**。
        //   注：运行时改 RectTransform，不动场景文件。
        if (damageimage != null)
        {
            RectTransform rt = damageimage.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            damageimage.raycastTarget = false;
        }
    }

    void BindHudTexts()
    {
        Transform root = playerhealth != null ? playerhealth.transform.parent : null;
        if (root == null)
            return;

        if (hujiaText == null)
            hujiaText = FindNamedText(root, "hujia");
        if (huixueText == null)
            huixueText = FindNamedText(root, "huixue");
    }

    static Text FindNamedText(Transform root, string name)
    {
        Transform t = root.Find(name);
        if (t != null)
            return t.GetComponent<Text>();

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == name)
                return child.GetComponent<Text>();
        }
        return null;
    }

    void Update()
    {
        if (damageimage != null)
        {
            if (damage)
                damageimage.color = flashcolor;
            else
                damageimage.color = Color.Lerp(damageimage.color, Color.clear, 5f * Time.deltaTime);
        }

        damage = false;
        TickRegen();
        TickOverhealDecay();
        RefreshOverhealHud();   // 【P3-14b】超血可视化
        TickHudFeedback();      // 【P3-14c】L2 数字弹跳
    }

    /// <summary>【P3-14b】超血衰减：8 秒没补血 → 超出的部分每秒 -1，只扣到 maxHealth（挨打不再重置计时）。</summary>
    void TickOverhealDecay()
    {
        if (ispd || overhealDecayRate <= 0f)
            return;

        int ceil = maxHealth;                       // 只削「超过正常上限」的部分
        if (starthealth <= ceil)
            return;
        if (Time.time - lastTopUpTime < overhealDecayDelay)
            return;                                  // 刚挨打 / 刚补血 -> 计时重置

        overhealAccumulator += Time.deltaTime;
        while (overhealAccumulator >= 1f)
        {
            overhealAccumulator -= 1f;
            if (starthealth <= ceil)
                break;
            starthealth = Mathf.Max(ceil, starthealth - Mathf.Max(1, Mathf.RoundToInt(overhealDecayRate)));
            RefreshHealthUI();
        }
    }

    /// <summary>【P3-14b】超血可视化。只在显示内容变化时改文本，避免每帧分配字符串。</summary>
    void RefreshOverhealHud(bool force = false)
    {
        if (playerhealth == null)
            return;

        int ceil = maxHealth;
        if (starthealth <= ceil)
        {
            if (!overhealHudOn && !force)
                return;
            overhealHudOn = false;
            overhealHudKey = int.MinValue;
            playerhealth.color = baseHealthColor;
            playerhealth.text = starthealth.ToString();
            return;
        }

        int sec = 0;
        if (overhealDecayRate > 0f)
        {
            float left = overhealDecayDelay - (Time.time - lastTopUpTime);
            sec = left > 0f ? Mathf.CeilToInt(left) : 0;
        }

        int key = starthealth * 1000 + Mathf.Clamp(sec, 0, 999);
        if (!force && overhealHudOn && key == overhealHudKey)
            return;

        overhealHudOn = true;
        overhealHudKey = key;
        if (overhealDecayRate <= 0f)
        {
            playerhealth.color = overhealHudColor;
            playerhealth.text = starthealth.ToString();
        }
        else if (sec > 0)
        {
            playerhealth.color = overhealHudColor;
            playerhealth.text = starthealth + " (" + sec + "s)";
        }
        else
        {
            playerhealth.color = decayHudColor;
            playerhealth.text = starthealth + " ↓";
        }
    }

    public void AddMaxHealth(int amount)
    {
        fullMax += Mathf.Max(0, amount);
        ConvertHpToRegen();
        starthealth = maxHealth;
        regenCurrent = regenMax;
        RefreshHealthUI();
    }

    public void AddArmor(int amount)
    {
        armor += Mathf.Max(0, amount);
        if (amount > 0)
            SoundLibrary.Play("SFX_Player_Armor");   // 【P2.5-80】
        RefreshHealthUI();
    }

    public void AddRegenFraction(float fraction)
    {
        ConvertHpToRegen();
        RefreshHealthUI();
    }

    void ConvertHpToRegen()
    {
        int total = starthealth + regenCurrent;
        float frac = Mathf.Clamp(BuffRuntime.Player.regenFraction, 0f, BuffRuntime.RegenFractionCap);
        regenMax = Mathf.Clamp(Mathf.RoundToInt(fullMax * frac), 0, fullMax);
        maxHealth = Mathf.Max(0, fullMax - regenMax);

        starthealth = Mathf.Min(OverhealHpMax, total);           // 【P3-13】超血不被夹掉
        regenCurrent = total - starthealth;
        if (regenCurrent > regenMax)
        {
            starthealth = Mathf.Min(OverhealHpMax, starthealth + (regenCurrent - regenMax));
            regenCurrent = regenMax;
        }
        starthealth = Mathf.Clamp(starthealth, 0, OverhealHpMax);   // 【P3-13】
        regenCurrent = Mathf.Clamp(regenCurrent, 0, regenMax);
    }

    void TickRegen()
    {
        if (ispd || regenMax <= 0 || regenCurrent >= regenMax)
            return;
        if (Time.time - lastHurtTime < 3f)
            return;

        regenAccumulator += Time.deltaTime;
        while (regenAccumulator >= 1f)
        {
            regenAccumulator -= 1f;
            int missing = regenMax - regenCurrent;
            if (missing <= 0)
                break;

            regenCurrent += Mathf.Min(5, missing);
            RefreshHealthUI();
        }
    }

    void RefreshHealthUI()
    {
        // 【P3-14b】文本/颜色统一由 RefreshOverhealHud 输出。
        //   若这里直接写 starthealth，takedamage 每帧调一次就会把「(6s) / ↓」覆盖掉（实测过）。
        if (playerhealth != null)
            RefreshOverhealHud(true);
        if (hujiaText != null)
            hujiaText.text = armor.ToString();
        if (huixueText != null)
            huixueText.text = regenCurrent.ToString();
    }

    /// <summary>【P3-14b】拾取回血入口：满血时翻倍（红心 5 → 10），让超血真的攒得起来。
    ///   残血仍按原值回血，避免整体治疗量翻倍把难度冲掉。</summary>
    public int HealPickup(int baseAmount)
    {
        int amount = (baseAmount > 0 && starthealth >= maxHealth) ? baseAmount * 2 : baseAmount;
        HealInternal(amount, true);
        return amount;
    }

    public void Heal(int amount)
    {
        HealInternal(amount, false);
    }

    void HealInternal(int amount, bool pickupFeedback)
    {
        if (ispd || amount <= 0)
            return;

        int before = starthealth;
        int remain = amount;
        // 【P3-13】允许超血：普通血可补到 OverhealHpMax（默认 150），不再一到 100 就浪费
        int hpRoom = Mathf.Max(0, OverhealHpMax - starthealth);
        if (hpRoom > 0)
        {
            int add = Mathf.Min(hpRoom, remain);
            starthealth += add;
        if (add > 0)
            SoundLibrary.Play("SFX_Player_Heal");   // 【P2.5-80】
            remain -= add;
        }

        if (remain > 0 && regenMax > 0)
        {
            int regenRoom = Mathf.Max(0, regenMax - regenCurrent);
            if (regenRoom > 0)
                regenCurrent += Mathf.Min(regenRoom, remain);
        }

        // 【P3-14】补血也算「刚被照顾过」→ 重置衰减计时
        lastTopUpTime = Time.time;
        overhealAccumulator = 0f;

        RefreshHealthUI();

        // 【P3-14c】只有「拾取红心」给表现反馈；噬血等高频回血不弹字，避免刷屏
        if (pickupFeedback && starthealth > before)
        {
            hudPunch = 1f;
            bool over = starthealth > maxHealth;
            ShowHealPopup(starthealth - before, over);
            if (over)
                MaybeShowOverhealHint();
        }
    }

    public void takedamage(int amount)
    {
        if (ispd)
            return;

        // 【P2-C4】调试面板的无敌开关
        if (DebugPanel.GodMode)
            return;

        damage = true;
        lastHurtTime = Time.time;
        // 【M4 · 成就】只统计真挨到的伤害（无敌/上帝模式已在上方 return）
        if (amount > 0)
        {
            DamageTakenThisFloor += amount;
            if (BossPhase.Active) BossDamageTaken += amount;
        }
        regenAccumulator = 0f;
        if (amount > 0) hudPunch = Mathf.Max(hudPunch, 0.55f);   // 【P3-14c】L2 掉血也弹一下
        // 【P3-14b】挨打**不**重置超血衰减计时：
        //   老实现让 8s 窗口永远攒不满（实战 0.5s 挨一次）⇒ 衰减从不触发。
        // 【P2.5·S5-5】受伤音：库优先（SFX_Player_Hurt）
        if (!SoundLibrary.Play("SFX_Player_Hurt"))
            playaudio.Play();

        int dmg = amount;
        if (armor > 0 && dmg > 0)
        {
            int absorbed = Mathf.Min(armor, dmg);
            armor -= absorbed;
            dmg -= absorbed;
        }
        if (regenCurrent > 0 && dmg > 0)
        {
            int absorbed = Mathf.Min(regenCurrent, dmg);
            regenCurrent -= absorbed;
            dmg -= absorbed;
        }
        if (starthealth > 0 && dmg > 0)
        {
            int absorbed = Mathf.Min(starthealth, dmg);
            starthealth -= absorbed;
        }

        RefreshHealthUI();

        // 死亡判的是「总血量池」：伤害先扣回血池再扣普通血，两池同时见底才算真死。
        if (starthealth + regenCurrent <= 0)
            death();
    }

    void death()
    {
        if (ispd)
            return;
        ispd = true;
        Debug.Log("[RUN] death t=" + Time.time.ToString("F1") + " hp=" + (starthealth + regenCurrent));

        // 【P2.5·S5-5】死亡音：库优先（SFX_Player_Death），找不到回退旧 clip
        if (!SoundLibrary.Play("SFX_Player_Death"))
        {
            playaudio.clip = playeraudioClip;
            playaudio.Play();
        }
        if (animator != null) animator.SetTrigger("die");

        DisablePlayerComponents();

        // 【P2.5-④】延后面板，让 die 倒下动画先演完（原来同帧弹面板，玩家看不到倒下）
        // 【P2.5-82 · P3-01】关卡导演接管时：不自动重开。原来这里 2 秒后会把场景整个重载，
        //   结算屏根本来不及看；现在死亡只交给导演的结算屏。
        LevelDirector ld = LevelDirector.instance;
        if (ld != null && ld.useDirector)
        {
            PauseHub.ForceResume("玩家死亡·交给导演结算");
            return;
        }

        StartCoroutine(ShowGameOverDelayed(1.1f));
        MaterialWallet.mat = MaterialWallet.StartMaterial;
        ScoreBoard.scroes = 0;
        if (BuffChoiceUI.instance != null)
            BuffChoiceUI.instance.HideImmediate();
        BuffRuntime.Reset();
        PauseHub.ForceResume("玩家死亡·旧路径重开");

        StartCoroutine(RestartAfterDelay(2f));
    }

    private void DisablePlayerComponents()
    {
        if (playerMovement != null) playerMovement.enabled = false;
        GunManager.instance?.DisableAll();
    }

    IEnumerator ShowGameOverDelayed(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        GameOverManager.instance?.ShowGameOver();
    }

    IEnumerator RestartAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        SceneManager.LoadScene(0);
    }

    // ============================================================
    // 【P3-14c】超血表现层：飘字 / 弹跳 / 一次性说明
    // ============================================================

    void TickHudFeedback()
    {
        if (playerhealth == null)
            return;
        if (hudPunch > 0f)
        {
            hudPunch = Mathf.MoveTowards(hudPunch, 0f, Time.unscaledDeltaTime * 5f);
            playerhealth.rectTransform.localScale = hudBaseScale * (1f + 0.14f * hudPunch);
            if (hudPunch <= 0f)
                playerhealth.rectTransform.localScale = hudBaseScale;
        }
        if (overhealHint != null && Time.unscaledTime >= overhealHintHideAt)
        {
            Destroy(overhealHint);
            overhealHint = null;
        }
    }

    /// <summary>【P3-14c】L1：拾取瞬间在角色头顶弹「+10 超血」。</summary>
    void ShowHealPopup(int amount, bool overheal)
    {
        if (amount <= 0)
            return;
        Canvas canvas = UiScaler.Main();
        if (canvas == null)
            return;

        Camera cam = Camera.main;
        Vector3 world = transform.position + Vector3.up * 1.15f;
        Vector3 screen = cam != null ? cam.WorldToScreenPoint(world)
                                     : new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvas.transform as RectTransform, screen, null, out local))
            return;

        var go = new GameObject("HealPopup", typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(canvas.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = local + new Vector2(0f, 34f);
        rt.sizeDelta = new Vector2(240f, 42f);

        Text t = go.AddComponent<Text>();
        t.font = CjkFont.Get();
        t.fontSize = 26;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        // 【i18n-2】运行时赋 text，LTexts 扫不到 → 必须自己查表
        t.text = "+" + amount + (overheal ? L.T(" 超血") : L.T(" 血"));
        t.color = overheal ? new Color(0.42f, 0.92f, 1f, 1f) : new Color(0.5f, 0.95f, 0.6f, 1f);

        Outline ol = go.AddComponent<Outline>();
        ol.effectColor = new Color(0f, 0f, 0f, 0.8f);
        ol.effectDistance = new Vector2(1.5f, -1.5f);

        go.AddComponent<FloatingHealText>();
    }

    /// <summary>【P3-14c】L4：第一次触发超血时，底部一次性说明「会衰减」。</summary>
    void MaybeShowOverhealHint()
    {
        if (overhealHintEverShown)
            return;
        overhealHintEverShown = true;

        Canvas canvas = UiScaler.Main();
        if (canvas == null)
            return;

        overhealHint = new GameObject("OverhealHint", typeof(RectTransform));
        overhealHint.layer = 5;
        overhealHint.transform.SetParent(canvas.transform, false);
        var rt = overhealHint.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 132f);
        rt.sizeDelta = new Vector2(980f, 42f);

        Text t = overhealHint.AddComponent<Text>();
        t.font = CjkFont.Get();
        t.fontSize = 22;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.text = L.T("超血：8 秒内不补血会开始衰减（满血吃红心 +10）");
        t.color = new Color(0.55f, 0.95f, 1f, 1f);

        Outline ol = overhealHint.AddComponent<Outline>();
        ol.effectColor = new Color(0f, 0f, 0f, 0.85f);
        ol.effectDistance = new Vector2(1.5f, -1.5f);

        overhealHintHideAt = Time.unscaledTime + 3.2f;
    }

    public void RestartLevel()
    {
        SceneManager.LoadScene(0);
    }
}
