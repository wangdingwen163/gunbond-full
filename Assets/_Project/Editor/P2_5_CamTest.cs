// P2.5-32 相机距离对比实验（不动任何场景内容）
using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_CamTest
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/相机距离对比", false, 92)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        var cam0 = Camera.main;
        Debug.Log("[cam] 现相机 pos=" + cam0.transform.position + " fov=" + cam0.fieldOfView + " 距玩家=" + Vector3.Distance(cam0.transform.position, Vector3.zero).ToString("F1"));
        // A: 现状
        Shot(new Vector3(1f, 15f, -22f), 30f, 60f, "cam_A_now.png");
        // B: 拉近一档
        Shot(new Vector3(0.6f, 9f, -13f), 30f, 50f, "cam_B_near.png");
        // C: 再近一档
        Shot(new Vector3(0.5f, 6.5f, -9.5f), 30f, 45f, "cam_C_nearer.png");
        // D: 更俯视 + 近
        Shot(new Vector3(0.5f, 8.5f, -8f), 42f, 45f, "cam_D_steep.png");
        Debug.Log("[cam] DONE");
        EditorApplication.Exit(0);
    }
    static void Shot(Vector3 pos, float pitch, float fov, string file)
    {
        var go = new GameObject("Cam"); var c = go.AddComponent<Camera>();
        c.fieldOfView = fov; c.transform.position = pos;
        Vector3 tgt = new Vector3(0f, 0.9f, 0f);
        c.transform.rotation = Quaternion.LookRotation(tgt - pos);
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.1f; c.farClipPlane = 300f;
        int W = 1100, H = 620;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
        float d = Vector3.Distance(pos, tgt);
        Debug.Log("[cam] " + file + "  距玩家=" + d.ToString("F1") + "m  fov=" + fov + "  ⇒ 竖直可视 " + (2f * d * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)).ToString("F1") + "m  角色占比 " + (1.8f / (2f * d * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)) * 100f).ToString("F1") + "%");
    }
}