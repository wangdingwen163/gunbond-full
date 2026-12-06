// GUNBOND · 宣传照装置（KeyArtRig）
//   作用：在真实场景里「摆拍」一张能当商店主视觉的图 —— 把敌人围成圈、加三点光、
//         换成电影机位、超采样渲染出图。只在 GUNBOND_KEYART=1 时工作，正常游戏零影响。
//
// 环境变量：
//   GUNBOND_KEYART=1        总开关
//   GUNBOND_KEYART_DIR=...  输出目录（默认 <exe>/keyart）
//   GUNBOND_KEYART_W/H=3200/1800   渲染分辨率
//   GUNBOND_KEYART_WAIT=35  最多等多少秒让敌人聚起来（到 10 只就提前开拍）
//   GUNBOND_KEYART_LIGHT=1  加三点光（默认开）
//   GUNBOND_KEYART_RING=1   把敌人摆成包围圈（默认开）
//   GUNBOND_KEYART_QUIT=1   拍完退出（默认开）
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class KeyArtRig : MonoBehaviour
{
    static KeyArtRig inst;
    bool armed, ready, done, started, choseGun;
    float t0, tStart = -1f;   // 【S3·B17】删掉未使用的 shot（CS0414）
    string outDir;
    int W = 3200, H = 1800;
    float waitMax = 35f;
    bool addLight = true, ring = true, autoQuit = true;

    static int EnvInt(string k, int d)
    {
        string v = Environment.GetEnvironmentVariable(k);
        int r;
        return (!string.IsNullOrEmpty(v) && int.TryParse(v, out r)) ? r : d;
    }

    static float EnvFloat(string k, float d)
    {
        string v = Environment.GetEnvironmentVariable(k);
        float r;
        return (!string.IsNullOrEmpty(v) && float.TryParse(v, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out r)) ? r : d;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Environment.GetEnvironmentVariable("GUNBOND_KEYART") != "1") return;
        if (inst != null) return;
        var go = new GameObject("__KeyArtRig");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<KeyArtRig>();
        Debug.Log("[KEYART] armed");
    }

    void Start()
    {
        W = Mathf.Max(640, EnvInt("GUNBOND_KEYART_W", 3200));
        H = Mathf.Max(360, EnvInt("GUNBOND_KEYART_H", 1800));
        waitMax = EnvFloat("GUNBOND_KEYART_WAIT", 35f);
        addLight = EnvInt("GUNBOND_KEYART_LIGHT", 1) == 1;
        ring = EnvInt("GUNBOND_KEYART_RING", 1) == 1;
        autoQuit = EnvInt("GUNBOND_KEYART_QUIT", 1) == 1;
        outDir = Environment.GetEnvironmentVariable("GUNBOND_KEYART_DIR");
        if (string.IsNullOrEmpty(outDir))
            outDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "keyart");
        try { Directory.CreateDirectory(outDir); } catch { }
        Application.runInBackground = true;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        t0 = Time.realtimeSinceStartup;
        Debug.Log("[KEYART] " + W + "x" + H + " wait<=" + waitMax + "s dir=" + outDir);
    }

    GameObject Player()
    {
        GameObject p = null;
        try { p = GameObject.FindGameObjectWithTag("Player"); } catch { }
        return p;
    }

    List<EnemyHealth> Enemies()
    {
        var arr = UnityEngine.Object.FindObjectsOfType<EnemyHealth>();
        var list = new List<EnemyHealth>();
        for (int i = 0; i < arr.Length; i++)
            if (arr[i] != null && arr[i].gameObject.activeInHierarchy) list.Add(arr[i]);
        return list;
    }

    void HideAllUi()
    {
        var cans = UnityEngine.Object.FindObjectsOfType<Canvas>(true);
        int n = 0;
        for (int i = 0; i < cans.Length; i++)
            if (cans[i] != null && cans[i].isActiveAndEnabled) { cans[i].enabled = false; n++; }
        Debug.Log("[KEYART] 关掉 canvas " + n + "/" + cans.Length);
    }

    void AddLights(Vector3 focus)
    {
        if (!addLight) return;
        RenderSettings.ambientIntensity *= 0.55f;
        Add("KA_Key", new Color(1.00f, 0.86f, 0.62f), 9f, 16f, focus + new Vector3(-4.2f, 6.5f, -5.0f));
        Add("KA_Rim", new Color(0.52f, 0.74f, 1.00f), 15f, 15f, focus + new Vector3(3.8f, 3.4f, 4.8f));
        Add("KA_Rim2", new Color(0.62f, 0.80f, 1.00f), 11f, 13f, focus + new Vector3(-4.2f, 3.0f, 4.2f));
        Add("KA_Fill", new Color(0.85f, 0.90f, 1.00f), 3.2f, 18f, focus + new Vector3(0.5f, 8.5f, 1.0f));
        // 顶光：在焦点上打一个小光池，把主体从环境里抽出来
        var go = new GameObject("KA_Spot");
        var s = go.AddComponent<Light>();
        s.type = LightType.Spot;
        s.color = new Color(1.00f, 0.92f, 0.78f);
        s.intensity = 14f;
        s.range = 20f;
        s.spotAngle = 58f;
        s.shadows = LightShadows.Soft;
        s.shadowStrength = 0.65f;
        Vector3 heroAim = focus;
        var pl = Player();
        if (pl != null) heroAim = pl.transform.position;
        go.transform.position = heroAim + new Vector3(-0.6f, 7.6f, -1.4f);
        go.transform.LookAt(heroAim + new Vector3(0f, 0.5f, 0f));
        var pg = new GameObject("KA_Hero");
        var pl2 = pg.AddComponent<Light>();
        pl2.type = LightType.Point;
        pl2.color = new Color(1.0f, 0.78f, 0.52f);
        pl2.intensity = 5.0f;
        pl2.range = 6.5f;
        pg.transform.position = heroAim + new Vector3(0f, 2.6f, -0.8f);
        Debug.Log("[KEYART] 三点光 + 顶光已加");
    }

    void Add(string name, Color c, float intensity, float range, Vector3 pos)
    {
        var go = new GameObject(name);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        go.transform.position = pos;
    }

    void Ring(Vector3 focus, List<EnemyHealth> es)
    {
        if (!ring) return;
        int n = es.Count;
        float r = Mathf.Clamp(2.0f + n * 0.055f, 2.2f, 3.4f);
        for (int i = 0; i < n; i++)
        {
            float a = (i / (float)n) * Mathf.PI * 2f + 0.35f;
            float jitter = ((i % 3) - 1) * 0.22f;
            Vector3 p = focus + new Vector3(Mathf.Cos(a) * (r + jitter), 0f, Mathf.Sin(a) * (r + jitter));
            var tr = es[i].transform;
            tr.position = new Vector3(p.x, tr.position.y, p.z);
            Vector3 dir = focus - tr.position; dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) tr.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
        Debug.Log("[KEYART] 敌人围成圈 n=" + n + " r=" + r.ToString("F2"));
    }

    void Shoot(Camera cam, Vector3 focus, Vector3 offset, float fov, string name)
    {
        cam.transform.position = focus + offset;
        cam.transform.LookAt(focus + new Vector3(0f, 0.55f, 0f));
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;

        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = prev;
        rt.Release();
        UnityEngine.Object.Destroy(rt);

        string p = Path.Combine(outDir, name + ".png");
        try
        {
            File.WriteAllBytes(p, tex.EncodeToPNG());
            Debug.Log("[KEYART] wrote " + p);
        }
        catch (Exception e) { Debug.Log("[KEYART] write fail " + e.Message); }
        UnityEngine.Object.Destroy(tex);
    }

    void Update()
    {
        if (!armed) { armed = true; return; }
        if (done) return;

        float el = Time.realtimeSinceStartup - t0;
        if (el < 1.5f) return;

        var p = Player();
        if (p == null) return;

        if (!ready)
        {
            try { CoverUI.isOpen = false; } catch { }
            var gsu = UnityEngine.Object.FindObjectOfType<GunSelectUI>();
            if (gsu != null) { try { gsu.Hide(); } catch { } }
            try { DebugPanel.GodMode = true; } catch { }
            HideAllUi();
            // 没有玩家点击，必须直接调「跳过教程开始游戏」，否则永远停在封面
            try
            {
                var cu = UnityEngine.Object.FindObjectOfType<CoverUI>();
                if (cu != null)
                {
                    var m = typeof(CoverUI).GetMethod("StartGameSkipTutorial",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (m != null) { m.Invoke(cu, null); started = true; tStart = el; Debug.Log("[KEYART] 已调 StartGameSkipTutorial"); }
                    else Debug.Log("[KEYART] 找不到 StartGameSkipTutorial");
                }
                else Debug.Log("[KEYART] 找不到 CoverUI");
            }
            catch (Exception e) { Debug.Log("[KEYART] 开始失败 " + e.Message); }
            ready = true;
            Debug.Log("[KEYART] ready, 等敌人聚拢");
            return;
        }

        if (Time.timeScale == 0f) Time.timeScale = 1f;

        // 选枪页会拦住开波：定一把枪然后关掉它，LevelDirector 才会 StartRun
        if (started && !choseGun && el - tStart > 1.2f)
        {
            choseGun = true;
            try
            {
                var um = UpgradeManager.instance;
                if (um != null) um.selectedGun = EnvInt("GUNBOND_KEYART_GUN", 2);
            }
            catch (Exception e) { Debug.Log("[KEYART] 设枪失败 " + e.Message); }
            var g2 = UnityEngine.Object.FindObjectOfType<GunSelectUI>();
            if (g2 != null) { try { g2.Hide(); Debug.Log("[KEYART] 已关选枪页"); } catch (Exception e) { Debug.Log("[KEYART] " + e.Message); } }
            try { CoverUI.isOpen = false; } catch { }
        }

        var es = Enemies();
        if (es.Count == 0 && started && tStart < 0f) tStart = el;
        bool enough = es.Count >= 10;
        if (!enough && (tStart < 0f || el - tStart < waitMax)) return;

        // 定格
        Time.timeScale = 0f;
        var cam = Camera.main;
        if (cam == null) { Debug.Log("[KEYART] 没找到 Main Camera"); done = true; return; }
        var follow = cam.GetComponent<CameraFollow>();
        if (follow != null) follow.enabled = false;

        Vector3 focus = p.transform.position;
        focus.y = 0f;
        if (es.Count > 0)
        {
            Vector3 c = Vector3.zero;
            for (int i = 0; i < es.Count; i++) c += es[i].transform.position;
            c /= es.Count;
            focus = Vector3.Lerp(focus, new Vector3(c.x, 0f, c.z), 0.55f);
        }
        Debug.Log("[KEYART] 定格 敌人=" + es.Count + " focus=" + focus.ToString("F2"));

        Ring(focus, es);
        AddLights(focus);

        Shoot(cam, focus, new Vector3(0.0f, 5.4f, -6.6f), 30f, "keyart_A_hero");
        Shoot(cam, focus, new Vector3(-4.9f, 3.3f, -4.4f), 33f, "keyart_B_low");
        Shoot(cam, focus, new Vector3(6.6f, 3.5f, 1.4f), 34f, "keyart_C_side");
        Shoot(cam, focus, new Vector3(0.0f, 7.6f, -3.0f), 27f, "keyart_D_top");
        Shoot(cam, focus, new Vector3(2.8f, 2.6f, -5.2f), 36f, "keyart_E_push");
        // 更近的三档（主视觉用）
        Vector3 aim = p.transform.position + new Vector3(0f, 1.15f, 0f);
        Shoot(cam, aim, new Vector3(2.1f, 3.4f, -3.6f), 33f, "keyart_F_close");
        Shoot(cam, aim, new Vector3(0.7f, 3.9f, -4.2f), 31f, "keyart_G_hero2");
        Shoot(cam, aim, new Vector3(-2.5f, 3.5f, -3.8f), 33f, "keyart_H_threequarter");
        Shoot(cam, aim, new Vector3(1.4f, 4.6f, -5.2f), 30f, "keyart_I_wide");

        done = true;
        Debug.Log("[KEYART] 完成 5 张");
        if (autoQuit) Application.Quit();
    }
}
