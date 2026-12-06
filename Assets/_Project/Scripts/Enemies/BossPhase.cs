using UnityEngine;
using UnityEngine.UI;

/// <summary>【P4-3】真 Boss 三阶段：
///   阶段1 普通（Golem 冲锋 + 震荡）
///   阶段2 狂暴（50%）：移速 ×1.2，震荡前摇 ×0.7、冷却 ×0.6，冲锋冷却 ×0.6
///   阶段3 处决（25%）：停手跪地 3s，头顶红环收缩，**受伤 ×2**；3s 内没打死则回到狂暴
/// 演出先做“可读 + 可验收”的最小闭环：环 + 日志 + 受伤乘区，镜头/音效留给第 3 步。
/// </summary>
public class BossPhase : MonoBehaviour
{
    [Tooltip("阶段2 门槛（血量比例）")]
    public float phase2At = 0.5f;
    [Tooltip("阶段3 门槛")]
    public float phase3At = 0.25f;
    [Tooltip("处决窗口时长（秒）")]
    public float executeWindow = 3f;
    [Tooltip("处决窗口内受伤倍率")]
    public float executeDamageMul = 2f;

    public int phase = 1;
    public static int Spawned, Reached2, Reached3, Executions, ExecuteKills;
    /// <summary>【M4 · 成就】首领战是否进行中（PlayerHealth 用它分账受伤）。</summary>
    public static bool Active;

    EnemyHealth hp;
    EnemyMovement mv;
    EnemyBehemothAI beh;

    [Header("演出（3b）")]
    public float zoomScale = 0.72f;
    public float zoomIn = 0.25f, zoomHold = 1.6f, zoomOut = 0.5f;
    public float flashAlpha = 0.45f;

    bool executing;
    bool bossCfg;
    Camera cam; float camSize0; bool camSaved;
    Canvas flashCanvas; Image flashImg;
    float execT;
    GameObject ring;
    Renderer ringR;
    static Material ringMat;

    static Material Mat()
    {
        if (ringMat != null) return ringMat;
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh != null) ringMat = new Material(sh);
        if (ringMat != null)
        {
            Color c = new Color(1f, 0.12f, 0.10f, 1f);
            if (ringMat.HasProperty("_Color")) ringMat.color = c;
            if (ringMat.HasProperty("_TintColor")) ringMat.SetColor("_TintColor", c);
        }
        return ringMat;
    }

    void Start()
    {
        Spawned++;
        Active = true;
        hp = GetComponent<EnemyHealth>();
        mv = GetComponent<EnemyMovement>();
        Debug.Log("[BOSS] 登场 hp=" + (hp != null ? hp.starth : 0) + " 阶段1");
    }

    EnemyBehemothAI Beh()
    {
        if (beh == null) beh = GetComponent<EnemyBehemothAI>();
        return beh;
    }

    void Update()
    {
        if (hp == null) return;

        // 【3a】Boss 冲锋封顶 18m/s：29% 血后狂暴 ×1.2 叠 ×3.4 会到 32，玩家没法躲
        if (!bossCfg)
        {
            var b0 = Beh();
            if (b0 != null)
            {
                b0.maxChargeSpeed = 14f;   // 【2026-10-27】18 实测仍像瞬移；配合新增 0.55s 前摇，14 才有反应时间
                bossCfg = true;
                Debug.Log("[BOSS] 冲锋封顶 " + b0.maxChargeSpeed.ToString("F1") + " m/s（前摇 " + b0.chargeWindup.ToString("F2") + "s）");
            }
        }

        // 窗口内死亡 = 处决成功
        if (executing && hp.isdead)
        {
            executing = false;
            ExecuteKills++;
            SoundLibrary.Play("SFX_Fusion_Success");
            Debug.Log("[BOSS] 处决成功 hp=0（音效 SFX_Fusion_Success）");
            DestroyRing();
            return;
        }
        if (hp.isdead) return;

        if (executing)
        {
            execT -= Time.deltaTime;
            if (ring != null)
            {
                float k = Mathf.Clamp01(execT / Mathf.Max(0.01f, executeWindow));
                float s = Mathf.Lerp(0.6f, 5.0f, 1f - k);   // 环向外扩：读作"窗口在关"
                ring.transform.localScale = new Vector3(s, 0.02f, s);
            }
            if (execT <= 0f) EndExecution(false);
            return;
        }

        float r = hp.HpRatio;
        if (phase == 1 && r <= phase2At)
        {
            phase = 2;
            Reached2++;
            EnterPhase2();
        }
        else if (phase == 2 && r <= phase3At)
        {
            phase = 3;
            Reached3++;
            EnterExecution();
        }
    }

    void EnterPhase2()
    {
        var b = Beh();
        if (b != null)
        {
            b.slamWindup = Mathf.Max(0.5f, b.slamWindup * 0.7f);
            b.slamCooldown *= 0.6f;
            b.chargeCooldown *= 0.6f;
        }
        if (mv != null) mv.roleSpeedMul = 1.2f;
        SoundLibrary.PlayAt("SFX_Elem_Blast_Boom", transform.position, 0.7f);
        StartCoroutine(Flash(new Color(1f, 0.35f, 0.15f, 1f), 0.45f));
        Debug.Log("[BOSS] 阶段2 hp=" + hp.starth + "/" + hp.maxHp
            + " · 狂暴（移速×1.2 / 前摇×0.7 / 冷却×0.6）");
    }

    void EnterExecution()
    {
        executing = true;
        execT = executeWindow;
        Executions++;
        hp.damageTakenMul = executeDamageMul;
        var b = Beh();
        if (b != null) b.enabled = false;                 // 停手跪地
        if (mv != null) mv.roleSpeedMul = 0f;
        BuildRing();
        StartCoroutine(ExecutionCam());
        StartCoroutine(Flash(new Color(1f, 0.1f, 0.1f, 1f), 0.55f));
        SoundLibrary.PlayAt("SFX_Elem_Blast_Boom", transform.position, 1f);
        Debug.Log("[BOSS] 阶段3 处决窗口 " + executeWindow + "s · 受伤 ×" + executeDamageMul
            + " hp=" + hp.starth + "/" + hp.maxHp);
    }

    void EndExecution(bool killed)
    {
        executing = false;
        if (hp != null) hp.damageTakenMul = 1f;
        var b = Beh();
        if (b != null) b.enabled = true;
        if (mv != null) mv.roleSpeedMul = 1.2f;            // 回到狂暴
        DestroyRing();
        if (!killed)
        {
            SoundLibrary.Play("SFX_UI_Error");
            Debug.Log("[BOSS] 处决失败（3s 内未击杀）→ 回到狂暴 hp=" + hp.starth + "/" + hp.maxHp);
        }
    }

    System.Collections.IEnumerator ExecutionCam()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) yield break;
        if (!camSaved) { camSize0 = cam.orthographicSize; camSaved = true; }
        float from = cam.orthographicSize;
        float to = camSize0 * zoomScale;

        float t = 0f;
        while (t < zoomIn)
        {
            t += Time.unscaledDeltaTime;
            cam.orthographicSize = Mathf.Lerp(from, to, Mathf.Clamp01(t / zoomIn));
            yield return null;
        }
        Debug.Log("[BOSS] 镜头推近 " + from.ToString("F2") + " -> " + to.ToString("F2"));
        yield return new WaitForSeconds(zoomHold);

        t = 0f;
        from = cam.orthographicSize;
        while (t < zoomOut)
        {
            t += Time.unscaledDeltaTime;
            cam.orthographicSize = Mathf.Lerp(from, camSize0, Mathf.Clamp01(t / zoomOut));
            yield return null;
        }
        cam.orthographicSize = camSize0;
        Debug.Log("[BOSS] 镜头还原 " + camSize0.ToString("F2"));
    }

    System.Collections.IEnumerator Flash(Color c, float dur)
    {
        BuildFlash();
        float t = 0f;
        while (t < dur && flashImg != null)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Abs(Mathf.Clamp01(t / dur) * 2f - 1f);
            flashImg.color = new Color(c.r, c.g, c.b, c.a * k);
            yield return null;
        }
        DestroyFlash();
    }

    void BuildFlash()
    {
        if (flashCanvas != null) return;
        var go = new GameObject("BossFlash", typeof(Canvas));
        flashCanvas = go.GetComponent<Canvas>();
        flashCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        flashCanvas.sortingOrder = 92;
        var ig = new GameObject("F", typeof(RectTransform), typeof(Image));
        ig.transform.SetParent(go.transform, false);
        var rt = ig.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        flashImg = ig.GetComponent<Image>();
        flashImg.color = new Color(1f, 0.2f, 0.2f, 0f);
        flashImg.raycastTarget = false;
    }

    void DestroyFlash()
    {
        if (flashCanvas != null) { Destroy(flashCanvas.gameObject); flashCanvas = null; flashImg = null; }
    }
    void BuildRing()
    {
        DestroyRing();
        ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "BossExecuteRing";
        Collider c0 = ring.GetComponent<Collider>();
        if (c0 != null) Destroy(c0);
        float s = Mathf.Max(0.01f, transform.localScale.x);
        // 【2026-10-28】原来写死 0.14，而看得见的地板顶面在 y≈0.188 → 环埋在砖里，
        //   只在砖缝露一条亮线。现在按「地板顶面 + 4cm」放。
        ring.transform.SetParent(transform, false);
        // 【2026-10-28】Boss 也是掉落/升起的，生成瞬间父物体可能在空中 → 用跟随组件锁死 Y
        var rf = ring.AddComponent<RingFollower>();
        rf.target = transform;
        rf.clearance = 0.04f;
        rf.radius = 2.6f;      // 处决环会扩到 5.0 倍缩放（半径≈2.5m），按最大半径取地板高度
        rf.SnapNow();
        ring.transform.localScale = new Vector3(0.6f / s, 0.02f / s, 0.6f / s);
        ringR = ring.GetComponent<Renderer>();
        Material m = Mat();
        if (ringR != null)
        {
            if (m != null) ringR.sharedMaterial = m;
            ringR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringR.receiveShadows = false;
        }
    }

    void DestroyRing()
    {
        if (ring != null) { Destroy(ring); ring = null; }
    }

    void OnDestroy()
    {
        Active = false;
        DestroyRing();
        DestroyFlash();
        if (cam != null && camSaved) cam.orthographicSize = camSize0;
    }
}
