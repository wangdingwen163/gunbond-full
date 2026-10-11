// P2.5-74b S4-1：把自制爆炸/碎片放到真场景里「按指定时刻冻结」出实拍（只读，不存盘）
using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_S4_FxShot
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\fx";

    [MenuItem("Tools/GUNBOND/P2.5-74b 自制特效实拍", false, 88)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var pl = GameObject.FindGameObjectWithTag("Player");
        Vector3 center = pl.transform.position + pl.transform.forward * 3.2f;

        var expPrefab = Resources.Load<GameObject>("GUNBOND/FX/FX_Explosion");
        var debPrefab = Resources.Load<GameObject>("GUNBOND/FX/FX_KillDebris");
        sb.AppendLine("== S4-1 自制特效实拍 ==");
        sb.AppendLine("FX_Explosion=" + (expPrefab != null) + "  FX_KillDebris=" + (debPrefab != null));
        if (expPrefab == null || debPrefab == null) { Debug.LogError("[S4-1b] 缺 prefab"); return; }

        foreach (var s in expPrefab.GetComponentsInChildren<ParticleSystem>(true))
            sb.AppendLine("  爆炸子件 " + s.name + "  duration=" + s.main.duration.ToString("F2")
                + "  lifetimeMax=" + s.main.startLifetime.constantMax.ToString("F2")
                + "  mat=" + (s.GetComponent<ParticleSystemRenderer>().sharedMaterial != null ? s.GetComponent<ParticleSystemRenderer>().sharedMaterial.name : "null"));
        foreach (var s in debPrefab.GetComponentsInChildren<ParticleSystem>(true))
            sb.AppendLine("  碎片子件 " + s.name + "  renderMode=" + s.GetComponent<ParticleSystemRenderer>().renderMode);

        // 基线：什么都不放
        Shot(null, null, center, 0f, "Y0_基线_无特效");
        // 只有爆炸（三个时刻）
        float[] times = { 0.07f, 0.20f, 0.50f };
        for (int i = 0; i < times.Length; i++)
            Shot(expPrefab, null, center + Vector3.up * 0.9f, times[i], "W" + (i + 1) + "_仅爆炸_t" + times[i].ToString("F2"));
        // 只有碎片
        Shot(null, debPrefab, center + Vector3.up * 0.4f, 0.16f, "W4_仅碎片_t0.16");
        // 游戏机位 + 两者
        Shot(expPrefab, debPrefab, center + Vector3.up * 0.9f, 0.12f, "W5_游戏机位_t0.12");

        // 隔离渲染：纯黑底 + 近距离，单看粒子有没有画出来
        Iso(expPrefab, center + Vector3.up * 1.2f, 0.06f, "Z1_隔离_爆炸t0.06");
        Iso(expPrefab, center + Vector3.up * 1.2f, 0.25f, "Z2_隔离_爆炸t0.25");
        Iso(debPrefab, center + Vector3.up * 1.2f, 0.16f, "Z3_隔离_碎片t0.16");

        EditorSceneManager.MarkSceneDirty(scene);   // 不存盘：只是让编辑器不提示
        File.WriteAllText(Path.Combine(OutDir, "fxshot.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[S4-1b] DONE");
    }

    static void Shot(GameObject expPrefab, GameObject debPrefab, Vector3 pos, float t, string tag)
    {
        GameObject exp = expPrefab != null ? Object.Instantiate(expPrefab, pos, Quaternion.identity) : null;
        GameObject deb = debPrefab != null ? Object.Instantiate(debPrefab, pos + new Vector3(0f, 0.2f, 0f), Quaternion.identity) : null;

        if (exp != null) Advance(exp, t);
        if (deb != null) Advance(deb, t);

        // 相机：跟游戏同俯角，拉近
        var pl = GameObject.FindGameObjectWithTag("Player");
        Vector3 camPos = pos + new Vector3(1f, 15f, -22f) * 0.16f;
        var go = new GameObject("FxShotCam");
        var c = go.AddComponent<Camera>();
        c.transform.position = camPos;
        c.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
        c.fieldOfView = 55f;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.08f, 0.08f, 0.10f);
        c.nearClipPlane = 0.05f; c.farClipPlane = 400f; c.cullingMask = -1; c.allowHDR = false;
        if (tag.StartsWith("W5")) { c.transform.position = pos + new Vector3(1f, 15f, -22f); c.fieldOfView = 60f; }

        int W = 1100, H = 800;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, tag + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);

        if (exp != null) Object.DestroyImmediate(exp);
        if (deb != null) Object.DestroyImmediate(deb);
    }

    static void Iso(GameObject prefab, Vector3 pos, float t, string tag)
    {
        var go = Object.Instantiate(prefab, pos, Quaternion.identity);
        // 只留粒子：关掉 Light / Renderer（这样测的就纯粹是粒子）
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Clear(true);
            ps.Simulate(t, false, true);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            var m = r.sharedMaterial;
            Debug.Log("[S4-1b-iso] " + ps.name + " t=" + t.ToString("F2") + " n=" + ps.particleCount
                + " tex=" + (m != null ? (m.GetTexture("_MainTex") != null ? m.GetTexture("_MainTex").name : "NULL") : "noMat")
                + " 材质渲染队列=" + (m != null ? m.renderQueue.ToString() : "-")
                + " bounds=" + r.bounds.size.ToString("F2"));
        }
        bool hasLight = false;
        foreach (var l in go.GetComponentsInChildren<Light>(true)) { l.enabled = false; hasLight = true; }

        var camGo = new GameObject("IsoCam");
        var c = camGo.AddComponent<Camera>();
        c.transform.position = pos + new Vector3(0.9f, 0.7f, -4.0f);
        c.transform.rotation = Quaternion.LookRotation(pos - c.transform.position);
        c.fieldOfView = 50f; c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0f, 0f, 0f);
        c.nearClipPlane = 0.05f; c.farClipPlane = 100f; c.cullingMask = -1; c.allowHDR = false;

        int W = 900, H = 900;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, tag + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo);

        var px = tex; // 已销毁，仅占位
        Object.DestroyImmediate(go);
    }

    /// <summary>把整棵 prefab 的粒子推进到 t 秒，并把 FxPulse / FxLightPulse 手动摆到对应状态（编辑器里 Update 不跑）</summary>
    static void Advance(GameObject root, float t)
    {
        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Clear(true);
            ps.Simulate(t, false, true);
            Debug.Log("[S4-1b] " + root.name + "/" + ps.name + "  t=" + t.ToString("F2")
                + "  particleCount=" + ps.particleCount + "  isPlaying=" + ps.isPlaying
                + "  startSize=" + ps.main.startSize.constant + "  mat=" +
                (ps.GetComponent<ParticleSystemRenderer>().sharedMaterial != null ? ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.name : "null")
                + "  shader=" + (ps.GetComponent<ParticleSystemRenderer>().sharedMaterial != null && ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader != null ? ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.name : "null")
                + "  color=" + ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.GetColor("_TintColor"));
        }
        foreach (var p in root.GetComponentsInChildren<FxPulse>(true))
        {
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, p.life));
            p.transform.localScale = Vector3.Lerp(p.fromScale, p.toScale, k);
            var r = p.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null)
            {
                Color c = Color.Lerp(p.fromColor, p.toColor, k);
                var m = r.sharedMaterial;
                if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c); else m.color = c;
            }
        }
        foreach (var l in root.GetComponentsInChildren<FxLightPulse>(true))
        {
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, l.life));
            var lt = l.GetComponent<Light>();
            if (lt != null) lt.intensity = l.peakIntensity * (1f - k) * (1f - k);
        }
    }
}
