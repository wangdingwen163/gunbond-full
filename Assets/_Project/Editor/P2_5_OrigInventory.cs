// P2.5-36 原版环境「逐件清单 + 编号俯视图」
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_OrigInventory
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Pf = "Assets/_Imported/Prefabs/Environment/Environment.prefab";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/原版逐件清单", false, 96)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Pf);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
        var env = GameObject.Find("ENV_Dungeon"); if (env != null) env.SetActive(false);

        // 相机（正交俯视）
        var go = new GameObject("C"); var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.transform.position = new Vector3(0.5f, 70f, 1.6f);
        cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        Bounds ab = default(Bounds); bool f0 = true;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) { if (f0) { ab = r.bounds; f0 = false; } else ab.Encapsulate(r.bounds); }
        cam.orthographicSize = Mathf.Max(ab.size.x, ab.size.z) * 0.55f;
        int W = 1400, H = 1400;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.08f, 0.08f, 0.10f, 1f);
        cam.cullingMask = -1; cam.nearClipPlane = 0.1f; cam.farClipPlane = 400f;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, "orig_label_base.png"), tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;

        // 清单
        var sb = new StringBuilder();
        sb.AppendLine("# 原版环境逐件清单（编号 = 编号图上的数字）");
        sb.AppendLine("# 相机: ortho pos=(0.5,70,1.6) size=" + cam.orthographicSize.ToString("F2") + " 图 " + W + "x" + H);
        sb.AppendLine("idx,name,path,worldX,worldY,worldZ,rotY,scaleX,sizeX,sizeY,sizeZ,screenX,screenY,visible");
        int i = 0;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            Mesh m = null;
            if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); m = mf != null ? mf.sharedMesh : null; }
            else if (r is SkinnedMeshRenderer sm) m = sm.sharedMesh;
            bool vis = r.enabled && m != null;
            if (!vis) continue;
            var b = r.bounds;
            var sp = cam.WorldToScreenPoint(b.center);
            i++;
            sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0},{1},{2},{3:F2},{4:F2},{5:F2},{6:F0},{7:F2},{8:F2},{9:F2},{10:F2},{11:F0},{12:F0},{13}",
                i, r.name, Path1(r.transform), b.center.x, b.center.y, b.center.z,
                r.transform.eulerAngles.y, r.transform.lossyScale.x, b.size.x, b.size.y, b.size.z,
                sp.x, H - sp.y, "yes"));
        }
        sb.AppendLine();
        sb.AppendLine("# ---- 只有碰撞体、没有网格的节点（不可见，仅供你来对照）----");
        foreach (var t in inst.GetComponentsInChildren<Transform>(true))
        {
            bool hasRend = t.GetComponent<Renderer>() != null;
            bool hasCol = t.GetComponent<Collider>() != null;
            if (hasCol && !hasRend)
            {
                int nc = t.GetComponentsInChildren<Collider>(true).Length;
                sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "# 碰撞体: {0}  世界位置=({1:F2},{2:F2},{3:F2})  自带碰撞数={4}", Path1(t), t.position.x, t.position.y, t.position.z, nc));
            }
        }
        File.WriteAllText(Path.Combine(OutDir, "orig_inventory.csv"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[orig2] 可见件=" + i + "  图=orig_label_base.png");
        Object.DestroyImmediate(inst); Object.DestroyImmediate(go);
        Debug.Log("[orig2] DONE (未保存)");
        EditorApplication.Exit(0);
    }
    static string Path1(Transform t) { string s = t.name; int g = 0; while (t.parent != null && g < 12) { t = t.parent; s = t.name + "/" + s; g++; } return s; }
}