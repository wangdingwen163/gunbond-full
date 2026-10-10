// P2.5-42 登场探针：无头跑 Play，采样三种登场的位置/缩放曲线 + 实拍，验完自己退出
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
    static bool shot = false;
    static int f0 = -1, f1 = -1; static float dtSum = 0f; static int dtN = 0; static float tsMin = 9f;

    static P2_5_EntranceProbe() { EditorApplication.update += Tick; }

    [MenuItem("Tools/GUNBOND/敌人登场 - 无头验收", false, 45)]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        R.Clear(); shot = false;
        SessionState.SetInt("p42_armed", 1);
        SessionState.SetInt("p42_frames", 0);
        SessionState.SetInt("p42_dust", 0);
        SessionState.SetFloat("p42_t0", (float)EditorApplication.timeSinceStartup);
        Progress("armed");
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        if (SessionState.GetInt("p42_armed", 0) != 1) return;
        float t0 = SessionState.GetFloat("p42_t0", 0f);
        if (EditorApplication.timeSinceStartup - t0 > 150) { Progress("TIMEOUT"); Finish(); return; }
        if (!EditorApplication.isPlaying) return;
        // 【探针专用】开局必经 UI（封面/选枪/教程）会把 timeScale 置 0，无头测试里过不了那些面板，
        // 所以这里强行抬到 1 —— 只改测试脚本，不动游戏逻辑。
        if (Time.timeScale <= 0f) Time.timeScale = 1f;
        int f = SessionState.GetInt("p42_frames", 0) + 1;
        SessionState.SetInt("p42_frames", f);
        if (f0 < 0) f0 = Time.frameCount;
        f1 = Time.frameCount; dtSum += Time.deltaTime; dtN++;
        if (Time.timeScale < tsMin) tsMin = Time.timeScale;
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
        if (Time.time >= 0.30f && !shot)
        {
            shot = true;
            Progress("mid shots @ Time.time=" + Time.time.ToString("F2"));
            for (int i = 0; i < PTS.Length; i++)
            {
                var c = PTS[i] + new Vector3(3.2f, 3.0f, -4.2f);
                Shot(c, Quaternion.LookRotation((PTS[i] + Vector3.up * 0.9f) - c), 42f, "entrance_" + i + "_" + PTSN[i] + ".png");
            }
            Progress("shots done");
        }
        // 受控尘土对比：同一机位拍三种配色/大小
        int dp = SessionState.GetInt("p42_dust", 0);
        if (dp == 0 && Time.time >= 0.60f)
        {
            SessionState.SetInt("p42_dust", 1);
            SessionState.SetFloat("p42_dustT", Time.time);
            var p = new Vector3(0f, 0.30f, 0f);
            EnemyEntrance.Dust(p + new Vector3(-3f, 0, 0), 10, 0.85f, new Color(0.40f, 0.31f, 0.22f, 0.70f), new Color(0.24f, 0.18f, 0.13f, 0.45f));
            EnemyEntrance.Dust(p, 14, 1.0f, new Color(0.74f, 0.72f, 0.68f, 0.70f), new Color(0.52f, 0.50f, 0.47f, 0.45f));
            EnemyEntrance.Dust(p + new Vector3(3f, 0, 0), 12, 1.40f, new Color(0.58f, 0.68f, 0.70f, 0.45f), new Color(0.30f, 0.38f, 0.42f, 0.30f));
            Progress("dust spawned");
        }
        else if (dp == 1 && Time.time - SessionState.GetFloat("p42_dustT", 0f) >= 0.10f)
        {
            SessionState.SetInt("p42_dust", 2);
            var c = new Vector3(0f, 3.6f, -10f);
            Shot(c, Quaternion.LookRotation(new Vector3(0f, 0.5f, 0f) - c), 50f, "dust_三种对比.png");
            ShotDustOnly("dust_alpha测试.png");
            SessionState.SetString("p42_mat", InspectDustMat());
            Progress("dust shot");
        }
        if (Time.time < 1.30f && f < 6000) return;
        SessionState.SetInt("p42_armed", 0);
        Finish();
    }

    static void Finish()
    {
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-42 登场探针 ==");
        sb.AppendLine("编辑器 tick = " + SessionState.GetInt("p42_frames", 0));
        sb.AppendLine("游戏帧 Time.frameCount: " + f0 + " -> " + f1 + "   (推进 " + (f1 - f0) + " 帧)");
        sb.AppendLine("Time.deltaTime 平均 = " + (dtN > 0 ? (dtSum / dtN).ToString("F4") : "-") + "   timeScale最小 = " + tsMin.ToString("F2"));
        sb.AppendLine("游戏 Time.time = " + Time.time.ToString("F2") + "   timeScale = " + Time.timeScale.ToString("F2"));
        sb.AppendLine("记录到的登場实例 = " + R.Count);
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
            if (r.style == EntranceStyle.Burst && r.minY < -0.8f) burst++;
            if (r.style == EntranceStyle.Drop && r.maxY > 1.5f) drop++;
            if (r.style == EntranceStyle.Mist && r.minS < 0.5f) mist++;
        }
        sb.AppendLine();
        sb.AppendLine("破土 生效(下沉>0.8m) = " + burst);
        sb.AppendLine("跳落 生效(升高>1.5m) = " + drop);
        sb.AppendLine("雾现 生效(缩到<0.5)   = " + mist);
        sb.AppendLine();
        sb.AppendLine("[尘土材质自检] " + SessionState.GetString("p42_mat", "(未採到)"));
        sb.AppendLine("[尘土 alpha 通道] " + SessionState.GetString("p42_alpha", "(未跑)"));
        File.WriteAllText(Path.Combine(OutDir, "entrance_probe_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Progress(sb.ToString());
        Kill();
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
    static void ShotDustOnly(string file)
    {
        var rs = Object.FindObjectsOfType<Renderer>();
        var was = new List<Renderer>();
        foreach (var r in rs)
        {
            if (r == null) continue;
            if (r.gameObject.name.StartsWith("EntranceDust")) continue;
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
            c.backgroundColor = new Color(0f, 0f, 0f, 0f);   // 透明背景
            c.cullingMask = -1; c.nearClipPlane = 0.05f; c.farClipPlane = 400f;
            int W = 900, H = 560;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            var px = tex.GetPixels32();
            int opaque = 0, partial = 0, zero = 0, maxA = 0; long sumA = 0;
            foreach (var p in px) { int a = p.a; if (a >= 250) opaque++; else if (a > 4) partial++; else zero++; if (a > maxA) maxA = a; sumA += a; }
            File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
            SessionState.SetString("p42_alpha", string.Format(
                "不透明(api>=250)={0}  半透明={1}  全透明={2}  最大alpha={3}  平均alpha={4:F1}  总像素={5}",
                opaque, partial, zero, maxA, (double)sumA / px.Length, px.Length));
            RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
        }
        catch { }
        finally { foreach (var r in was) if (r != null) r.enabled = true; }
    }

    static string InspectDustMat()
    {
        try
        {
            foreach (var r in Object.FindObjectsOfType<ParticleSystemRenderer>())
            {
                if (r == null || !r.gameObject.name.StartsWith("EntranceDust")) continue;
                var m = r.sharedMaterial;
                if (m == null) return "材质=NULL";
                string tex = "NULL";
                if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) tex = m.GetTexture("_BaseMap").name;
                else if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) tex = m.GetTexture("_MainTex").name;
                return string.Format("shader={0} queue={1} SrcBlend={2} DstBlend={3} ZWrite={4} ALPHABLEND关键字={5} 贴图={6}",
                    m.shader != null ? m.shader.name : "NULL", m.renderQueue,
                    m.HasProperty("_SrcBlend") ? m.GetInt("_SrcBlend").ToString() : "-",
                    m.HasProperty("_DstBlend") ? m.GetInt("_DstBlend").ToString() : "-",
                    m.HasProperty("_ZWrite") ? m.GetInt("_ZWrite").ToString() : "-",
                    m.IsKeywordEnabled("_ALPHABLEND_ON"), tex);
            }
            return "未找到 EntranceDust";
        }
        catch (System.Exception e) { return "异常 " + e.Message; }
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
}
