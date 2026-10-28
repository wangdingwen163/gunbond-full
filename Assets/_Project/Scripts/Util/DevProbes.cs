using System.Collections.Generic;
using UnityEngine;

/// <summary>【2026-10-27】开发期探针（只在打包版里用环境变量开，默认全关）。
///
/// 三个入口，对应鼎文 2026-10-27 实机反馈里「我这边看不到/验不了」的三件事：
///   · `GB_COLORPROBE=1`  → 把运行时真实的 RenderSettings + 关键材质颜色打出来，
///     和 `_记录\P4-9_视觉冻结基线_20261024.md` 逐项对，判断「地面颜色是不是真变了」。
///   · `GB_PARTICLEDUMP=1` → 把所有敌人 prefab 上的受击粒子（HitParticles）位置/尺寸打出来，
///     定位「打中怪后地面出现闪光」到底是不是粒子贴地。
///   · `GB_BOSSSKIP=1`    → 跳过所有波次直接进首领战（30 秒验三阶段 / 处决窗口），
///     验完必须删掉或至少保证默认关闭。
///   · `GB_SHOTS=N`     → 每 2 秒把主相机渲染成 PNG（默认 20 张，写 <exe 同级>/shots/），
///     用于「砖缝透光」这类只能靠眼睛看的现场取证。
/// </summary>
public class DevProbes : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBoot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_COLORPROBE") == null
            && System.Environment.GetEnvironmentVariable("GB_PARTICLEDUMP") == null
            && System.Environment.GetEnvironmentVariable("GB_BOSSSKIP") == null
            && System.Environment.GetEnvironmentVariable("GB_SHOTS") == null
            && System.Environment.GetEnvironmentVariable("GB_SEAMTEST") == null)
            return;
        var go = new GameObject("DevProbes");
        go.AddComponent<DevProbes>();
    }

    float t;
    bool colorDone, particleDone, bossDone;

    // GB_SHOTS：按间隔抓主相机画面
    int shotsWanted = -1, shotsTaken;
    bool seamDone;
    float nextShotAt;

    void Update()
    {
        t += Time.unscaledDeltaTime;

        if (shotsWanted < 0)
        {
            shotsWanted = 0;
            string envS = System.Environment.GetEnvironmentVariable("GB_SHOTS");
            int v = 20;
            if (!string.IsNullOrEmpty(envS) && int.TryParse(envS, out v)) shotsWanted = Mathf.Clamp(v, 1, 200);
        }

        if (!colorDone && t > 2.5f)
        {
            colorDone = true;
            if (System.Environment.GetEnvironmentVariable("GB_COLORPROBE") != null) DumpColors();
        }

        if (!particleDone && t > 18f)
        {
            particleDone = true;
            if (System.Environment.GetEnvironmentVariable("GB_PARTICLEDUMP") != null) DumpHitParticles();
        }

        // GB_SHOTS：战斗开始后每 2 秒抓一张
        if (shotsWanted > 0 && Time.time > 3f && Time.time >= nextShotAt && shotsTaken < shotsWanted)
        {
            nextShotAt = Time.time + 2f;
            CaptureShot(shotsTaken);
            shotsTaken++;
        }

        if (!seamDone && t > 3f && System.Environment.GetEnvironmentVariable("GB_SEAMTEST") != null)
        {
            seamDone = true;
            StartCoroutine(SeamTest());
        }

        if (!bossDone && t > 1.5f)
        {
            bossDone = true;
            if (System.Environment.GetEnvironmentVariable("GB_BOSSSKIP") != null) JumpToBoss();
        }
    }

    // ---------------- 颜色 ----------------
    void DumpColors()
    {
        Debug.Log("===== [COLOR] 运行时场景颜色（对照 P4-9 冻结基线）=====");
        Debug.Log("[COLOR] ambientMode=" + RenderSettings.ambientMode
            + " ambientLight=" + RenderSettings.ambientLight.ToString("F3")
            + " ambientIntensity=" + RenderSettings.ambientIntensity.ToString("F3"));
        Debug.Log("[COLOR] ambientSky=" + RenderSettings.ambientSkyColor.ToString("F3")
            + " equator=" + RenderSettings.ambientEquatorColor.ToString("F3")
            + " ground=" + RenderSettings.ambientGroundColor.ToString("F3"));
        Debug.Log("[COLOR] fog=" + RenderSettings.fog
            + " fogMode=" + RenderSettings.fogMode
            + " fogColor=" + RenderSettings.fogColor.ToString("F3")
            + " density=" + RenderSettings.fogDensity.ToString("F4"));
        Debug.Log("[COLOR] skybox=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "<null>"));

        // 关键材质：地面 + 若干建筑（按名字挑，找不到就报缺）
        string[] want = { "M_Tile_Dark", "M_Tile", "M_Wall", "M_Rock", "M_Building" };
        Material[] all = Resources.FindObjectsOfTypeAll<Material>();
        int hit = 0;
        for (int i = 0; i < all.Length; i++)
        {
            Material m = all[i];
            if (m == null || m.shader == null) continue;
            string nm = m.name;
            bool match = false;
            for (int k = 0; k < want.Length; k++) if (nm.StartsWith(want[k])) { match = true; break; }
            if (!match) continue;
            hit++;
            string col = m.HasProperty("_Color") ? m.color.ToString("F3") : "-";
            string baseCol = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString("F3") : "-";
            string gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness").ToString("F3") : "-";
            string smooth = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness").ToString("F3") : "-";
            Debug.Log("[COLOR] mat " + nm + " shader=" + m.shader.name
                + " _Color=" + col + " _BaseColor=" + baseCol
                + " gloss=" + gloss + " smooth=" + smooth);
        }
        Debug.Log("[COLOR] 关键材质命中 = " + hit + " 个（地面应为 M_Tile_Dark，基线 _Color=0.400,0.380,0.420 smooth=0.100）");
    }

    // ---------------- 受击粒子 ----------------
    void DumpHitParticles()
    {
        Debug.Log("===== [PARTICLE] 敌人受击粒子位置（世界 y 越低越像「地面闪光」）=====");
        EnemyHealth[] all = Object.FindObjectsOfType<EnemyHealth>();
        var seen = new HashSet<string>();
        for (int i = 0; i < all.Length; i++)
        {
            EnemyHealth e = all[i];
            if (e == null) continue;
            string key = e.gameObject.name.Replace("(Clone)", "");
            if (seen.Contains(key)) continue;
            seen.Add(key);

            ParticleSystem[] pss = e.GetComponentsInChildren<ParticleSystem>(true);
            if (pss.Length == 0) { Debug.Log("[PARTICLE] " + key + " 无粒子"); continue; }
            for (int k = 0; k < pss.Length; k++)
            {
                ParticleSystem ps = pss[k];
                if (ps == null) continue;
                var main = ps.main;
                Vector3 wp = ps.transform.position;
                string shape = "-";
                var sh = ps.shape;
                if (sh.enabled) shape = sh.shapeType.ToString();
                Debug.Log("[PARTICLE] " + key + " / " + ps.name
                    + " 局部pos=" + ps.transform.localPosition.ToString("F2")
                    + " 世界y=" + wp.y.ToString("F2")
                    + " 局部scale=" + ps.transform.localScale.ToString("F2")
                    + " 形状=" + shape
                    + " 播放=" + ps.isPlaying);
            }
        }
    }

    // ---------------- 地缝发光对照实验 ----------------
    /// <summary>拍两张图：A=原样，B=关掉 Fill 光。用来判定「砖缝亮线」是
    ///   ① 底板颜色透出（A/B 都有）还是 ② 竖直面被 Fill 光照亮（B 会变暗）。</summary>
    System.Collections.IEnumerator SeamTest()
    {
        yield return new WaitForSeconds(0.5f);
        GameObject fill = GameObject.Find("GUNBOND_FillLight");
        Light[] lights = Object.FindObjectsOfType<Light>();
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].name.ToLower().Contains("fill")) fill = lights[i].gameObject;
        }
        Debug.Log("[SEAMTEST] Fill 光对象 = " + (fill != null ? fill.name : "<未找到>")
            + " | 场景灯光数 = " + lights.Length);
        CaptureShot(90);                       // A：原样
        yield return new WaitForSeconds(0.3f);

        // B：关掉「填缝面」——若砖缝亮度不变，说明亮线根本不是从底部透出来的
        GameObject seam = GameObject.Find("FloorSeamFill");
        Debug.Log("[SEAMTEST] 填缝面 = " + (seam != null ? seam.name : "<未找到>"));
        if (seam != null) seam.SetActive(false);
        yield return new WaitForSeconds(0.15f);
        CaptureShot(91);
        yield return new WaitForSeconds(0.15f);
        if (seam != null) seam.SetActive(true);

        // C：环境光强度归零 —— 判定亮线是不是 ambient 打出来的
        float amb0 = RenderSettings.ambientIntensity;
        RenderSettings.ambientIntensity = 0f;
        yield return new WaitForSeconds(0.15f);
        CaptureShot(92);
        yield return new WaitForSeconds(0.15f);
        RenderSettings.ambientIntensity = amb0;

        // D：关 Fill 光
        if (fill != null) fill.SetActive(false);
        yield return new WaitForSeconds(0.15f);
        CaptureShot(93);
        yield return new WaitForSeconds(0.15f);
        if (fill != null) fill.SetActive(true);

        // E：关后处理（Bloom 会把亮部光晕渗进暗缝 → 判「缝隙亮线是不是 bloom」）
        Camera cam = Camera.main;
        PostFxCamera fx = cam != null ? cam.GetComponent<PostFxCamera>() : null;
        Debug.Log("[SEAMTEST] PostFxCamera = " + (fx != null ? ("有 enabled=" + fx.enabled) : "<无>"));
        if (fx != null)
        {
            fx.enabled = false;
            yield return new WaitForSeconds(0.15f);
            CaptureShot(94);
            yield return new WaitForSeconds(0.15f);
            fx.enabled = true;
        }
        Debug.Log("[SEAMTEST] 全部恢复");
    }
    // ---------------- 抓图 ----------------
    /// <summary>把主相机渲染到 RT 再存 PNG（batchmode 里 ScreenCapture 常拿不到画面）。</summary>
    void CaptureShot(int idx)
    {
        try
        {
            Camera cam = Camera.main;
            if (cam == null) { Debug.LogWarning("[SHOT] 没有 Camera.main"); return; }

            int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;

            string dir = System.IO.Path.Combine(
                System.IO.Directory.GetParent(Application.dataPath).FullName, "shots");
            System.IO.Directory.CreateDirectory(dir);
            string path = System.IO.Path.Combine(dir, "shot_" + idx.ToString("00") + ".png");
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);

            Vector3 p = cam.transform.position;
            Debug.Log("[SHOT] " + path + "  t=" + Time.time.ToString("F1") + "  敌人="
                + Object.FindObjectsOfType<EnemyHealth>().Length);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[SHOT] 抓图失败：" + e.Message);
        }
    }
    // ---------------- 直通首领 ----------------
    void JumpToBoss()
    {
        LevelDirector ld = LevelDirector.instance;
        if (ld == null) { Debug.LogWarning("[BOSSSKIP] 找不到 LevelDirector"); return; }
        ld.DebugStartBossNow();
        Debug.Log("[BOSSSKIP] 已跳过全部波次 → 首领战");
    }
}
