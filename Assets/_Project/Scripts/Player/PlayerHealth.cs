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

    /// <summary>【P3-13】超血上限比例：回血可以超过上限（0.5 = 可到 150%）。
    ///   起因（鼎文 2026-10-13 反馈）：满血时吃红心 100% 浪费 → 应该能高于 100。
    ///   设为 0 = 退回旧行为（满血白吃）。</summary>
    public float overhealCap = 0.5f;

    /// <summary>【P3-13】普通血可以堆到的最大值 = fullMax × (1 + overhealCap)。默认 150。</summary>
    public int OverhealHpMax
    {
        get { return fullMax + Mathf.RoundToInt(fullMax * Mathf.Max(0f, overhealCap)); }
    }

    /// <summary>【P3-14】超血衰减：距上次「挨打或补血」超过本秒数后，超出的部分开始衰减。</summary>
    public float overhealDecayDelay = 8f;
    /// <summary>【P3-14】超血衰减速度（每秒扣多少）；只会扣到 maxHealth 为止，不动普通血。</summary>
    public float overhealDecayRate = 2f;
    float overhealAccumulator;
    float lastTopUpTime = -999f;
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
    }

    /// <summary>【P3-14】超血衰减：8 秒没挨打/没补血 → 超出的部分每秒 -2，只扣到 maxHealth。</summary>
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
        if (playerhealth != null)
            playerhealth.text = starthealth.ToString();
        if (hujiaText != null)
            hujiaText.text = armor.ToString();
        if (huixueText != null)
            huixueText.text = regenCurrent.ToString();
    }

    public void Heal(int amount)
    {
        if (ispd || amount <= 0)
            return;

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
        regenAccumulator = 0f;
        lastTopUpTime = Time.time;      // 【P3-14】挨打也重置超血衰减计时
        overhealAccumulator = 0f;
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
            Time.timeScale = 1f;
            return;
        }

        StartCoroutine(ShowGameOverDelayed(1.1f));
        MaterialWallet.mat = MaterialWallet.StartMaterial;
        ScoreBoard.scroes = 0;
        if (BuffChoiceUI.instance != null)
            BuffChoiceUI.instance.HideImmediate();
        BuffRuntime.Reset();
        Time.timeScale = 1f;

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

    public void RestartLevel()
    {
        SceneManager.LoadScene(0);
    }
}
