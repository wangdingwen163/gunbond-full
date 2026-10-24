// P4-9 第五刀 · 角色亮度天梯取证台（debug only，同一帧内并排四档）
//   GUNBOND_MATBENCH=1   基准模式：只隐藏 UI / 关攻击 / 可选套一个档位
//   GUNBOND_MATBENCH=2   天梯模式：把 4 只同种敌人拉到镜头前排开，分别套 4 个档位，一帧内对比
//   GUNBOND_CHARVARIANT=A|B|C|none   （模式 1 用）
//   GUNBOND_BENCH_TAG=xxx
//   GUNBOND_BENCH_WAIT=12
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

public class MatBenchProbe : MonoBehaviour
{
    static MatBenchProbe inst;

    // 天梯四档：外皮白度（_Color 乘数）。第 0 档 = 现状（纯白）
    // 四档 = 兔基色 (0.62,0.58,0.52) 乘以下列系数
    static readonly float[] TierScale = { 1.00f, 0.78f, 0.58f, 0.42f };
    static readonly string[] TierName = { "T0_100", "T1_078", "T2_058", "T3_042" };
    static readonly Color BaseFast = new Color(0.62f, 0.58f, 0.52f);

    float t0 = -1f;
    float wait = 12f;
    bool prepped, frozen, shot, ladder;
    string tag = "x";
    string variant = "none";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GUNBOND_MATBENCH") == null) return;
        if (inst != null) return;
        var go = new GameObject("MatBenchProbe");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<MatBenchProbe>();
    }

    void Update()
    {
        if (t0 < 0f)
        {
            t0 = Time.realtimeSinceStartup;
            ladder = System.Environment.GetEnvironmentVariable("GUNBOND_MATBENCH") == "2";
            tag = System.Environment.GetEnvironmentVariable("GUNBOND_BENCH_TAG");
            if (string.IsNullOrEmpty(tag)) tag = ladder ? "ladder" : "x";
            string v = System.Environment.GetEnvironmentVariable("GUNBOND_CHARVARIANT");
            variant = string.IsNullOrEmpty(v) ? "none" : v.Trim().ToUpper();
            string w = System.Environment.GetEnvironmentVariable("GUNBOND_BENCH_WAIT");
            float.TryParse(w, out wait);
            if (wait < 5f) wait = 12f;
        }
        float el = Time.realtimeSinceStartup - t0;

        if (!prepped && el > 1.0f) { prepped = true; Prepare(); }
        if (prepped && !frozen && el > 2.0f) KeepEnemiesHarmless();
        if (!frozen && el > wait - 0.8f)
        {
            frozen = true;
            FreezeMovement();
            if (ladder) BuildLadder();
            else if (variant != "none") ApplyVariant();
        }
        if (!shot && el > wait)
        {
            shot = true;
            DumpEnemies();
            string p = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "scene_bench_" + tag + ".png");
            ScreenCapture.CaptureScreenshot(p);
            Debug.Log("[BENCH] tag=" + tag + " ladder=" + ladder + " shot -> " + p);
            Invoke("QuitNow", 1.4f);
        }
    }

    void QuitNow() { Application.Quit(); }

    void Prepare()
    {
        var cov = GameObject.Find("GunbondCover");
        if (cov != null) cov.SetActive(false);
        CoverUI.isOpen = false;
        var gsu = Object.FindObjectOfType<GunSelectUI>();
        if (gsu != null) { try { gsu.Hide(); } catch { } }
        var um = UpgradeManager.instance;
        if (um != null) { try { um.selectedGun = 0; } catch { } }
        Time.timeScale = 1f;
        var cans = Object.FindObjectsOfType<Canvas>(true);
        for (int i = 0; i < cans.Length; i++)
            if (cans[i] != null && cans[i].renderMode == RenderMode.ScreenSpaceOverlay)
                cans[i].gameObject.SetActive(false);
    }

    void KeepEnemiesHarmless()
    {
        var ehs = Object.FindObjectsOfType<EnemyHealth>();
        for (int i = 0; i < ehs.Length; i++)
        {
            if (ehs[i] == null) continue;
            var at = ehs[i].GetComponent<EnemyAttack>();
            if (at != null && at.enabled) at.enabled = false;
        }
    }

    void FreezeMovement()
    {
        var ehs = Object.FindObjectsOfType<EnemyHealth>();
        for (int i = 0; i < ehs.Length; i++)
        {
            if (ehs[i] == null) continue;
            var go = ehs[i].gameObject;
            var at = go.GetComponent<EnemyAttack>(); if (at != null) at.enabled = false;
            var mv = go.GetComponent<EnemyMovement>(); if (mv != null) mv.enabled = false;
            var ag = go.GetComponent<NavMeshAgent>(); if (ag != null) ag.enabled = false;
        }
        Debug.Log("[BENCH] frozen " + ehs.Length);
    }

    // ---------- 天梯：同种敌人 × 4 档，排一排 ----------
    void BuildLadder()
    {
        var cam = Camera.main;
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (cam == null || pl == null) return;

        var ehs = Object.FindObjectsOfType<EnemyHealth>();
        // 选 4 只名字前缀相同的（同种）
        var pick = new List<EnemyHealth>();
        string kind = null;
        for (int i = 0; i < ehs.Length && pick.Count < 4; i++)
        {
            if (ehs[i] == null) continue;
            string n = ehs[i].gameObject.name.Replace("(Clone)", "");
            if (kind == null) kind = n;
            if (n == kind) pick.Add(ehs[i]);
        }
        // 不够就放宽
        for (int i = 0; i < ehs.Length && pick.Count < 4; i++)
            if (ehs[i] != null && !pick.Contains(ehs[i])) pick.Add(ehs[i]);

        Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        Vector3 right = cam.transform.right;
        Vector3 basePos = pl.transform.position + fwd * 4.0f;

        var sb = new StringBuilder();
        for (int i = 0; i < pick.Count; i++)
        {
            var e = pick[i];
            var go = e.gameObject;
            float off = (i - (pick.Count - 1) * 0.5f) * 1.3f;
            go.transform.position = new Vector3(basePos.x + right.x * off, 0.05f, basePos.z + right.z * off);
            Vector3 dir = cam.transform.position - go.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(dir.normalized);

            var eh = go.GetComponent<EnemyHealth>();
            Color c = BaseFast * TierScale[i];
            c.a = 1f;
            if (eh != null) eh.SetBaseTint(c);
            else
            {
                var rs = go.GetComponentsInChildren<Renderer>(true);
                for (int k = 0; k < rs.Length; k++)
                {
                    if (rs[k] == null || rs[k] is ParticleSystemRenderer) continue;
                    var m = rs[k].sharedMaterial;
                    if (m != null && m.HasProperty("_Color")) m.SetColor("_Color", c);
                }
            }
            sb.Append("\n  slot" + i + " " + TierName[i] + " " + c.ToString("F2") + " on " + go.name.Replace("(Clone)", ""));
        }
        Debug.Log("[BENCH] LADDER" + sb.ToString());
    }

    static bool IsCharMaterial(Material m)
    {
        if (m == null) return false;
        string n = m.name.ToLowerInvariant();
        return n.Contains("skeleton") || n.Contains("engineer") || n.Contains("hero") || n.Contains("bean");
    }

    void ApplyVariant()
    {
        float[] v = variant == "A" ? new[] { 0.62f, 0.60f, 0.56f }
                  : variant == "B" ? new[] { 0.45f, 0.43f, 0.40f }
                  : new[] { 0.28f, 0.27f, 0.25f };
        Color c = new Color(v[0], v[1], v[2]);
        var ehs = Object.FindObjectsOfType<EnemyHealth>();
        for (int i = 0; i < ehs.Length; i++)
            if (ehs[i] != null) ehs[i].SetBaseTint(c);
        Debug.Log("[BENCH] applied " + variant + " to " + ehs.Length + " enemies color=" + c.ToString("F2"));
    }

    void DumpEnemies()
    {
        var cam = Camera.main;
        var ehs = Object.FindObjectsOfType<EnemyHealth>();
        var sb = new StringBuilder();
        int vis = 0;
        for (int i = 0; i < ehs.Length; i++)
        {
            if (ehs[i] == null) continue;
            var go = ehs[i].gameObject;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            var body = new List<Renderer>();
            for (int k = 0; k < rs.Length; k++)
                if (rs[k] != null && !(rs[k] is ParticleSystemRenderer)) body.Add(rs[k]);
            if (body.Count == 0) continue;
            Bounds b = body[0].bounds;
            for (int k = 1; k < body.Count; k++) b.Encapsulate(body[k].bounds);
            Vector3 c0 = b.center, e0 = b.extents;
            float minX = 1e9f, minY = 1e9f, maxX = -1e9f, maxY = -1e9f;
            for (int s = 0; s < 8; s++)
            {
                Vector3 corner = c0 + new Vector3((s & 1) == 0 ? -e0.x : e0.x,
                                                  (s & 2) == 0 ? -e0.y : e0.y,
                                                  (s & 4) == 0 ? -e0.z : e0.z);
                Vector3 sp = cam.WorldToScreenPoint(corner);
                if (sp.x < minX) minX = sp.x;
                if (sp.y < minY) minY = sp.y;
                if (sp.x > maxX) maxX = sp.x;
                if (sp.y > maxY) maxY = sp.y;
            }
            bool v2on = maxX > 0 && minX < cam.pixelWidth && maxY > 0 && minY < cam.pixelHeight
                        && (maxX - minX) > 10 && (maxY - minY) > 10;
            if (v2on) vis++;
            var m = body[0].sharedMaterial;
            sb.Append("\n  [" + i + "]" + go.name.Replace("(Clone)", "") + " mat=" + (m != null ? m.name : "-")
                + " col=" + ((m != null && m.HasProperty("_Color")) ? m.GetColor("_Color").ToString("F2") : "-")
                + " vis=" + v2on
                + " rect=" + minX.ToString("F0") + "," + minY.ToString("F0") + "," + maxX.ToString("F0") + "," + maxY.ToString("F0"));
        }
        Debug.Log("[BENCH] enemies total=" + ehs.Length + " onScreen=" + vis + sb.ToString());
    }
}
