// P2.5-24 Play 模式实拍 v2：用 SessionState 跨 domain reload；不靠 isPlaying=false 退出
using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

[InitializeOnLoad]
public static class P2_5_PlayShot
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    static P2_5_PlayShot() { EditorApplication.update += Tick; }   // 每次 domain reload 后自动重挂

    [MenuItem("Tools/GUNBOND/P2.5-24 Play实拍", false, 70)]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        SessionState.SetInt("p24_armed", 1);
        SessionState.SetInt("p24_frames", 0);
        SessionState.SetFloat("p24_t0", (float)EditorApplication.timeSinceStartup);
        Progress("armed");
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        if (SessionState.GetInt("p24_armed", 0) != 1) return;
        float t0 = SessionState.GetFloat("p24_t0", 0f);
        if (EditorApplication.timeSinceStartup - t0 > 120) { Progress("TIMEOUT"); Kill(); return; }
        if (!EditorApplication.isPlaying) return;
        int f = SessionState.GetInt("p24_frames", 0) + 1;
        SessionState.SetInt("p24_frames", f);
        if (f < 150) return;
        SessionState.SetInt("p24_armed", 0);
        Progress("shooting at frame " + f);
        Shoot();
        Progress("done");
        Kill();
    }

    static void Progress(string s)
    {
        try { File.AppendAllText(Path.Combine(OutDir, "playshot24_progress.txt"), System.DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\n", new UTF8Encoding(false)); } catch { }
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

    static void Shoot()
    {
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-24 Play 实拍 ==");
        var cam = Camera.main;
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (cam == null || pl == null) { sb.AppendLine("!! 没有相机或玩家"); }
        else
        {
            sb.AppendLine("Player pos=" + pl.transform.position.ToString("F3"));
            Transform rifle = null;
            foreach (var t in pl.GetComponentsInChildren<Transform>(true)) if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
            if (rifle != null)
            {
                var rr = rifle.GetComponent<Renderer>();
                var b = rr.bounds;
                var sp = cam.WorldToScreenPoint(b.center);
                sb.AppendLine("枪 en=" + rr.enabled + " 材质=" + (rr.sharedMaterial != null ? rr.sharedMaterial.name : "<null>")
                    + " 位置=" + rifle.position.ToString("F3") + " 尺寸=" + b.size.ToString("F3")
                    + " 屏幕=(" + sp.x.ToString("F0") + "," + sp.y.ToString("F0") + ")");
            }
            else sb.AppendLine("!! 找不到枪");
        }
        // 8 角点可见性 + 相机->枪 首个命中
        var cam0 = Camera.main; var pl0 = GameObject.FindGameObjectWithTag("Player");
        Transform rf = null;
        if (pl0 != null) foreach (var t2 in pl0.GetComponentsInChildren<Transform>(true)) if (t2.name == "Gun_SpaceRanger_Rifle") rf = t2;
        if (rf != null && cam0 != null)
        {
            var rr2 = rf.GetComponent<Renderer>(); var bb = rr2.bounds;
            int vis = 0, tot = 0;
            for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2)
            {
                tot++;
                Vector3 c = bb.center + new Vector3(bb.extents.x * sx, bb.extents.y * sy, bb.extents.z * sz);
                Vector3 s2 = cam0.WorldToScreenPoint(c);
                if (s2.z <= 0) continue;
                float pd = Vector3.Dot(c - cam0.transform.position, cam0.transform.forward);
                RaycastHit h2; float nd = pd;
                if (Physics.Raycast(cam0.ScreenPointToRay(s2), out h2, pd)) nd = h2.distance;
                if (nd >= pd - 0.02f) vis++;
            }
            sb.AppendLine("枪 8 角点 相机可见 = " + vis + " / " + tot);
            RaycastHit h3;
            if (Physics.Raycast(cam0.transform.position, (bb.center - cam0.transform.position).normalized, out h3, 300f))
                sb.AppendLine("相机->枪 首个命中 = " + h3.collider.gameObject.name + " @ " + h3.distance.ToString("F2") + "m");
            // 隔离：只留枪
            var all = Object.FindObjectsOfType<Renderer>(true);
            var st = new System.Collections.Generic.List<bool>();
            foreach (var r in all) { st.Add(r.enabled); r.enabled = (r.transform == rf || r.transform.IsChildOf(rf)); }
            Shot(cam0.transform.position, cam0.transform.rotation, cam0.fieldOfView, "p24_onlygun_game.png");
            Shot(bb.center + new Vector3(1.2f, 1.0f, -1.6f), Quaternion.LookRotation(bb.center - (bb.center + new Vector3(1.2f, 1.0f, -1.6f))), 45f, "p24_onlygun_close.png");
            for (int i = 0; i < all.Length; i++) if (all[i] != null) all[i].enabled = st[i];
            // 隐藏玩家身体，只留枪 -> 判断是否被身体挡
            var bodyOff = new System.Collections.Generic.List<Renderer>();
            foreach (var r in pl0.GetComponentsInChildren<Renderer>(true)) if (!(r.transform == rf || r.transform.IsChildOf(rf))) { bodyOff.Add(r); r.enabled = false; }
            Shot(cam0.transform.position, cam0.transform.rotation, cam0.fieldOfView, "p24_nobody_game.png");
            foreach (var r in bodyOff) if (r != null) r.enabled = true;
            sb.AppendLine("已出 p24_onlygun_game / p24_onlygun_close / p24_nobody_game");
        }
        File.WriteAllText(Path.Combine(OutDir, "playshot24_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Shot(cam != null ? cam.transform.position : new Vector3(1, 15, -22), cam != null ? cam.transform.rotation : Quaternion.Euler(30, 0, 0), 60f, "p24_game.png");
        if (pl != null)
        {
            var p = pl.transform.position;
            Shot(p + new Vector3(2.4f, 2.6f, -3.4f), Look(p + new Vector3(2.4f, 2.6f, -3.4f), p + Vector3.up * 0.9f), 45f, "p24_34.png");
            Shot(p + new Vector3(3.6f, 1.6f, 0.6f), Look(p + new Vector3(3.6f, 1.6f, 0.6f), p + Vector3.up * 0.9f), 35f, "p24_side.png");
            Shot(p + new Vector3(0f, 2.6f, 3.6f), Look(p + new Vector3(0f, 2.6f, 3.6f), p + Vector3.up * 0.9f), 40f, "p24_front.png");
        }
    }

    static Quaternion Look(Vector3 f, Vector3 t) { return Quaternion.LookRotation(t - f); }
    static void Shot(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot; c.fieldOfView = fov;
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.10f, 0.10f, 0.12f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.05f; c.farClipPlane = 400f;
        int W = 1024, H = 640; var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
    }
}