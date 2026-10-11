// P2.5-59b 边界落地复验（只读·不保存）+ 落地实拍
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_VoidVerify
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\边界v2";

    static GameObject player; static Vector3 offset, camRotEuler; static float camFov, camFar;
    static Camera cam;

    [MenuItem("Tools/GUNBOND/边界-落地复验(只读)", false, 65)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch { }
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder(); sb.AppendLine("== 边界落地复验 ==");

        cam = Camera.main; player = GameObject.FindGameObjectWithTag("Player");
        offset = cam.transform.position - player.transform.position;
        camRotEuler = cam.transform.eulerAngles; camFov = cam.fieldOfView; camFar = cam.farClipPlane;

        var fb = GameObject.Find("FloorBase");
        var fbR = fb != null ? fb.GetComponent<Renderer>() : null;
        sb.AppendLine("FloorBase       : 存在=" + (fb != null) + "  可见=" + (fbR != null && fbR.enabled)
            + "  MeshCollider=" + (fb != null && fb.GetComponent<Collider>() != null)
            + "  材质=" + (fbR != null && fbR.sharedMaterial != null ? fbR.sharedMaterial.name : "null"));
        sb.AppendLine("M_Void 色       : " + Col("Assets/_Project/Art/Generated/Materials/M_Void.mat"));
        sb.AppendLine("M_Abyss 色      : " + Col("Assets/_Project/Art/Generated/Materials/M_Abyss.mat"));
        sb.AppendLine("M_Skybox        : " + Col("Assets/_Project/Art/Generated/Materials/M_Skybox.mat", "_GroundColor"));
        sb.AppendLine("RenderSettings.skybox = " + (RenderSettings.skybox != null ? RenderSettings.skybox.name + " (" + AssetDatabase.GetAssetPath(RenderSettings.skybox) + ")" : "null"));
        sb.AppendLine("雾              : on=" + RenderSettings.fog + " mode=" + RenderSettings.fogMode + " 色=" + RenderSettings.fogColor
            + " " + RenderSettings.fogStartDistance.ToString("F0") + "→" + RenderSettings.fogEndDistance.ToString("F0"));
        var dirt = GameObject.Find("VoidDirtRing");
        sb.AppendLine("VoidDirtRing    : " + (dirt == null ? "已删除 ✓" : "!! 仍存在 " + dirt.transform.childCount + " 件"));
        var ab = GameObject.Find("AbyssFloor");
        if (ab == null) sb.AppendLine("AbyssFloor      : !! 不存在");
        else
        {
            var b = B(ab);
            sb.AppendLine("AbyssFloor      : 存在  pos=" + ab.transform.position.ToString("F1") + "  scale=" + ab.transform.localScale.ToString("F1")
                + "  世界尺寸=" + b.size.ToString("F1") + "  碰撞体=" + (ab.GetComponent<Collider>() != null)
                + "  材质=" + (ab.GetComponent<Renderer>() != null && ab.GetComponent<Renderer>().sharedMaterial != null ? ab.GetComponent<Renderer>().sharedMaterial.name : "null"));
        }
        sb.AppendLine("相机            : pos=" + cam.transform.position.ToString("F2") + " euler=" + camRotEuler.ToString("F1") + " fov=" + camFov.ToString("F0") + " clear=" + cam.clearFlags);

        // 实拍
        Follow(new Vector3(0f, player.transform.position.y, -38.6f)); Render("F1_南墙根");
        Follow(new Vector3(0f, player.transform.position.y, 0f));      Render("F2_中央");
        Follow(new Vector3(-38.6f, player.transform.position.y, 0f));  Render("F3_西墙根");
        Follow(new Vector3(0f, player.transform.position.y, 38.6f));   Render("F4_北墙根");
        Follow(new Vector3(0f, player.transform.position.y, 0f));

        File.WriteAllText(Path.Combine(OutDir, "land_E_verify.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[Verify]\n" + sb.ToString());
    }

    static string Col(string path) { return Col(path, "_Color"); }
    static string Col(string path, string prop)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) return "!! 缺失";
        return m.HasProperty(prop) ? m.GetColor(prop).ToString() : "无 " + prop;
    }

    static void Follow(Vector3 p) { if (player != null) player.transform.position = p; if (cam != null) { cam.transform.position = p + offset; cam.transform.rotation = Quaternion.Euler(camRotEuler); } }

    static void Render(string file)
    {
        var go = new GameObject("VCam");
        var c = go.AddComponent<Camera>();
        c.transform.position = cam.transform.position; c.transform.rotation = cam.transform.rotation;
        c.fieldOfView = camFov; c.clearFlags = cam.clearFlags; c.backgroundColor = cam.backgroundColor;
        c.nearClipPlane = 0.05f; c.farClipPlane = Mathf.Max(camFar, 200f); c.cullingMask = -1; c.allowHDR = false;
        int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, "landed_" + file + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
    }

    static Bounds B(GameObject root)
    {
        bool first = true; Bounds b = default(Bounds);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        { if (r == null || r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
}
