// P2.5-43 登场探针：无头跑 Play，采样登场曲线 + 实拍 + 场件/材质/震动自检，验完自己退出
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

[InitializeOnLoad]
public static class P2_5_EntranceProbe
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    static readonly Vector3[] PTS = { new Vector3(-20.5f, 0, 12.5f), new Vector3(22.5f, 0, 15f), new Vector3(0, 0, 32f) };
    static readonly string[] PTSN = { "西_破土", "东_跳落", "北_雾现" };

    class Rec { public string name; public EntranceStyle style; public float minY = 9999f, maxY = -9999f, minS = 9999f, maxS = -9999f; public int seen; public Vector3 last; public float lastS = 1f; }
    static readonly Dictionary<int, Rec> R = new Dictionary<int, Rec>();
    static int f0 = -1, f1 = -1; static float dtSum = 0f; static int dtN = 0;

    static P2_5_EntranceProbe() { EditorApplication.update += Tick; }

    [MenuItem("Tools/GUNBOND/敌人登场 - 无头验收", false, 45)]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        R.Clear();
        SessionState.SetInt("p43_armed", 1);
        SessionState.SetInt("p43_step", 0);
        SessionState.SetFloat("p43_t", 0f);
        SessionState.SetInt("p43_frames", 0);
        SessionState.SetFloat("p43_t0", (float)EditorApplication.timeSinceStartup);
        Progress("armed");
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        if (SessionState.GetInt("p43_armed", 0) != 1) return;
        float t0 = SessionState.GetFloat("p43_t0", 0f);
        if (EditorApplication.timeSinceStartup - t0 > 240) { Progress("TIMEOUT"); Finish(); return; }
        if (!EditorApplication.isPlaying) return;

        // 【探针专用】开局必经 UI（封面/选枪/教程）会把 timeScale 置 0，无头测试过不了那些面板，
        // 这里强行抬到 1 —— 只改测试脚本，绝不动游戏逻辑。
        if (Time.timeScale <= 0f) Time.timeScale = 1f;

        int f = SessionState.GetInt("p43_frames", 0) + 1;
        SessionState.SetInt("p43_frames", f);
        if (f0 < 0) f0 = Time.frameCount;
        f1 = Time.frameCount; dtSum += Time.deltaTime; dtN++;

        // ---- 采样真实登场的位移/缩放曲线 ----
        try
        {
            foreach (var e in Object.FindObjectsOfType<EnemyEntrance>())
            {
                int id = e.GetInstanceID();
                Rec r;
                if (!R.TryGetValue(id, out r)) { r = new Rec(); r.name = e.gameObject.name; R[id] = r; }
                r.style = e.style; r.seen++;
                float y = e.transform.position.y; float s = e.transform.localScale.x;
                if (y < r.minY) r.minY = y; if (y > r.maxY) r.maxY = y;
                if (s < r.minS) r.minS = s; if (s > r.maxS) r.maxS = s;
                r.last = e.transform.position; r.lastS = s;
            }
        }
        catch { }

        int step = SessionState.GetInt("p43_step", 0);
        float mark = SessionState.GetFloat("p43_t", 0f);

        // ---- step 0：真实登场三点实拍 ----
        if (step == 0 && Time.time >= 0.30f)
        {
            Progress("entrance shots @ " + Time.time.ToString("F2"));
            for (int i = 0; i < PTS.Length; i++)
            {
                var c = PTS[i] + new Vector3(3.2f, 3.0f, -4.2f);
                Shot(c, Quaternion.LookRotation((PTS[i] + Vector3.up * 0.9f) - c), 42f, "entrance_" + i + "_" + PTSN[i] + ".png");
            }
            // 对照基线：特效未放之前先拍两张（后面做像素差分，量化"看得见多少"）
            {
                var c = PTS[0] + new Vector3(3.2f, 3.0f, -4.2f);
                Shot(c, Quaternion.LookRotation((PTS[0] + Vector3.up * 0.9f) - c), 42f, "fx_burst_前.png");
                var c2 = PTS[2] + new Vector3(3.2f, 3.0f, -4.2f);
                Shot(c2, Quaternion.LookRotation((PTS[2] + Vector3.up * 0.9f) - c2), 42f, "fx_mist_前.png");
            }
            // 常驻场件可见度：开/关各拍一张（事后像素差分 = 场件到底占了多少可见像素）
            {
                var cw = PTS[0] + new Vector3(3.2f, 3.0f, -4.2f);
                var cn = PTS[2] + new Vector3(3.2f, 3.0f, -4.2f);

                Shot(cw, Quaternion.LookRotation((PTS[0] + Vector3.up * 0.9f) - cw), 42f, "fx_den_开.png");
                var dn = GameObject.Find("EntranceFx_Den"); if (dn != null) dn.SetActive(false);
                Shot(cw, Quaternion.LookRotation((PTS[0] + Vector3.up * 0.9f) - cw), 42f, "fx_den_关.png");
                if (dn != null) dn.SetActive(true);

                Shot(cn, Quaternion.LookRotation((PTS[2] + Vector3.up * 0.9f) - cn), 42f, "fx_eye_开.png");
                var fe = GameObject.Find("EntranceFx_FogEye"); if (fe != null) fe.SetActive(false);
                Shot(cn, Quaternion.LookRotation((PTS[2] + Vector3.up * 0.9f) - cn), 42f, "fx_eye_关.png");
                if (fe != null) fe.SetActive(true);
            }
            SessionState.SetInt("p43_step", 1);
            SessionState.SetFloat("p43_t", Time.time);
            return;
        }

        // ---- step 1：在西出怪点手动放一次「破土组合」(洞口张开+冲击环+土块+扬尘) ----
        if (step == 1 && Time.time >= mark + 0.05f)
        {
            var P = PTS[0]; float gy = 0.2f;
            EntranceFx.HoleOpen(P, gy, 1.55f, 0.60f);
            EntranceFx.ShockRing(P, gy, 1.15f, new Color(0.52f, 0.42f, 0.30f, 0.62f), new Color(0.30f, 0.24f, 0.17f, 0.34f), 3.0f, 0.60f, 28);
            EntranceFx.Clods(P, gy, 18, 4.6f, 1.15f, new Color(0.34f, 0.26f, 0.18f, 0.95f), new Color(0.20f, 0.15f, 0.10f, 0.85f));
            EnemyEntrance.Dust(P, 16, 1.05f, new Color(0.40f, 0.31f, 0.22f, 0.72f), new Color(0.24f, 0.18f, 0.13f, 0.48f));
            SessionState.SetInt("p43_step", 2);
            SessionState.SetFloat("p43_t", Time.time);
            Progress("burst combo fired");
            return;
        }

        // ---- step 2：拍破土组合 ----
        if (step == 2 && Time.time >= mark + 0.30f)
        {
            var c = PTS[0] + new Vector3(3.2f, 3.0f, -4.2f);
            Shot(c, Quaternion.LookRotation((PTS[0] + Vector3.up * 0.9f) - c), 42f, "fx_burst_组合.png");
            SessionState.SetInt("p43_step", 3);
            SessionState.SetFloat("p43_t", Time.time);
            Progress("burst shot");
            return;
        }

        // ---- step 3：在北出怪点手动放一次「雾现组合」(浓雾+贴地雾环+冷色点光) ----
        if (step == 3 && Time.time >= mark + 0.15f)
        {
            var P = PTS[2]; float gy = 0.2f;
            EntranceFx.FogBurst(P, gy, 34, 1.9f, 0.95f, new Color(0.66f, 0.82f, 0.84f, 0.42f), new Color(0.46f, 0.60f, 0.64f, 0.24f));
            EntranceFx.ShockRing(P, gy, 1.35f, new Color(0.62f, 0.78f, 0.80f, 0.42f), new Color(0.42f, 0.56f, 0.60f, 0.22f), 1.3f, 1.15f, 30);
            EntranceFx.EntranceLight(P, gy, 1.30f, new Color(0.55f, 0.78f, 0.82f), 3.2f);
            SessionState.SetInt("p43_step", 4);
            SessionState.SetFloat("p43_t", Time.time);
            Progress("mist combo fired");
            return;
        }

        // ---- step 4：拍雾现组合 + 纯底材质照 ----
        if (step == 4 && Time.time >= mark + 0.60f)
        {
            var c = PTS[2] + new Vector3(3.2f, 3.0f, -4.2f);
            Shot(c, Quaternion.LookRotation((PTS[2] + Vector3.up * 0.9f) - c), 42f, "fx_mist_组合.png");
            ShotDustOnly("fx_纯底.png");
            SessionState.SetString("p43_mat", InspectFxMats());
            SessionState.SetInt("p43_step", 5);
            SessionState.SetFloat("p43_t", Time.time);
            Progress("mist shot + fx-only shot");
            return;
        }

        if (Time.time < 1.90f && f < 9000) return;
        SessionState.SetInt("p43_armed", 0);
        Finish();
    }

    // ==================== 报告 ====================

    static void Finish()
    {
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-43 登场探针 ==");
        sb.AppendLine("编辑器 tick = " + SessionState.GetInt("p43_frames", 0));
        sb.AppendLine("游戏帧 Time.frameCount: " + f0 + " -> " + f1 + "   (推进 " + (f1 - f0) + " 帧)");
        sb.AppendLine("Time.deltaTime 平均 = " + (dtN > 0 ? (dtSum / dtN).ToString("F4") : "-") + "   Time.time = " + Time.time.ToString("F2"));
        sb.AppendLine();

        sb.AppendLine("---- 真实登场 位移/缩放曲线 ----");
        sb.AppendLine("样式 | 实例 | 采样帧 | minY | maxY | 落差 | minScale | maxScale | 终Y | 终Scale");
        foreach (var kv in R)
        {
            var r = kv.Value;
            sb.AppendLine(string.Format("{0} | {1} | {2} | {3:F2} | {4:F2} | {5:F2} | {6:F3} | {7:F3} | {8:F2} | {9:F3}",
                r.style, r.name, r.seen, r.minY, r.maxY, r.maxY - r.minY, r.minS, r.maxS, r.last.y, r.lastS));
        }
        int burst = 0, drop = 0, mist = 0;
        foreach (var kv in R)
        {
            var r = kv.Value;
            if (r.style == EntranceStyle.Burst && r.minY < -0.55f) burst++;
            if (r.style == EntranceStyle.Drop && r.maxY > 1.5f) drop++;
            if (r.style == EntranceStyle.Mist && r.minS < 0.5f) mist++;
        }
        sb.AppendLine("破土 生效(下沉>0.55m) = " + burst);
        sb.AppendLine("跳落 生效(升高>1.5m)  = " + drop);
        sb.AppendLine("雾现 生效(缩到<0.5)   = " + mist);
        sb.AppendLine();

        sb.AppendLine("---- 常驻场件 ----");
        foreach (var nm in new[] { "EntranceFx_Den", "EntranceFx_FogEye" })
        {
            var go = GameObject.Find(nm);
            if (go == null) { sb.AppendLine(nm + " : 未找到"); continue; }
            int kids = go.transform.childCount;
            int rend = go.GetComponentsInChildren<Renderer>(true).Length;
            var psAll = go.GetComponentsInChildren<ParticleSystem>(true);
            int alive = 0;
            foreach (var p in psAll) alive += p.particleCount;
            sb.AppendLine(string.Format("{0} : 子物体 {1} | Renderer {2} | 粒子系统 {3} | 当前粒子 {4} | 位置 {5}",
                nm, kids, rend, psAll.Length, alive, go.transform.position.ToString("F2")));
            if (nm == "EntranceFx_Den")
            {
                float ymin = 9999f, ymax = -9999f;
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    float y = t.position.y;
                    if (y < ymin) ymin = y;
                    if (y > ymax) ymax = y;
                }
                sb.AppendLine("   地洞 Y 范围 = " + ymin.ToString("F3") + " ~ " + ymax.ToString("F3"));
            }
        }
        sb.AppendLine();

        sb.AppendLine("---- 镜头震动 ----");
        sb.AppendLine("峰值滚转 = " + EntranceShake.PeakRollDeg.ToString("F3") + " 度   峰值位移 = " + EntranceShake.PeakPosM.ToString("F4") + " m");
        sb.AppendLine();

        sb.AppendLine("---- 特效物体 / 材质自检 ----");
        var names = new List<string>();
        foreach (var t in Object.FindObjectsOfType<Transform>())
            if (t.name.StartsWith("Entrance")) names.Add(t.name);
        sb.AppendLine("场上 Entrance* 物体：" + string.Join(", ", names.ToArray()));
        sb.AppendLine(SessionState.GetString("p43_mat", "(未采到)"));
        sb.AppendLine();
        sb.AppendLine("[纯底 alpha 通道] " + SessionState.GetString("p43_alpha", "(未跑)"));

        File.WriteAllText(Path.Combine(OutDir, "entrance_probe_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Progress(sb.ToString());
        Kill();
    }

    static string InspectFxMats()
    {
        try
        {
            var seen = new List<string>();
            var outLines = new List<string>();
            foreach (var r in Object.FindObjectsOfType<ParticleSystemRenderer>())
            {
                if (r == null || !r.gameObject.name.StartsWith("Entrance")) continue;
                var m = r.sharedMaterial;
                string line = r.gameObject.name + " : " + (m == null ? "材质=NULL"
                    : string.Format("shader={0} queue={1} Src={2} Dst={3} ZWrite={4} ALPHA={5} 贴图={6}",
                        m.shader != null ? m.shader.name : "NULL", m.renderQueue,
                        m.HasProperty("_SrcBlend") ? m.GetInt("_SrcBlend").ToString() : "-",
                        m.HasProperty("_DstBlend") ? m.GetInt("_DstBlend").ToString() : "-",
                        m.HasProperty("_ZWrite") ? m.GetInt("_ZWrite").ToString() : "-",
                        m.IsKeywordEnabled("_ALPHABLEND_ON"),
                        (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) ? (m.GetTexture("_BaseMap").name == "" ? "<软圆>" : m.GetTexture("_BaseMap").name)
                            : ((m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) ? (m.GetTexture("_MainTex").name == "" ? "<软圆>" : m.GetTexture("_MainTex").name) : "NULL")));
                if (!seen.Contains(line)) { seen.Add(line); outLines.Add(line); }
            }
            if (outLines.Count == 0) return "未找到 Entrance* 粒子";
            return string.Join("\n", outLines.ToArray());
        }
        catch (System.Exception e) { return "异常 " + e.Message; }
    }

    static void Progress(string s)
    {
        try { File.AppendAllText(Path.Combine(OutDir, "entrance_probe_progress.txt"), System.DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\n", new UTF8Encoding(false)); } catch { }
    }
    static void Kill()
    {
        try
        {
            var me = System.Diagnostics.Process.GetCurrentProcess();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            { FileName = "cmd.exe", Arguments = "/c timeout /t 2 >nul & taskkill /PID " + me.Id + " /T /F", CreateNoWindow = true, UseShellExecute = false });
        }
        catch { }
    }

    static void Shot(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("ProbeCam"); var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot; c.fieldOfView = fov;
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.10f, 0.11f, 0.13f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.05f; c.farClipPlane = 400f;
        int W = 1100, H = 700; var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
    }

    static void ShotDustOnly(string file)
    {
        var rs = Object.FindObjectsOfType<Renderer>();
        var was = new List<Renderer>();
        foreach (var r in rs)
        {
            if (r == null) continue;
            if (r.gameObject.name.StartsWith("Entrance")) continue;   // 只留登场特效
            if (r.enabled) { was.Add(r); r.enabled = false; }
        }
        try
        {
            var go = new GameObject("ProbeCamD");
            var c = go.AddComponent<Camera>();
            c.transform.position = new Vector3(0f, 3.6f, -10f);
            c.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.5f, 0f) - c.transform.position);
            c.fieldOfView = 50f;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0f, 0f, 0f, 0f);
            c.cullingMask = -1; c.nearClipPlane = 0.05f; c.farClipPlane = 400f;
            int W = 900, H = 560;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            var px = tex.GetPixels32();
            int opaque = 0, partial = 0, zero = 0, maxA = 0; long sumA = 0; int nonBlack = 0;
            foreach (var p in px)
            {
                int a = p.a; if (a >= 250) opaque++; else if (a > 4) partial++; else zero++;
                if (a > maxA) maxA = a; sumA += a;
                if (p.r + p.g + p.b > 12) nonBlack++;
            }
            File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
            SessionState.SetString("p43_alpha", string.Format(
                "非黑像素={0} 不透明(a>=250)={1} 半透明={2} 全透明={3} 最大alpha={4} 平均alpha={5:F1} 总像素={6}",
                nonBlack, opaque, partial, zero, maxA, (double)sumA / px.Length, px.Length));
            RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
        }
        catch { }
        finally { foreach (var r in was) if (r != null) r.enabled = true; }
    }
}
