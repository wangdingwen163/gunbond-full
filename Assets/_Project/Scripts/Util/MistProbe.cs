using System.Collections;
using UnityEngine;

/// <summary>【2026-10-29】自证探针（默认关闭，`GB_MISTTEST=1` 才跑）。
///
/// 目的：在**固定机位**复现「从地里钻出来的怪（Mist 登场）脚下冒光」，出一组时间序列图，
/// 用来量「地面亮度」在改前 / 改后的变化 —— 不需要鼎文本人去打一局。
///
/// 做法：找场景里的 EnemySpawner 拿兔子 prefab，在左侧固定点 Instantiate，然后
/// 按和 EnemySpawner.Spawn() **完全相同的路径**调 EnemyEntrance.Begin(Mist)。
/// 不碰玩法、不改数值，只造一只怪 + 拍 4 帧。
/// </summary>
public class MistProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_MISTTEST") == null) return;
        var go = new GameObject("MistProbe");
        go.AddComponent<MistProbe>();
    }

    void Start() { StartCoroutine(Run()); }

    static void Shot(string name, int w, int h)
    {
        try
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = cam.targetTexture;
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
            Debug.Log("[MISTTEST] 出图 " + name);
        }
        catch (System.Exception e) { Debug.LogWarning("[MISTTEST] 出图失败 " + e.Message); }
    }

    IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(4f);
        Time.timeScale = 1f;

        Camera cam = Camera.main;
        if (cam == null) { Debug.LogWarning("[MISTTEST] 没相机"); yield break; }

        // 【2026-10-29】GB_MISTSTYLE 选登场方式：1=Burst 破土（左刷怪点 -20.5,12.5）3=Mist 雾现（后刷怪点 0,32）
        int styleN = 1;
        string envStyle = System.Environment.GetEnvironmentVariable("GB_MISTSTYLE");
        if (!string.IsNullOrEmpty(envStyle)) int.TryParse(envStyle, out styleN);
        EntranceStyle style = (EntranceStyle)styleN;

        Vector3 spawn = (style == EntranceStyle.Burst)
            ? new Vector3(-20.5f, 0f, 12.5f)
            : new Vector3(0f, 0f, 32f);
        spawn.y = GroundLevel.Top(spawn);
        Debug.Log("[MISTTEST] 登场方式=" + style + " 刷怪点=(" + spawn.x + "," + spawn.z + ")");

        Vector3 p0 = cam.transform.position;
        Quaternion q0 = cam.transform.rotation;
        float f0 = cam.fieldOfView;
        var follow = cam.GetComponent<CameraFollow>();
        bool followOn = follow != null && follow.enabled;
        if (follow != null) follow.enabled = false;

        cam.transform.position = new Vector3(spawn.x, 15f, spawn.z - 18f);
        cam.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
        cam.fieldOfView = 60f;
        yield return null;

        Vector3 sp = cam.WorldToScreenPoint(spawn + Vector3.up * 0.25f);
        Debug.Log("[MISTTEST] 刷怪点=(" + spawn.x.ToString("F2") + "," + spawn.y.ToString("F3") + "," + spawn.z.ToString("F2")
            + ") 屏幕=(" + sp.x.ToString("F0") + "," + sp.y.ToString("F0") + ") 图像高 720");

        Shot("mist_pre", 1280, 720);
        yield return null;

        GameObject prefab = null;
        EnemySpawner[] sps = Object.FindObjectsOfType<EnemySpawner>(true);
        for (int i = 0; i < sps.Length; i++)
            if (sps[i] != null && sps[i].enemy != null) { prefab = sps[i].enemy; break; }
        Debug.Log("[MISTTEST] 刷怪点组件=" + sps.Length + " 兔子prefab=" + (prefab != null ? prefab.name : "无"));
        if (prefab == null) { Restore(cam, p0, q0, f0, follow, followOn); yield break; }

        var mob = Instantiate(prefab, spawn, Quaternion.identity);
        mob.name = "MistTestMob";
        var en = mob.GetComponent<EnemyEntrance>();
        if (en == null) en = mob.AddComponent<EnemyEntrance>();
        en.duration = 0.75f;
        en.riseDepth = 1.0f;
        en.Begin(style);

        float[] marks = { 0.25f, 0.70f, 1.30f, 2.20f };
        string[] names = { "mist_t025", "mist_t070", "mist_t130", "mist_t220" };
        float t0 = Time.realtimeSinceStartup;
        for (int i = 0; i < marks.Length; i++)
        {
            float wait = marks[i] - (Time.realtimeSinceStartup - t0);
            if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
            Shot(names[i], 1280, 720);

            Light[] ls = Object.FindObjectsOfType<Light>();
            int cnt = 0;
            for (int k = 0; k < ls.Length; k++)
            {
                Light L = ls[k];
                if (L == null || L.type != LightType.Point || !L.enabled) continue;
                float d = Vector3.Distance(L.transform.position, spawn);
                if (d > 8f) continue;
                cnt++;
                Debug.Log("[MISTTEST] t=" + marks[i].ToString("F2") + " 点光 " + L.gameObject.name
                    + " d=" + d.ToString("F2") + " range=" + L.range.ToString("F1")
                    + " intensity=" + L.intensity.ToString("F2")
                    + " color=" + ColorUtility.ToHtmlStringRGB(L.color));
            }
            ParticleSystem[] pss = Object.FindObjectsOfType<ParticleSystem>();
            int psn = 0;
            for (int k = 0; k < pss.Length; k++)
                if (pss[k] != null && Vector3.Distance(pss[k].transform.position, spawn) < 6f) psn++;
            Debug.Log("[MISTTEST] t=" + marks[i].ToString("F2") + " 附近点光=" + cnt + " 粒子系统=" + psn);
        }

        if (mob != null) Destroy(mob);
        Restore(cam, p0, q0, f0, follow, followOn);
        Debug.Log("===== [MISTTEST] 结束 =====");
    }

    void Restore(Camera cam, Vector3 p0, Quaternion q0, float f0, CameraFollow f, bool on)
    {
        cam.transform.position = p0;
        cam.transform.rotation = q0;
        cam.fieldOfView = f0;
        if (f != null) f.enabled = on;
    }
}
