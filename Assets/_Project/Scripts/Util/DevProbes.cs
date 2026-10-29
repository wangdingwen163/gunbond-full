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
            && System.Environment.GetEnvironmentVariable("GB_SEAMTEST") == null
            && System.Environment.GetEnvironmentVariable("GB_BLOOMTEST") == null
            && System.Environment.GetEnvironmentVariable("GB_MATTETEST") == null
            && System.Environment.GetEnvironmentVariable("GB_RAYPROBE") == null
            && System.Environment.GetEnvironmentVariable("GB_HIDETEST") == null
            && System.Environment.GetEnvironmentVariable("GB_SEAMRAY") == null
            && System.Environment.GetEnvironmentVariable("GB_FLOORDUMP") == null
            && System.Environment.GetEnvironmentVariable("GB_TILECAM") == null
            && System.Environment.GetEnvironmentVariable("GB_RINGPROBE") == null
            && System.Environment.GetEnvironmentVariable("GB_BURIED") == null
            && System.Environment.GetEnvironmentVariable("GB_GOLDPROBE") == null
            && System.Environment.GetEnvironmentVariable("GB_ELITEPROBE") == null
            && System.Environment.GetEnvironmentVariable("GB_GOLDABLATE") == null
            && System.Environment.GetEnvironmentVariable("GB_RINGAUDIT") == null)
            return;
        var go = new GameObject("DevProbes");
        go.AddComponent<DevProbes>();
    }

    float t;
    bool colorDone, particleDone, bossDone;

    // GB_SHOTS：按间隔抓主相机画面
    int shotsWanted = -1, shotsTaken;
    bool seamDone;
    bool bloomDone;
    bool matteDone;
    bool rayDone;
    bool hideDone;
    bool seamRayDone;
    bool floorDumpDone;
    bool auditDone;
    bool tileCamDone;
    bool ringProbeDone;
    int ringShotIdx = -1;
    bool buriedDone;
    bool goldDone;
    int eliteProbeIdx = -1;
    int goldAblIdx = -1;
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

        if (System.Environment.GetEnvironmentVariable("GB_GOLDABLATE") != null && t > 28f)
        {
            int kk = Mathf.FloorToInt((t - 28f) / 12f);
            if (kk > goldAblIdx && kk < 3) { goldAblIdx = kk; GoldAblate(); }
        }

        if (System.Environment.GetEnvironmentVariable("GB_ELITEPROBE") != null && t > 10f && t < 62f)
        {
            int k = Mathf.FloorToInt((t - 10f) / 5f);
            if (k > eliteProbeIdx) { eliteProbeIdx = k; EliteRingProbe(); CaptureShot(200 + k); }
        }

        if (!goldDone && t > 26f && System.Environment.GetEnvironmentVariable("GB_GOLDPROBE") != null)
        {
            goldDone = true;
            GoldProbe();
        }

        if (!buriedDone && t > 26f && System.Environment.GetEnvironmentVariable("GB_BURIED") != null)
        {
            buriedDone = true;
            BuriedDump();
        }

        if (System.Environment.GetEnvironmentVariable("GB_RINGPROBE") != null)
        {
            if (!ringProbeDone && t > 7f) { ringProbeDone = true; RingProbe(); }
            else if (ringProbeDone && t > 16f)
            {
                int k = Mathf.FloorToInt((t - 16f) / 4f);
                if (k > ringShotIdx && k < 8)
                {
                    ringShotIdx = k;
                    if (k == 2) RingProbe();
                    CaptureShot(120 + k);
                }
            }
        }

        if (!tileCamDone && t > 6f && System.Environment.GetEnvironmentVariable("GB_TILECAM") != null)
        {
            tileCamDone = true;
            StartCoroutine(TileCam());
        }

        if (!floorDumpDone && t > 5f && System.Environment.GetEnvironmentVariable("GB_FLOORDUMP") != null)
        {
            floorDumpDone = true;
            FloorDump();
        }

        if (!auditDone && t > 5.5f && System.Environment.GetEnvironmentVariable("GB_RINGAUDIT") != null)
        {
            auditDone = true;
            StartCoroutine(RingAuditCo());
        }

        if (!seamRayDone && t > 6f && System.Environment.GetEnvironmentVariable("GB_SEAMRAY") != null)
        {
            seamRayDone = true;
            RayAtSeam();
        }

        if (!hideDone && t > 4f && System.Environment.GetEnvironmentVariable("GB_HIDETEST") != null)
        {
            hideDone = true;
            StartCoroutine(HideTest());
        }

        if (!rayDone && t > 4f && System.Environment.GetEnvironmentVariable("GB_RAYPROBE") != null)
        {
            rayDone = true;
            RayProbe();
        }

        if (!matteDone && t > 4f && System.Environment.GetEnvironmentVariable("GB_MATTETEST") != null)
        {
            matteDone = true;
            StartCoroutine(MatteTest());
        }

        if (!bloomDone && t > 4f && System.Environment.GetEnvironmentVariable("GB_BLOOMTEST") != null)
        {
            bloomDone = true;
            StartCoroutine(BloomTest());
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

    // ---------------- Bloom 阈值曲线 ----------------
    /// <summary>同一个机位，依次把 Bloom 阈值设成 1.10 / 1.60 / 2.00 / 2.60 各拍一张。
    ///   目标：找到「砖缝亮线 = 0，但枪口火/命中火花仍有光晕」的分界点。</summary>
    System.Collections.IEnumerator BloomTest()
    {
        Camera cam = Camera.main;
        PostFxCamera fx = cam != null ? cam.GetComponent<PostFxCamera>() : null;
        if (fx == null) { Debug.LogWarning("[BLOOMTEST] 没有 PostFxCamera"); yield break; }

        float thr0 = fx.threshold, str0 = fx.bloomStrength;
        Debug.Log("[BLOOMTEST] 原始 threshold=" + thr0.ToString("F2") + " strength=" + str0.ToString("F2"));
        float[] list = new float[] { 1.10f, 1.60f, 2.00f, 2.60f };
        for (int i = 0; i < list.Length; i++)
        {
            fx.threshold = list[i];
            yield return new WaitForSeconds(0.25f);
            CaptureShot(70 + i);
            Debug.Log("[BLOOMTEST] threshold=" + list[i].ToString("F2") + " 已拍 shot_" + (70 + i));
        }
        fx.threshold = thr0;
        fx.bloomStrength = str0;
        Debug.Log("[BLOOMTEST] 已还原");
    }
    // ---------------- 金色像素消融测试：到底是哪一类对象画的金色 ----------------
    int CountGoldPx()
    {
        Camera cam = Camera.main;
        if (cam == null) return -1;
        int w = 1280, h = 720;
        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture prev = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        Color32[] px = tex.GetPixels32();
        int n = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 c = px[y * w + x];
                int r = c.r, g = c.g, b = c.b;
                if (r > 150 && g > 110 && b < 95 && r - b > 60) n++;
            }
        Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        return n;
    }

    void GoldAblate()
    {
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        Debug.Log("[GABL] 基线金色像素=" + CountGoldPx());

        // 分组：名字含 Ring / 粒子 / 名字含 Disc 或 Cylinder / 名字含 Drop 或 Loot
        TestGroup(all, "名字含 Ring", r => r.gameObject.name.ToLower().Contains("ring"));
        TestGroup(all, "所有粒子", r => r is ParticleSystemRenderer);
        TestGroup(all, "名字含 Disc/Cylinder", r =>
        {
            string n = r.gameObject.name.ToLower();
            return n.Contains("disc") || n.Contains("cylinder");
        });
        TestGroup(all, "名字含 Drop/Loot/Material", r =>
        {
            string n = r.gameObject.name.ToLower();
            return n.Contains("drop") || n.Contains("loot") || n.Contains("material");
        });
        TestGroup(all, "名字含 Ring 或 Disc 或 Drop", r =>
        {
            string n = r.gameObject.name.ToLower();
            return n.Contains("ring") || n.Contains("disc") || n.Contains("drop");
        });
        Debug.Log("[GABL] 完成");
    }

    void TestGroup(Renderer[] all, string label, System.Func<Renderer, bool> pred)
    {
        var hid = new System.Collections.Generic.List<Renderer>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || !r.enabled) continue;
            if (!pred(r)) continue;
            r.enabled = false; hid.Add(r);
        }
        int n = hid.Count > 0 ? CountGoldPx() : -2;
        for (int i = 0; i < hid.Count; i++) if (hid[i] != null) hid[i].enabled = true;
        Debug.Log("[GABL] 隐藏「" + label + "」" + hid.Count + " 个 → 金色像素=" + (n < 0 ? "跳过" : n.ToString()));
    }
    // ---------------- 精英金环：世界高度 vs 地板顶面 ----------------
    void EliteRingProbe()
    {
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        int n = 0;
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null) continue;
            string nm = r.gameObject.name;
            if (!nm.Contains("Captain") && !nm.Contains("Elite")) continue;
            Transform par = r.transform.parent;
            float floorTop = GroundLevel.Top(r.transform.position);
            Debug.Log("[ERING] " + nm + " worldY=" + r.transform.position.y.ToString("F3")
                + " localY=" + r.transform.localPosition.y.ToString("F3")
                + " 父=" + (par != null ? par.name : "-")
                + " 父Y=" + (par != null ? par.position.y.ToString("F3") : "-")
                + " 父缩放=" + (par != null ? par.lossyScale.x.ToString("F3") : "-")
                + " 地板顶面(圆心)=" + floorTop.ToString("F3") + " 半径内最高=" + GroundLevel.TopWithin(r.transform.position, r.bounds.extents.x).ToString("F3")
                + " 世界半径=" + (r.bounds.size.x / 2f).ToString("F2")
                + (r.transform.position.y > floorTop ? "  ✓在面上" : "  ✗在面下")
                + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-"));
            n++;
        }
        Debug.Log("[ERING] 环对象共 " + n + " 个");
    }
    // ---------------- 金色像素是谁画的（按投影包围盒反查）----------------
    void GoldProbe()
    {
        Camera cam = Camera.main;
        if (cam == null) { Debug.LogWarning("[GOLD] 没相机"); return; }
        int w = 1280, h = 720;
        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture prev = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        Color32[] px = tex.GetPixels32();

        var gold = new System.Collections.Generic.List<Vector2>();
        for (int y = 320; y < h; y += 2)
            for (int x = 0; x < w; x += 2)
            {
                Color32 c = px[y * w + x];
                if (c.r > 140 && c.g > 100 && c.b < 90 && c.r > c.b + 60) gold.Add(new Vector2(x, y));
                if (gold.Count > 4000) break;
            }
        Debug.Log("[GOLD] 金色像素点数=" + gold.Count + "（1280x720，隔点采样）");
        if (gold.Count == 0) { Object.Destroy(tex); rt.Release(); Object.Destroy(rt); return; }

        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        int shown = 0;
        for (int gi = 0; gi < gold.Count && shown < 6; gi += Mathf.Max(1, gold.Count / 6))
        {
            Vector2 gp = gold[gi];
            // 先按命中：屏幕像素 → 射线（用视口比例，避免 RT/屏幕尺寸不一致）
            Ray ray = cam.ViewportPointToRay(new Vector3(gp.x / w, 1f - gp.y / h, 0f));
            RaycastHit[] hits = Physics.RaycastAll(ray, 30f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            string hs = "";
            for (int i = 0; i < hits.Length && i < 3; i++) hs += " [" + hits[i].collider.name + "@" + hits[i].distance.ToString("F1") + "]";

            // 再按投影包围盒：谁覆盖这个像素
            var cand = new System.Collections.Generic.List<string>();
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null || !r.enabled) continue;
                Bounds b = r.bounds;
                Vector3 c0 = cam.WorldToViewportPoint(b.center);
                if (c0.z < 0.1f) continue;
                float rad = b.extents.magnitude;
                Vector3 edge = cam.WorldToViewportPoint(b.center + cam.transform.up * rad);
                float rpx = Mathf.Abs(edge.y - c0.y) * h;
                float dx = (c0.x * w - gp.x), dy = ((1f - c0.y) * h - gp.y);
                if (dx * dx + dy * dy > (rpx + 4f) * (rpx + 4f)) continue;
                cand.Add(r.gameObject.name + "(y=" + b.center.y.ToString("F2") + ",mat="
                    + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + ")");
                if (cand.Count > 12) break;
            }
            Debug.Log("[GOLD] 采样像素(" + (int)gp.x + "," + (int)gp.y + ") 射线命中:" + (hs == "" ? " 无" : hs)
                + " | 覆盖该像素的渲染器: " + (cand.Count == 0 ? "无" : string.Join(" ; ", cand.ToArray())));
            shown++;
        }
        Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
    }
    // ---------------- 谁埋在地板下面（≤0.19）----------------
    void BuriedDump()
    {
        float top = GroundLevel.Top(Vector3.zero, 0.188f);
        Debug.Log("[BURIED] 地板顶面(原点处)=" + top.ToString("F3") + " 以下列出的都在这下面");
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        int n = 0;
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || !r.enabled) continue;
            Bounds b = r.bounds;
            if (b.max.y > top) continue;              // 在上面，跳过
            if (b.max.y < -1f) continue;
            string mn = r.sharedMaterial != null ? r.sharedMaterial.name : "-";
            Color col = r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Color")
                ? r.sharedMaterial.color : Color.black;
            Debug.Log("[BURIED] " + r.gameObject.name + " 父=" + (r.transform.parent != null ? r.transform.parent.name : "-")
                + " ymax=" + b.max.y.ToString("F3") + " mat=" + mn
                + " col=(" + col.r.ToString("F2") + "," + col.g.ToString("F2") + "," + col.b.ToString("F2") + ")"
                + (r is ParticleSystemRenderer ? " [粒子]" : ""));
            n++;
            if (n > 60) { Debug.Log("[BURIED] …超 60 条截断"); break; }
        }
        Debug.Log("[BURIED] 共 " + n + " 个埋在下面");
    }
    // ---------------- 地面标记（环）到底在地板上面还是里面 ----------------
    void RingProbe()
    {
        // 地板顶面：用 M_Tile_Dark 砖块的包围盒最高点（竞技场地板是一块块 5x5x0.26 的砖）
        float floorTop = 0f;
        string floorName = "-";
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || r.sharedMaterial == null) continue;
            if (r.sharedMaterial.name != "M_Tile_Dark") continue;
            if (r.bounds.max.y > floorTop) { floorTop = r.bounds.max.y; floorName = r.gameObject.name; }
        }
        Debug.Log("[RING] 地板顶面 y=" + floorTop.ToString("F3") + "（取自 " + floorName + "）");

        // 竞技场中心 (0,·,0) 正下方到底是什么：逐层列出（含包围盒 y 范围）
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(0f, 5f, 0f), Vector3.down, 20f);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            Renderer r = hits[i].collider != null ? hits[i].collider.GetComponent<Renderer>() : null;
            Debug.Log("[RING] 中心向下命中 " + (i + 1) + ": " + hits[i].collider.name
                + " 碰撞点y=" + hits[i].point.y.ToString("F3")
                + " | 渲染器=" + (r != null ? (r.gameObject.name + " 盒y=[" + r.bounds.min.y.ToString("F2") + ".." + r.bounds.max.y.ToString("F2") + "] mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-")) : "无"));
        }
        // 哪些砖块覆盖了原点（XZ 包含），它们多高
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || r.sharedMaterial == null || r.sharedMaterial.name != "M_Tile_Dark") continue;
            Bounds b = r.bounds;
            if (b.min.x <= 0f && b.max.x >= 0f && b.min.z <= 0f && b.max.z >= 0f)
                Debug.Log("[RING] 覆盖原点的砖 y=[" + b.min.y.ToString("F3") + ".." + b.max.y.ToString("F3") + "] size=" + b.size.ToString("F2") + " " + r.gameObject.name);
        }
        PlayerHealth ph = Object.FindObjectOfType<PlayerHealth>();
        if (ph != null) Debug.Log("[RING] 玩家 y=" + ph.transform.position.y.ToString("F3"));
        int below = 0, above = 0;
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null) continue;
            string n = r.gameObject.name.ToLower();
            if (!n.Contains("ring")) continue;
            float y = r.transform.position.y;
            bool isBelow = y < floorTop;
            if (isBelow) below++; else above++;
            Debug.Log("[RING] " + r.gameObject.name + " y=" + y.ToString("F3")
                + (isBelow ? "  ← 埋在地板下面（只会在砖缝里露一条线）" : "  ✓ 在地板上面")
                + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-"));
        }
        Debug.Log("[RING] 统计：地板下 " + below + " 个 / 地板上 " + above + " 个");
    }
    // ---------------- 俯视近拍地板：把「砖缝」放大到能看清是什么 ----------------
    System.Collections.IEnumerator TileCam()
    {
        float ts0 = Time.timeScale;
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(0.3f);

        Camera cam = Camera.main;
        if (cam == null) { Debug.LogWarning("[TILECAM] 没相机"); yield break; }

        Vector3 p0 = cam.transform.position;
        Quaternion q0 = cam.transform.rotation;
        float f0 = cam.fieldOfView;
        bool o0 = cam.orthographic;

        cam.orthographic = false;
        cam.fieldOfView = 45f;
        cam.transform.position = new Vector3(0f, 9f, 0f);
        cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        yield return new WaitForSecondsRealtime(0.25f);
        CaptureShotNamed("top_A", 1100, 1100);

        PostFxCamera fx = cam.GetComponent<PostFxCamera>();
        bool fx0 = fx != null && fx.effectOn;
        if (fx != null) fx.effectOn = false;
        yield return new WaitForSecondsRealtime(0.25f);
        CaptureShotNamed("top_B_nopostfx", 1100, 1100);
        if (fx != null) fx.effectOn = fx0;

        // 隐藏所有用 M_Tile_Dark 的贴片（地面砖块）
        System.Collections.Generic.List<Renderer> hid = new System.Collections.Generic.List<Renderer>();
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || r.sharedMaterial == null) continue;
            if (r.sharedMaterial.name != "M_Tile_Dark") continue;
            r.enabled = false;
            hid.Add(r);
        }
        yield return new WaitForSecondsRealtime(0.25f);
        CaptureShotNamed("top_C_notiles", 1100, 1100);
        for (int i = 0; i < hid.Count; i++) if (hid[i] != null) hid[i].enabled = true;
        Debug.Log("[TILECAM] 隐藏地砖 " + hid.Count + " 个（材质 M_Tile_Dark）");


        cam.transform.position = p0;
        cam.transform.rotation = q0;
        cam.fieldOfView = f0;
        cam.orthographic = o0;
        Time.timeScale = ts0;
        Debug.Log("[TILECAM] 完成");
    }

    void CaptureShotNamed(string name, int w, int h)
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
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string dir = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "shots");
            System.IO.Directory.CreateDirectory(dir);
            string path = System.IO.Path.Combine(dir, name + ".png");
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            Debug.Log("[TILECAM] " + path);
        }
        catch (System.Exception e) { Debug.LogWarning("[TILECAM] 失败 " + e.Message); }
    }
    // ---------------- 【2026-10-29】地面标记审计（只读）：环到底埋没埋、被谁压住 ----------------
    System.Collections.IEnumerator RingAuditCo()
    {
        Debug.Log("===== [RINGAUDIT] 开始 =====");
        // 造环之前先拍一张：用来和造环之后逐像素对比，验证「运行时新建物体到底进不进图」
        CaptureShotNamed("audit_pre", 1280, 720);
        yield return null;
        // 0) 地板层清单：到底谁在画地面（薄片 + 面积>4 + Y 在 [-0.5..0.5]）
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        int floorN = 0;
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            Bounds b = r.bounds;
            if (b.size.y > 0.5f) continue;
            if (b.size.x * b.size.z < 4f) continue;
            if (b.max.y < -0.5f || b.min.y > 0.5f) continue;
            Material m = r.sharedMaterial;
            Debug.Log("[RINGAUDIT-FLOOR] " + r.gameObject.name + " y=[" + b.min.y.ToString("F3") + ".." + b.max.y.ToString("F3")
                + "] size=(" + b.size.x.ToString("F1") + "," + b.size.z.ToString("F1") + ")"
                + " ren=" + (r.enabled ? "on" : "OFF")
                + " mat=" + (m != null ? m.name : "-"));
            floorN++;
            if (floorN > 40) { Debug.Log("[RINGAUDIT-FLOOR] …截断"); break; }
        }

        // 1) 造 4 个测试环（走和游戏内完全同一条 RingMesh.Spawn 路径）
        Shader sh = Shader.Find("Unlit/Color");
        Material gold = new Material(sh);
        if (gold.HasProperty("_Color")) gold.color = new Color(1f, 0.82f, 0.18f, 1f);
        var made = new List<GameObject>();
        float[,] spots = { { 0f, 0f }, { -6f, 2f }, { 6f, -2f } };
        for (int i = 0; i < 3; i++)
        {
            var par = new GameObject("AuditParent" + i);
            par.transform.position = new Vector3(spots[i, 0], 0f, spots[i, 1]);
            var ring = RingMesh.Spawn("AuditRing" + i, par.transform, gold, 0.55f, 0.89f, 0.02f, RingMesh.RingMode.Decal);
            made.Add(ring);   // 环已不挂在父物体下，收环本身
        }
        // 3 号：故意把父物体倾斜 20°，看环面会不会扎进地板
        {
            var par = new GameObject("AuditParentTilt");
            par.transform.position = new Vector3(3f, 0f, 6f);
            par.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
            var ring = RingMesh.Spawn("AuditRingTilt", par.transform, gold, 0.55f, 0.89f, 0.02f, RingMesh.RingMode.Decal);
            made.Add(ring);   // 环已不挂在父物体下，收环本身
        }

        // 4 号：父物体被非均匀压扁（入场动画 / 死亡 ×0.5 的极端版）
        {
            var par = new GameObject("AuditParentSquash");
            par.transform.position = new Vector3(0f, 0f, 9f);
            par.transform.localScale = new Vector3(1.5f, 0.05f, 1.5f);
            var ring = RingMesh.Spawn("AuditRingSquash", par.transform, gold, 0.55f, 0.89f, 0.02f, RingMesh.RingMode.Decal);
            made.Add(ring);   // 环已不挂在父物体下，收环本身
        }

        // 5 号：摆在最高的「地面道具」脚下（桌子/柜子），看会不会被挡
        {
            Vector3 pp = new Vector3(-4f, 0f, 4f);
            float best = 0f;
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null || r.sharedMaterial == null) continue;
                if (r.sharedMaterial.name != "texture") continue;
                if (r.bounds.size.y < best) continue;
                best = r.bounds.size.y;
                pp = new Vector3(r.bounds.center.x, 0f, r.bounds.center.z);
            }
            var par = new GameObject("AuditParentProp");
            par.transform.position = pp;
            var ring = RingMesh.Spawn("AuditRingProp", par.transform, gold, 0.55f, 0.89f, 0.02f, RingMesh.RingMode.Decal);
            made.Add(ring);   // 环已不挂在父物体下，收环本身
            Debug.Log("[RINGAUDIT] 道具点=(" + pp.x.ToString("F2") + "," + pp.z.ToString("F2") + ") 高=" + best.ToString("F2"));
        }

        // 清场前先等两帧，让新建的环真的进入渲染
        yield return null;
        yield return null;

        // 2) 逐个审计
        for (int i = 0; i < made.Count; i++)
        {
            if (made[i] == null) continue;
            Renderer[] rs = made[i].GetComponentsInChildren<Renderer>();
            for (int k = 0; k < rs.Length; k++) AuditOne(rs[k], all);
        }

        // 3) 场景里已经存在的真环也审一遍
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null) continue;
            if (!r.gameObject.name.ToLowerInvariant().Contains("ring")) continue;
            if (r.gameObject.name.StartsWith("AuditRing")) continue;
            AuditOne(r, all);
        }

        // 5) 出图自证：新建的环必须真的出现在画面里
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 p0 = cam.transform.position;
                Quaternion q0 = cam.transform.rotation;
                float f0 = cam.fieldOfView;

                cam.transform.position = new Vector3(0f, 6f, -0.001f);
                cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                cam.fieldOfView = 40f;
                yield return null;
                CaptureShotNamed("audit_top", 900, 900);

                cam.transform.position = new Vector3(0f, 15f, -18f);
                cam.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
                cam.fieldOfView = 60f;
                yield return null;
                CaptureShotNamed("audit_game", 1280, 720);

                cam.transform.position = p0;
                cam.transform.rotation = q0;
                cam.fieldOfView = f0;
                yield return null;
                CaptureShotNamed("audit_post", 1280, 720);
            }
        }

        // 4) 清场
        for (int i = 0; i < made.Count; i++) if (made[i] != null) Object.Destroy(made[i]);
        Object.Destroy(gold);
        Debug.Log("===== [RINGAUDIT] 结束 =====");
    }

    void AuditOne(Renderer r, Renderer[] all)
    {
        if (r == null) return;
        MeshFilter mf = r.GetComponent<MeshFilter>();
        float meshR = (mf != null && mf.sharedMesh != null) ? mf.sharedMesh.bounds.extents.x : 0.5f;
        float rad = meshR * Mathf.Max(0.0001f, r.transform.lossyScale.x);
        Transform tr = r.transform;
        float ry = tr.position.y;

        float minRim = 9999f, maxRim = -9999f;
        int buried = 0;
        string firstBad = "-";
        for (int k = 0; k < 8; k++)
        {
            float a = k * Mathf.PI * 0.25f;
            Vector3 w = tr.TransformPoint(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * meshR);
            float top = GroundLevel.Top(new Vector3(w.x, 0f, w.z));
            if (w.y < minRim) minRim = w.y;
            if (w.y > maxRim) maxRim = w.y;
            if (w.y < top + 0.004f)
            {
                buried++;
                if (firstBad == "-") firstBad = "角" + (k * 45) + "° rimY=" + w.y.ToString("F3") + " 地板=" + top.ToString("F3");
            }
        }
        float topWithin = GroundLevel.TopWithin(tr.position, rad);

        // 谁横跨环面（真凶候选）：XZ 覆盖环心 + Y 区间跨越环面
        int occ = 0;
        string occTop = "-";
        float occY = -9999f;
        for (int j = 0; j < all.Length; j++)
        {
            Renderer o = all[j];
            if (o == null || o == r || o.transform.IsChildOf(tr)) continue;
            if (o is ParticleSystemRenderer) continue;
            Bounds b = o.bounds;
            if (b.size.x * b.size.z > 100f) continue;      // 墙/天花板/整块底板不算遮挡物
            if (!(b.min.y < ry && b.max.y > ry + 0.015f)) continue;
            float dx = Mathf.Clamp(tr.position.x, b.min.x, b.max.x) - tr.position.x;
            float dz = Mathf.Clamp(tr.position.z, b.min.z, b.max.z) - tr.position.z;
            if (dx * dx + dz * dz > rad * rad) continue;
            occ++;
            if (b.max.y > occY)
            {
                occY = b.max.y;
                occTop = o.gameObject.name + "/" + (o.sharedMaterial != null ? o.sharedMaterial.name : "-")
                    + " y=[" + b.min.y.ToString("F2") + ".." + b.max.y.ToString("F2") + "]";
            }
        }

        Debug.Log("[RINGAUDIT] " + r.gameObject.name
            + " pos=(" + tr.position.x.ToString("F2") + "," + ry.ToString("F3") + "," + tr.position.z.ToString("F2") + ")"
            + " euler=" + tr.eulerAngles.x.ToString("F1") + "/" + tr.eulerAngles.y.ToString("F1") + "/" + tr.eulerAngles.z.ToString("F1")
            + " R=" + rad.ToString("F2")
            + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "-")
            + " | rimY=[" + minRim.ToString("F3") + ".." + maxRim.ToString("F3") + "]"
            + " 地板TopWithin=" + topWithin.ToString("F3")
            + " 埋没角=" + buried + "/8"
            + " | 横跨环面的渲染器=" + occ + (occ > 0 ? " 最高=" + occY.ToString("F2") + "(" + occTop + ")" : "")
            + (buried > 0 ? " ← " + firstBad : ""));
    }

    // ---------------- 地板清单：到底谁在画地面 ----------------
    void FloorDump()
    {
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        var rows = new System.Collections.Generic.List<string>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            Bounds b = r.bounds;
            if (b.size.y > 2.0f) continue;                 // 只认薄片（地面/贴片）
            if (b.size.x * b.size.z < 1f) continue;
            Material m = r.sharedMaterial;
            rows.Add(string.Format("area={0,8:F1} size=({1:F1},{2:F2},{3:F1}) y=[{4:F3}..{5:F3}] ren={6} mat={7} sh={8}",
                b.size.x * b.size.z, b.size.x, b.size.y, b.size.z, b.min.y, b.max.y,
                r.enabled ? "on" : "OFF", m != null ? m.name : "-",
                m != null && m.shader != null ? m.shader.name : "-"));
            rows[rows.Count - 1] = "[FLOOR] " + r.gameObject.name + " | " + rows[rows.Count - 1];
        }
        rows.Sort();
        rows.Reverse();
        Debug.Log("[FLOOR] 薄片渲染器共 " + rows.Count + " 个（按面积降序）");
        for (int i = 0; i < rows.Count && i < 40; i++) Debug.Log(rows[i]);
    }
    // ---------------- 缝像素反投影：这块亮度到底是谁 ▁▁
    /// <summary>渲染一帧 → 在画面里找「比四邻亮」的细线像素 → 用相机反投影打射线，
    ///   把命中的所有碰撞体名字/材质打出来。这样就不用再猜是哪层了。</summary>
    void RayAtSeam()
    {
        Camera cam = Camera.main;
        if (cam == null) { Debug.LogWarning("[SEAMRAY] 没相机"); return; }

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

        Color32[] px = tex.GetPixels32();
        int found = 0;
        for (int y = 340; y < 700 && found < 6; y += 3)
        {
            for (int x = 320; x < 980 && found < 6; x += 3)
            {
                float v = Luma(px[y * w + x]);
                float n = (Luma(px[y * w + x - 1]) + Luma(px[y * w + x + 1])
                         + Luma(px[(y - 1) * w + x]) + Luma(px[(y + 1) * w + x])) / 4f;
                if (v - n > 12f && v > 90f)
                {
                    Ray ray = cam.ScreenPointToRay(new Vector3(x, (h - 1) - y, 0f));
                    RaycastHit[] hits = Physics.RaycastAll(ray, 20f);
                    System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    string s = "[SEAMRAY] 像素(" + x + "," + y + ") 亮度=" + v.ToString("F0") + " 命中" + hits.Length + ":";
                    for (int i = 0; i < hits.Length && i < 4; i++)
                    {
                        Renderer r = hits[i].collider != null ? hits[i].collider.GetComponent<Renderer>() : null;
                        string mn = (r != null && r.sharedMaterial != null) ? r.sharedMaterial.name : "-";
                        s += " [" + hits[i].collider.name + " d=" + hits[i].distance.ToString("F2")
                           + " mat=" + mn + " ren=" + (r != null ? (r.enabled ? "on" : "OFF") : "none") + "]";
                    }
                    Debug.Log(s);
                    found++;
                }
            }
        }
        if (found == 0) Debug.Log("[SEAMRAY] 没找到亮线像素");
        Object.Destroy(tex);
        rt.Release();
        Object.Destroy(rt);
    }

    static float Luma(Color32 c) { return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b; }
    // ---------------- 逐个隐藏：找出谁在画亮线 ----------------
    /// <summary>同一机位连拍：A 原样 → B 隐藏 "ground" → C 隐藏 "FloorBase" → D 隐藏所有 floor_* → E 全恢复。</summary>
    System.Collections.IEnumerator HideTest()
    {
        // ★ 先冻结时间：不同帧之间敌人/枪口火/命中火花都在变，跨帧比较必然失真
        float ts0 = Time.timeScale;
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(0.3f);

        CaptureShot(60);
        yield return new WaitForSecondsRealtime(0.2f);

        GameObject g = GameObject.Find("ground");
        if (g != null) g.SetActive(false);
        yield return new WaitForSecondsRealtime(0.2f);
        CaptureShot(61);
        yield return new WaitForSecondsRealtime(0.15f);
        if (g != null) g.SetActive(true);

        GameObject fb = GameObject.Find("FloorBase");
        if (fb != null) fb.SetActive(false);
        yield return new WaitForSecondsRealtime(0.2f);
        CaptureShot(62);
        yield return new WaitForSecondsRealtime(0.15f);
        if (fb != null) fb.SetActive(true);

        // 隐藏所有地板贴片
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        System.Collections.Generic.List<GameObject> hidden = new System.Collections.Generic.List<GameObject>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            string n = r.gameObject.name.ToLower();
            if (n.Contains("floor") && !n.Contains("base")) { r.gameObject.SetActive(false); hidden.Add(r.gameObject); }
        }
        Debug.Log("[HIDETEST] 隐藏地板贴片 " + hidden.Count + " 个");
        yield return new WaitForSecondsRealtime(0.2f);
        CaptureShot(63);
        yield return new WaitForSeconds(0.15f);
        for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].SetActive(true);

        CaptureShot(64);   // E 全恢复（应与 A 完全一致）

        // F：同一冻结帧，只关后处理
        Camera cam2 = Camera.main;
        PostFxCamera fx2 = cam2 != null ? cam2.GetComponent<PostFxCamera>() : null;
        if (fx2 != null)
        {
            fx2.effectOn = false;
            yield return new WaitForSecondsRealtime(0.25f);
            CaptureShot(65);
            fx2.effectOn = true;
            yield return new WaitForSecondsRealtime(0.2f);
            CaptureShot(66);

            // G：只降曝光（0.9 / 1.3 / 1.5），看砖缝亮线是否跟着降
            float e0 = fx2.exposure;
            float[] exps = new float[] { 1.50f, 1.30f, 1.00f };
            for (int k = 0; k < exps.Length; k++)
            {
                fx2.exposure = exps[k];
                yield return new WaitForSecondsRealtime(0.2f);
                CaptureShot(67 + k);
                Debug.Log("[HIDETEST] exposure=" + exps[k].ToString("F2") + " 已拍 shot_" + (67 + k));
            }
            fx2.exposure = e0;
        }
        Time.timeScale = ts0;
        Debug.Log("[HIDETEST] 完成");
    }
    // ---------------- 射线：地面到底由什么构成 ----------------
    /// <summary>在竞技场撒 25 个点向下打射线，按 y 从高到低列出所有命中。
    ///   目的：看清「砖缝」是两片地砖之间的真缝（打到下层底板），
    ///   还是同一块网格上的贴图缝（只打到一层）。</summary>
    void RayProbe()
    {
        Debug.Log("===== [RAY] 地面构成 =====");
        int shown = 0;
        for (int ix = -2; ix <= 2; ix++)
        {
            for (int iz = -2; iz <= 2; iz++)
            {
                Vector3 o = new Vector3(ix * 4.5f, 3f, iz * 4.5f);
                RaycastHit[] hits = Physics.RaycastAll(o, Vector3.down, 6f);
                if (hits == null || hits.Length == 0) continue;
                System.Array.Sort(hits, (a, b) => b.point.y.CompareTo(a.point.y));
                if (shown < 6)
                {
                    string s = "[RAY] (" + o.x.ToString("F1") + "," + o.z.ToString("F1") + ") 命中 " + hits.Length + " 层:";
                    for (int i = 0; i < hits.Length && i < 4; i++)
                    {
                        Renderer r = hits[i].collider != null ? hits[i].collider.GetComponent<Renderer>() : null;
                        string mn = (r != null && r.sharedMaterial != null) ? r.sharedMaterial.name : "-";
                        Color col = (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Color"))
                            ? r.sharedMaterial.color : Color.black;
                        s += "  [" + hits[i].collider.name + " y=" + hits[i].point.y.ToString("F3")
                           + " mat=" + mn + " col=" + col.ToString("F2") + "]";
                    }
                    Debug.Log(s);
                    shown++;
                }
            }
        }
    }
    // ---------------- 地面材质哑光实验 ----------------
    /// <summary>判定「砖缝亮线」是不是地砖材质的**高光**：
    ///   A 原样 → B 关后处理 → C 地砖材质转哑光（gloss=0、关 specular）。</summary>
    System.Collections.IEnumerator MatteTest()
    {
        Camera cam = Camera.main;
        PostFxCamera fx = cam != null ? cam.GetComponent<PostFxCamera>() : null;

        CaptureShot(80);
        yield return new WaitForSeconds(0.25f);

        if (fx != null) fx.enabled = false;
        yield return new WaitForSeconds(0.2f);
        CaptureShot(81);
        yield return new WaitForSeconds(0.2f);
        if (fx != null) fx.enabled = true;

        int touched = 0;
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            string n = r.gameObject.name.ToLower();
            Material mm = r.sharedMaterial;
            string mn = mm != null ? mm.name.ToLower() : "";
            bool isFloor = n.Contains("floor") || mn.Contains("tile") || mn.Contains("floor");
            if (!isFloor) continue;
            if (mm == null) continue;
            if (mm.HasProperty("_Glossiness")) mm.SetFloat("_Glossiness", 0f);
            if (mm.HasProperty("_Smoothness")) mm.SetFloat("_Smoothness", 0f);
            if (mm.HasProperty("_Metallic")) mm.SetFloat("_Metallic", 0f);
            mm.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mm.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            touched++;
        }
        Debug.Log("[MATTETEST] 地砖材质转哑光 = " + touched + " 个");
        yield return new WaitForSeconds(0.3f);
        CaptureShot(82);
        Debug.Log("[MATTETEST] 完成");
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
