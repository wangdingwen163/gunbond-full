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
/// </summary>
public class DevProbes : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBoot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_COLORPROBE") == null
            && System.Environment.GetEnvironmentVariable("GB_PARTICLEDUMP") == null
            && System.Environment.GetEnvironmentVariable("GB_BOSSSKIP") == null)
            return;
        var go = new GameObject("DevProbes");
        go.AddComponent<DevProbes>();
    }

    float t;
    bool colorDone, particleDone, bossDone;

    void Update()
    {
        t += Time.unscaledDeltaTime;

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

    // ---------------- 直通首领 ----------------
    void JumpToBoss()
    {
        LevelDirector ld = LevelDirector.instance;
        if (ld == null) { Debug.LogWarning("[BOSSSKIP] 找不到 LevelDirector"); return; }
        ld.DebugStartBossNow();
        Debug.Log("[BOSSSKIP] 已跳过全部波次 → 首领战");
    }
}
