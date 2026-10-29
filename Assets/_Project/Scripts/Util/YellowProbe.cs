using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>【2026-10-30】只读排查探针：`GB_YELLOWTEST=1`
///
/// 目的：鼎文说的「地上圆的黄色的 + 地缝里黄色」三天没定位。这里用**分组隐藏法**：
///   同一机位、同一帧，逐组把东西关掉再拍一张。黄色在哪一组消失，它就是元凶。
/// 不改玩法、不删对象，只临时 SetActive(false) 再恢复。
/// </summary>
public class YellowProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_YELLOWTEST") == null) return;
        var go = new GameObject("YellowProbe");
        go.AddComponent<YellowProbe>();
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
            Debug.Log("[YELLOW] 出图 " + name);
        }
        catch (System.Exception e) { Debug.LogWarning("[YELLOW] 出图失败 " + e.Message); }
    }

    IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(4f);
        Time.timeScale = 1f;

        // 【2026-10-30】自动开局：探针自己点「开始」（跳过教学），进入真实战斗后再抓图
        var cover = Object.FindObjectOfType<CoverUI>(true);
        if (cover != null)
        {
            cover.StartGameSkipTutorial();
            Debug.Log("[YELLOW] 已调用 StartGameSkipTutorial");
        }
        else Debug.LogWarning("[YELLOW] 找不到 CoverUI");

        // 等真正有怪（最多 40 秒）
        float waited = 0f;
        while (waited < 40f && Object.FindObjectOfType<EnemyHealth>() == null)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            waited += 0.5f;
        }
        Debug.Log("[YELLOW] 等到怪 = " + (Object.FindObjectOfType<EnemyHealth>() != null) + " 用时 " + waited.ToString("F1") + "s");
        yield return new WaitForSecondsRealtime(1.5f);

        Camera cam = Camera.main;
        if (cam == null) yield break;
        var follow = cam.GetComponent<CameraFollow>();
        bool followOn = follow != null && follow.enabled;
        if (follow != null) follow.enabled = false;

        Vector3 pos = cam.transform.position;
        Quaternion rot = cam.transform.rotation;
        float fov = cam.fieldOfView;

        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        Debug.Log("[YELLOW] 场景渲染器总数 " + all.Length);

        // 分组规则
        var groups = new List<KeyValuePair<string, System.Func<Renderer, bool>>>();
        groups.Add(new KeyValuePair<string, System.Func<Renderer, bool>>("1_粒子", r => r is ParticleSystemRenderer));
        groups.Add(new KeyValuePair<string, System.Func<Renderer, bool>>("2_掉落物",
            r => { string n = r.gameObject.name.ToLowerInvariant(); return n.Contains("drop") || n.Contains("heart") || n.Contains("loot"); }));
        groups.Add(new KeyValuePair<string, System.Func<Renderer, bool>>("3_地洞Den",
            r => { string n = r.gameObject.name.ToLowerInvariant(); return n.Contains("den") || n.Contains("entrancefx"); }));
        groups.Add(new KeyValuePair<string, System.Func<Renderer, bool>>("4_光环",
            r => r.gameObject.name.ToLowerInvariant().Contains("ring")));
        groups.Add(new KeyValuePair<string, System.Func<Renderer, bool>>("5_地砖",
            r => r.sharedMaterial != null && r.sharedMaterial.name == "M_Tile_Dark"));

        yield return null;
        Shot("y_00_base", 1280, 720);

        foreach (var g in groups)
        {
            var hid = new List<GameObject>();
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null || !r.enabled) continue;
                if (!g.Value(r)) continue;
                r.enabled = false;          // 只关渲染，不关逻辑
                hid.Add(null);
            }
            yield return null;
            Shot("y_" + g.Key, 1280, 720);
            Debug.Log("[YELLOW] 组 " + g.Key + " 隐藏渲染器 " + hid.Count + " 个");
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                if (!g.Value(r)) continue;
                r.enabled = true;
            }
            yield return null;
        }

        cam.transform.position = pos;
        cam.transform.rotation = rot;
        cam.fieldOfView = fov;
        if (follow != null) follow.enabled = followOn;
        Debug.Log("===== [YELLOW] 结束 =====");
    }
}
