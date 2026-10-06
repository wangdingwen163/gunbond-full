// P2.5-20c 修掉落物尺寸 + 抬玩家到地砖面 + 枪的隔离截图判定
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_Fix20
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string Prefab = "Assets/_Project/Prefabs/Pickups/Drop_Material.prefab";
    const string SrcStone = "Assets/_Imported/VFX/ExplosionEffect/Prefebs/Meshes/stone 01.prefab";
    const float TILE_TOP = 0.1875f;
    const float DROP_H = 0.35f;

    [MenuItem("Tools/GUNBOND/P2.5-20c 修掉落+抬玩家+枪判定", false, 66)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);

        // ---------- A) 掉落物：用 mesh 原始包围盒算缩放，缩放在 Visual 上 ----------
        sb.AppendLine("== A) 掉落物 ==");
        var stone = AssetDatabase.LoadAssetAtPath<GameObject>(SrcStone);
        var smf = stone != null ? stone.GetComponentInChildren<MeshFilter>(true) : null;
        var smr = stone != null ? stone.GetComponentInChildren<MeshRenderer>(true) : null;
        var mesh = smf != null ? smf.sharedMesh : null;
        float rawH = mesh != null ? mesh.bounds.size.y : 1f;
        float k = DROP_H / Mathf.Max(0.0001f, rawH);
        sb.AppendLine(string.Format("  mesh={0} 原始高={1:F4}m -> 缩放 {2:F5} => {3:F3}m", mesh != null ? mesh.name : "<null>", rawH, k, rawH * k));
        var root = PrefabUtility.LoadPrefabContents(Prefab);
        for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
        root.transform.localScale = Vector3.one;
        var vis = new GameObject("Visual"); vis.transform.SetParent(root.transform, false);
        var vmf = vis.AddComponent<MeshFilter>(); vmf.sharedMesh = mesh;
        var vmr = vis.AddComponent<MeshRenderer>(); vmr.sharedMaterial = smr != null ? smr.sharedMaterial : null;
        vis.transform.localScale = Vector3.one * k;
        foreach (var c in root.GetComponents<Light>()) Object.DestroyImmediate(c);
        var di = root.GetComponent<DropItem>(); if (di == null) di = root.AddComponent<DropItem>();
        di.attractDistance = 4.5f; di.vacuumSpeed = 9f; di.heightFloat = 0.30f;
        PrefabUtility.SaveAsPrefabAsset(root, Prefab); PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        var chk = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        var inst = (GameObject)Object.Instantiate(chk);
        Bounds b2 = default; bool f2 = true;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) { if (f2) { b2 = r.bounds; f2 = false; } else b2.Encapsulate(r.bounds); }
        sb.AppendLine(string.Format("  成品尺寸 = {0:F3} x {1:F3} x {2:F3} m  (目标高 {3:F2})", b2.size.x, b2.size.y, b2.size.z, DROP_H));
        var mats = ""; foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) mats += (m == null ? "<null>" : m.name) + ",";
        sb.AppendLine("  材质 = " + mats);
        Object.DestroyImmediate(inst);

        // ---------- B) 玩家可视件抬到地砖面 ----------
        sb.AppendLine("");
        sb.AppendLine("== B) 玩家抬升 ==");
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null)
        {
            var ve = pl.transform.Find("Visual_Engineer");
            if (ve != null)
            {
                float minY = float.MaxValue;
                foreach (var r in ve.GetComponentsInChildren<Renderer>(true)) minY = Mathf.Min(minY, r.bounds.min.y);
                float parentScale = ve.parent.lossyScale.y;
                float d = (TILE_TOP - minY) / Mathf.Max(0.0001f, parentScale);
                sb.AppendLine(string.Format("  抬升前 可视件最低 y = {0:F4}  (地砖面 {1:F4}) -> 需抬 {2:F4}m", minY, TILE_TOP, TILE_TOP - minY));
                var lp = ve.localPosition; lp.y += d; ve.localPosition = lp;
                float minY2 = float.MaxValue, maxY2 = float.MinValue;
                foreach (var r in ve.GetComponentsInChildren<Renderer>(true)) { minY2 = Mathf.Min(minY2, r.bounds.min.y); maxY2 = Mathf.Max(maxY2, r.bounds.max.y); }
                sb.AppendLine(string.Format("  抬升后 可视件最低 y = {0:F4}  最高 {1:F4}  身高 {2:F3}m", minY2, maxY2, maxY2 - minY2));
                sb.AppendLine("  Visual_Engineer.localPosition = " + ve.localPosition);
            }
            else sb.AppendLine("  !! 找不到 Visual_Engineer");
        }

        // ---------- C) 枪的判定 ----------
        sb.AppendLine("");
        sb.AppendLine("== C) 枪判定 ==");
        Transform rifle = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true)) if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
        if (rifle != null)
        {
            sb.AppendLine("  路径 = " + rifle.name + "  active链 = " + rifle.gameObject.activeInHierarchy + "  layer = " + rifle.gameObject.layer);
            var rr = rifle.GetComponent<Renderer>();
            if (rr != null)
            {
                sb.AppendLine(string.Format("  renderer.enabled={0}  mesh={1}  mats={2}",
                    rr.enabled,
                    rr is MeshRenderer ? (rr.GetComponent<MeshFilter>().sharedMesh != null ? rr.GetComponent<MeshFilter>().sharedMesh.name : "<null>") : "?",
                    rr.sharedMaterial != null ? rr.sharedMaterial.name + "(shader " + rr.sharedMaterial.shader.name + ")" : "<null>"));
                sb.AppendLine("  世界包围盒 center=" + rr.bounds.center.ToString("F3") + " size=" + rr.bounds.size.ToString("F3"));
            }
        }
        else sb.AppendLine("  !! 找不到 Gun_SpaceRanger_Rifle");

        // ---------- D) 截图 ----------
        sb.AppendLine("");
        sb.AppendLine("== D) 截图 ==");
        var cam = Camera.main;
        var p = pl != null ? pl.transform.position : Vector3.zero;
        Shot(p + new Vector3(2.2f, 2.4f, -3.2f), Look(p + new Vector3(2.2f, 2.4f, -3.2f), p + Vector3.up * 0.6f), 45f, "v20_34.png");
        Shot(p + new Vector3(0f, 3.2f, -5.5f), Look(p + new Vector3(0f, 3.2f, -5.5f), p + Vector3.up * 0.5f), 40f, "v20_back.png");
        Shot(p + new Vector3(3.5f, 1.2f, 0.2f), Look(p + new Vector3(3.5f, 1.2f, 0.2f), p + Vector3.up * 0.6f), 35f, "v20_side.png");
        // 只留枪
        if (rifle != null)
        {
            var all = Object.FindObjectsOfType<Renderer>(true);
            var st = new List<bool>();
            foreach (var r in all) { st.Add(r.enabled); r.enabled = (r.transform == rifle || r.transform.IsChildOf(rifle)); }
            Shot(p + new Vector3(1.6f, 1.2f, -1.5f), Look(p + new Vector3(1.6f, 1.2f, -1.5f), p + Vector3.up * 0.7f), 45f, "v20_onlygun.png");
            for (int i = 0; i < all.Length; i++) if (all[i] != null) all[i].enabled = st[i];
            sb.AppendLine("  已出 v20_onlygun.png（场景只留枪）");
        }
        Shot(cam.transform.position, cam.transform.rotation, cam.fieldOfView, "v20_game.png");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");

        File.WriteAllText(Path.Combine(OutDir, "fix20_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[P2.5-20c] DONE");
        EditorApplication.Exit(0);
    }

    static Quaternion Look(Vector3 from, Vector3 to) { return Quaternion.LookRotation(to - from); }

    static void Shot(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("ShotCam");
        var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot; c.fieldOfView = fov;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.10f, 0.10f, 0.12f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.03f; c.farClipPlane = 300f;
        int W = 1024, H = 640;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(go);
        Debug.Log("[shot] " + file);
    }
}