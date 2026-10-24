// P4-9 变体对照图（Editor 专用，离线渲染，不依赖运行期）
//   Unity.exe -batchmode -projectPath <proj> -executeMethod P4_9_VariantSheet.Run -quit
// 产出：E:/GUNBOND_Builds/vsheet/v_<n>_<Name>.png + 日志里每个 prefab 的材质真值
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P4_9_VariantSheet
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = "E:/GUNBOND_Builds/vsheet";

    static readonly string[] Prefabs =
    {
        "Assets/_Project/Prefabs/Enemies/Enemy_Tank_SkeletonWarrior.prefab",
        "Assets/_Project/Prefabs/Enemies/Enemy_Tank_SkeletonMage.prefab",
        "Assets/_Project/Prefabs/Enemies/Enemy_Tank_Necromancer.prefab",
        "Assets/_Project/Prefabs/Enemies/Enemy_Fast_SkeletonMinion.prefab",
        "Assets/_Project/Prefabs/Enemies/Enemy_Fast_SkeletonRogue.prefab",
        "Assets/_Project/Prefabs/Enemies/Enemy_Big_SkeletonGolem.prefab",
    };

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 关掉场景里已有敌人的逻辑，避免干扰
        foreach (var s in Object.FindObjectsOfType<EnemySpawner>()) s.enabled = false;
        foreach (var d in Object.FindObjectsOfType<LevelDirector>()) d.enabled = false;

        var camGo = new GameObject("VarSheetCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.14f);
        cam.fieldOfView = 32f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        cam.enabled = false;

        var rt = new RenderTexture(600, 760, 24, RenderTextureFormat.ARGB32);
        rt.Create();
        cam.targetTexture = rt;

        var sb = new StringBuilder();
        Vector3 basePos = new Vector3(0f, 0.05f, 0f);

        for (int i = 0; i < Prefabs.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs[i]);
            if (prefab == null) { Debug.Log("[VSHEET] missing " + Prefabs[i]); continue; }
            var go = (GameObject)Object.Instantiate(prefab, basePos, Quaternion.Euler(0f, 180f, 0f));

            // 冻结 AI，避免跑掉
            var ag = go.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (ag != null) ag.enabled = false;
            var mv = go.GetComponent<EnemyMovement>(); if (mv != null) mv.enabled = false;
            var at = go.GetComponent<EnemyAttack>(); if (at != null) at.enabled = false;

            // 相机对准这个模型
            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds(go.transform.position + Vector3.up, Vector3.one);
            if (rs.Length > 0)
            {
                b = rs[0].bounds;
                for (int k = 1; k < rs.Length; k++) b.Encapsulate(rs[k].bounds);
            }
            float dist = Mathf.Max(2.2f, b.extents.magnitude * 2.6f);
            cam.transform.position = b.center + new Vector3(0.35f, 0.25f, -dist);
            cam.transform.LookAt(b.center + new Vector3(0f, 0.02f, 0f));

            // 材质真值
            sb.Append("\n[" + i + "] " + prefab.name + "  renderers=" + rs.Length);
            var seen = new HashSet<Material>();
            for (int k = 0; k < rs.Length; k++)
            {
                if (rs[k] == null || rs[k] is ParticleSystemRenderer) continue;
                var m = rs[k].sharedMaterial;
                if (m == null || !seen.Add(m)) continue;
                sb.Append("\n     mat=" + m.name + " shader=" + (m.shader != null ? m.shader.name : "-")
                    + " gloss=" + (m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness").ToString("F2") : "-")
                    + " col=" + (m.HasProperty("_Color") ? m.GetColor("_Color").ToString("F2") : "-"));
            }

            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string path = Path.Combine(OutDir, "v_" + i + "_" + prefab.name.Replace("Enemy_", "") + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
            Debug.Log("[VSHEET] " + path);
        }

        Debug.Log("[VSHEET] DONE" + sb.ToString());
        rt.Release();
        Object.DestroyImmediate(camGo);
        EditorApplication.Exit(0);
    }
}
