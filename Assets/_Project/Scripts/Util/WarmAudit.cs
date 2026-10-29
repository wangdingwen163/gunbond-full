using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>【2026-10-30】只读审计探针：`GB_WARMAUDIT=1`
///
/// 背景：鼎文报「戴尖刺头盔的小个子怪脚下有黄色」，像素上确实存在一条 245,209,70 的
/// 亮黄线（p7A @361,616），但静态截图无法判定它是几何体还是被暖光打亮的砖缝。
///
/// 本探针不改任何视觉，只做三件事：
///   1) 自动走完「开始 → 选枪 → 进战斗」流程（之前只调 StartGameSkipTutorial 会卡在选枪）；
///   2) 每 0.5s 打一份审计：所有暖色材质 / 自发光材质 / 所有 Light（颜色、位置、range）；
///   3) 出图对比：全开 / 关掉暖光 / 关掉暖色几何。
/// 日志标记 [WARMAUDIT]。
/// </summary>
public class WarmAudit : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_WARMAUDIT") == null) return;
        var go = new GameObject("WarmAudit");
        go.AddComponent<WarmAudit>();
    }

    static readonly StringBuilder SB = new StringBuilder();
    static void L(string s) { Debug.Log("[WARMAUDIT] " + s); }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(4f);

        // ---- 1) 自动开局 ----
        var cover = Object.FindObjectOfType<CoverUI>(true);
        if (cover != null) { cover.StartGameSkipTutorial(); L("cover: 已跳过封面"); }
        yield return new WaitForSecondsRealtime(1.0f);

        var gs = Object.FindObjectOfType<GunSelectUI>(true);
        if (gs != null) gs.Hide();
        if (UpgradeManager.instance != null)
        {
            UpgradeManager.instance.ChooseGun(0);
            L("gun: ChooseGun(0) 已调用");
        }
        else L("gun: UpgradeManager.instance = null !!");
        Time.timeScale = 1f;

        float waited = 0f;
        while (waited < 60f && Object.FindObjectOfType<EnemyHealth>() == null)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            waited += 0.5f;
        }
        L("等到第一只怪 = " + (Object.FindObjectOfType<EnemyHealth>() != null) + " · 用时 " + waited.ToString("F1") + "s");
        yield return new WaitForSecondsRealtime(2f);

        // ---- 2) 审计 ----
        for (int round = 0; round < 6; round++)
        {
            Audit(round);
            yield return new WaitForSecondsRealtime(1.0f);
        }

        // ---- 3) 出图对比 ----
        yield return new WaitForSecondsRealtime(2f);
        Shot("wa_00_base");
        yield return null;

        // 关掉所有暖色点光
        var lights = Object.FindObjectsOfType<Light>();
        int killed = 0;
        foreach (var lt in lights)
        {
            Color c = lt.color;
            if (c.r > 0.75f && c.g > 0.5f && c.b < 0.6f && (c.r - c.b) > 0.2f)
            {
                lt.enabled = false; killed++;
            }
        }
        L("已关闭暖色灯 " + killed + " 个");
        yield return null;
        Shot("wa_01_nolight");
        foreach (var lt in lights) if (lt != null) lt.enabled = true;
        yield return null;

        // 关掉暖色 / 自发光几何
        var rs = Object.FindObjectsOfType<Renderer>();
        var off = new List<Renderer>();
        foreach (var r in rs)
        {
            if (r == null) continue;
            var m = r.sharedMaterial;
            if (m == null) continue;
            Color c = m.HasProperty("_Color") ? m.color : (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.black);
            Color e = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            bool warm = c.r > 0.75f && c.g > 0.55f && c.b < 0.55f && (c.r - c.b) > 0.2f;
            bool warmE = e.maxColorComponent > 0.6f && e.r > 0.5f && e.b < 0.4f;
            if (warm || warmE)
            {
                r.enabled = false; off.Add(r);
            }
        }
        L("已隐藏暖色几何 " + off.Count + " 个");
        yield return null;
        Shot("wa_02_nowarmgeo");
        foreach (var r in off) if (r != null) r.enabled = true;

        Dump(SB);
        Debug.Log("===== [WARMAUDIT] 结束 =====");
    }

    void Audit(int round)
    {
        var sb = new StringBuilder();
        sb.AppendLine("---- round " + round + " t=" + Time.time.ToString("F1") + " ----");

        // 敌人
        var ehs = Object.FindObjectsOfType<EnemyHealth>();
        sb.AppendLine("敌人 " + ehs.Length + " 只：");
        foreach (var eh in ehs)
        {
            if (eh == null) continue;
            sb.AppendLine("   " + eh.name + " @ " + V3(eh.transform.position) + " role=" + eh.tag);
        }

        // Light
        var ls = Object.FindObjectsOfType<Light>();
        sb.AppendLine("灯 " + ls.Length + " 个（只列暖色/贴地的）：");
        foreach (var lt in ls)
        {
            if (lt == null) continue;
            Color c = lt.color;
            bool warm = c.r > 0.7f && c.b < 0.7f && (c.r - c.b) > 0.15f;
            if (!warm && lt.transform.position.y > 1.5f) continue;
            sb.AppendLine("   [" + lt.type + "] " + Path(lt.transform) + " color=" + C3(c)
                + " range=" + lt.range.ToString("F1") + " int=" + lt.intensity.ToString("F2")
                + " pos=" + V3(lt.transform.position) + " on=" + lt.enabled);
        }

        // 暖色 / 自发光 渲染器
        var rs = Object.FindObjectsOfType<Renderer>();
        sb.AppendLine("暖色/自发光渲染器：");
        int cnt = 0;
        foreach (var r in rs)
        {
            if (r == null) continue;
            var m = r.sharedMaterial;
            if (m == null) continue;
            Color c = m.HasProperty("_Color") ? m.color : (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.black);
            Color e = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            bool warm = c.r > 0.75f && c.g > 0.55f && c.b < 0.55f && (c.r - c.b) > 0.2f;
            bool warmE = e.maxColorComponent > 0.6f && e.r > 0.5f && e.b < 0.4f;
            if (!warm && !warmE) continue;
            cnt++;
            if (cnt > 60) { sb.AppendLine("   ...(超过 60 个)"); break; }
            sb.AppendLine("   " + Path(r.transform) + " mat=" + m.name + " shader=" + (m.shader != null ? m.shader.name : "?")
                + " col=" + C3(c) + (warmE ? (" EMIS=" + C3(e)) : "")
                + " pos=" + V3(r.transform.position) + " scale=" + V3(r.transform.lossyScale));
        }
        sb.AppendLine("   合计 " + cnt);
        SB.AppendLine(sb.ToString());
    }

    static string Path(Transform t)
    {
        var sb = new StringBuilder(t.name);
        var p = t.parent;
        int guard = 0;
        while (p != null && guard++ < 5) { sb.Insert(0, p.name + "/"); p = p.parent; }
        return sb.ToString();
    }

    static string V3(Vector3 v) { return "(" + v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2") + ")"; }
    static string C3(Color c) { return "(" + c.r.ToString("F2") + "," + c.g.ToString("F2") + "," + c.b.ToString("F2") + ")"; }

    static void Dump(StringBuilder sb) { Debug.Log("[WARMAUDIT] ======= 完整审计 =======\n" + sb.ToString()); }

    static void Shot(string name)
    {
        try
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string dir = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "shots");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            L("出图 " + name);
        }
        catch (System.Exception ex) { L("出图失败 " + ex.Message); }
    }
}
