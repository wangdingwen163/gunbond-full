using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>【2026-10-30】只读定位探针 v11：`GB_YELLOWFIND=1`
/// v10 的教训：我按住鼠标时手里有「榴弹(AR+BLAST)」，GrenadeShell 的橙色拖尾(M_Tracer)把
/// 探测器带偏了（隐藏它亮黄 119→10）。鼎文那几帧 gun=AR，没有榴弹。
/// v11 先**永久屏蔽 Grenade/Shell 系渲染器**再采样，然后逐个隐藏扫描。
/// </summary>
public class YellowFind : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_YELLOWFIND") == null) return;
        var go = new GameObject("YellowFind");
        go.AddComponent<YellowFind>();
    }

    const int W = 480, H = 270;
    Camera cam;
    RenderTexture rt;
    Texture2D tex;
    bool armed, fired;
    float t0;
    float lastLog = -99f;
    float shotAt = -1f;
    bool shotDone;
    readonly List<Renderer> muted = new List<Renderer>();
    static void L(string s) { Debug.Log("[YF] " + s); }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(3f);
        var cover = Object.FindObjectOfType<CoverUI>(true);
        if (cover != null) cover.StartGameSkipTutorial();
        yield return new WaitForSecondsRealtime(1.0f);
        var gs = Object.FindObjectOfType<GunSelectUI>(true);
        if (gs != null) gs.Hide();
        if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(0);
        Time.timeScale = 1f;

        cam = Camera.main;
        if (cam == null) { L("no camera"); yield break; }
        rt = new RenderTexture(W, H, 16, RenderTextureFormat.ARGB32);
        tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        armed = true;
        t0 = Time.realtimeSinceStartup;
        L("开局，逐帧采样（已屏蔽榴弹/弹壳拖尾）");
    }

    void Mute()
    {
        foreach (var r in Object.FindObjectsOfType<Renderer>())
        {
            if (r == null) continue;
            var root = r.transform.root;
            string n = root != null ? root.name : "";
            if (!(n.Contains("Grenade") || n.Contains("Shell") || n.Contains("ShellProjectile"))) continue;
            if (r.enabled) { r.enabled = false; muted.Add(r); }
        }
    }

    void LateUpdate()
    {
        if (!armed || fired) return;
        if (Time.realtimeSinceStartup - t0 > 150f) { armed = false; L("超时"); return; }
        Mute();
        int n = CountYellow();
        if (Time.realtimeSinceStartup - lastLog > 3f)
        {
            lastLog = Time.realtimeSinceStartup;
            L("采样 t=" + (Time.realtimeSinceStartup - t0).ToString("F1") + "s 当前亮黄=" + n);
        }
        float tt = Time.realtimeSinceStartup - t0;
        if (shotAt < 0f) shotAt = tt + 8f;
        if (!shotDone && tt >= shotAt) { shotDone = true; Shot(RunTag() + "_t8"); }

        if (n < 15) return;
        fired = true;
        L("命中 亮黄=" + n + "（已屏蔽 " + muted.Count + " 个榴弹系渲染器）");
        Shot(RunTag() + "_hit");
        Time.timeScale = 0f;
        StartCoroutine(Sweep(n));
    }

    IEnumerator Sweep(int baseline)
    {
        yield return null;
        int b2 = CountYellow();
        L("冻结复核 " + b2);

        var all = new List<Renderer>();
        foreach (var r in Object.FindObjectsOfType<Renderer>())
            if (r != null && r.enabled && !muted.Contains(r)) all.Add(r);
        L("参与扫描的渲染器 " + all.Count + " 个");

        var results = new List<KeyValuePair<int, Renderer>>();
        for (int i = 0; i < all.Count; i++)
        {
            var r = all[i];
            if (r == null) continue;
            r.enabled = false;
            yield return null;
            int n = CountYellow();
            r.enabled = true;
            if (n < b2 - 10) results.Add(new KeyValuePair<int, Renderer>(n, r));
        }
        results.Sort((x, y) => x.Key.CompareTo(y.Key));

        var sb = new StringBuilder();
        sb.AppendLine("基准 " + b2 + "；单独隐藏后亮黄下降超过 10 的对象：");
        for (int i = 0; i < Mathf.Min(15, results.Count); i++)
        {
            var r = results[i].Value;
            sb.AppendLine("   " + results[i].Key + "  <-  "
                + (r.transform.root != null ? r.transform.root.name : "-") + "/" + r.name
                + "  类型=" + r.GetType().Name
                + "  mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null")
                + "  位置=" + r.transform.position.ToString("F2")
                + "  尺寸=" + r.bounds.size.ToString("F2"));
        }
        if (results.Count == 0) sb.AppendLine("   （无：没有单个对象能明显降低亮黄）");
        L(sb.ToString());

        foreach (var r in muted) if (r != null) r.enabled = true;
        L("测试完成");
        Time.timeScale = 1f;
    }

    int CountYellow()
    {
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        var px = tex.GetPixels();
        int h = 0;
        for (int i = 0; i < px.Length; i++)
        {
            Color c = px[i];
            if (c.r * 255f > 190f && c.g * 255f > 150f && c.b * 255f < 130f) h++;
        }
        return h;
    }

    static string RunTag()
    {
        string t = System.Environment.GetEnvironmentVariable("GB_RUNTAG");
        return string.IsNullOrEmpty(t) ? "yf" : t;
    }

    void Shot(string name)
    {
        try
        {
            int w = 1600, h = 900;
            var r2 = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = r2;
            cam.Render();
            cam.targetTexture = prev;
            RenderTexture.active = r2;
            var t2 = new Texture2D(w, h, TextureFormat.RGB24, false);
            t2.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t2.Apply();
            RenderTexture.active = null;
            string dir = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "shots");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), t2.EncodeToPNG());
            Object.Destroy(t2); r2.Release(); Object.Destroy(r2);
            L("出图 " + name);
        }
        catch (System.Exception e) { L("出图失败 " + e.Message); }
    }

}
