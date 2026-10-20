using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 【P3-14c】榴弹「伪炮弹」：纯表现层。
///   Explosion 模式原本是 hitscan + 一条 LineRenderer（看起来像一道激光），
///   这里改成一颗发光小球按距离飞过去，到达后才引爆。
///   伤害结算时机随之延后 0.06~0.45s（由 WeaponRuntime 的回调决定）。
///   不改任何数值 / 不改命中判定。
/// </summary>
public class ShellProjectile : MonoBehaviour
{
    /// <summary>自证用：发射数 / 到达数（无头验收直接读）。</summary>
    public static int Launched;
    public static int Arrived;

    Vector3 from, to;
    float dur, t, arc;
    Action onArrive;
    bool done;

    public static void Launch(Vector3 from, Vector3 to, Action onArrive, float speed = 26f)
    {
        var go = new GameObject("GrenadeShell");
        var sp = go.AddComponent<ShellProjectile>();
        sp.from = from;
        sp.to = to;
        sp.onArrive = onArrive;

        float dist = Vector3.Distance(from, to);
        sp.dur = Mathf.Clamp(dist / Mathf.Max(1f, speed), 0.08f, 0.55f);
        sp.arc = Mathf.Min(0.55f, dist * 0.07f);   // 轻微抛物线，俯视角能看出「在飞」
        sp.BuildVisual();
        Launched++;
    }

    static Material sharedMat;

    static Material Mat()
    {
        if (sharedMat != null)
            return sharedMat;

        Material baseMat = Resources.Load<Material>("M_Tracer");
        if (baseMat != null)
            sharedMat = new Material(baseMat);
        else
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Additive");
            if (sh != null) sharedMat = new Material(sh);
        }
        if (sharedMat != null)
        {
            Color c = new Color(1f, 0.72f, 0.28f, 1f);
            sharedMat.color = c;
            if (sharedMat.HasProperty("_TintColor")) sharedMat.SetColor("_TintColor", c);   // Particles/Additive 认这个
        }
        return sharedMat;
    }

    void BuildVisual()
    {
        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.SetParent(transform, false);
        ball.transform.localScale = Vector3.one * 0.35f;

        Collider col = ball.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer rend = ball.GetComponent<Renderer>();
        Material m = Mat();
        if (rend != null)
        {
            if (m != null) rend.sharedMaterial = m;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        var trail = gameObject.AddComponent<TrailRenderer>();
        trail.time = 0.055f;
        trail.minVertexDistance = 0.03f;
        trail.startWidth = 0.075f;
        trail.endWidth = 0.0f;
        trail.numCapVertices = 2;
        trail.startColor = new Color(1f, 0.78f, 0.35f, 1f);
        trail.endColor = new Color(1f, 0.45f, 0.12f, 0f);
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        if (m != null) trail.sharedMaterial = m;
    }

    void Update()
    {
        if (done)
            return;

        t += Time.deltaTime;
        float k = dur <= 0f ? 1f : Mathf.Clamp01(t / dur);

        Vector3 p = Vector3.Lerp(from, to, k);
        p.y += arc * Mathf.Sin(Mathf.PI * k);
        transform.position = p;

        if (k >= 1f)
            Arrive();
    }

    void Arrive()
    {
        done = true;
        Arrived++;

        Action cb = onArrive;
        onArrive = null;
        if (cb != null)
        {
            try { cb(); }
            catch (Exception e) { Debug.LogError("[SHELL] 引爆回调异常: " + e); }
        }
        Destroy(gameObject, 0.02f);
    }
}
