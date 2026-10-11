// P2.5-75b 【只读取证】分裂命中审计 v2：逐碰撞体 + Physics.SyncTransforms（v1 的 0.5 读数是陈旧值）
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_SplitAudit
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    static readonly string[] Prefabs = new[]
    {
        "Assets/_Project/Prefabs/Enemies/Enemy_Fast_SkeletonMinion.prefab",
        "Assets/_Project/Prefabs/Enemies/Enemy_Tank_SkeletonMage.prefab",
        "Assets/_Project/Prefabs/Enemies/Enemy_Big_SkeletonGolem.prefab",
    };

    [MenuItem("Tools/GUNBOND/P2.5-75 分裂命中审计")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("==== [SPLIT] 分裂命中审计 v2 ====");
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);

        float muzzleY = float.NaN;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            foreach (var t in player.GetComponentsInChildren<Transform>(true))
                if (t.name == "MuzzlePoint") muzzleY = t.position.y;
            sb.AppendLine("[SPLIT] 枪口高度 muzzleY = " + muzzleY.ToString("F4") + " m");
        }

        foreach (var path in Prefabs)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { sb.AppendLine("[SPLIT] !! 缺 " + path); continue; }
            string label = System.IO.Path.GetFileNameWithoutExtension(path);

            foreach (float mul in new[] { 1f, 0.5f })
            {
                var go = (GameObject)Object.Instantiate(asset, Vector3.zero, Quaternion.identity);
                go.transform.localScale = go.transform.localScale * mul;
                Physics.SyncTransforms();          // ★ 关键：不同步就是陈旧 bounds

                sb.AppendLine(string.Format("[SPLIT] --- {0}  x{1:0.##}  根lossyScale={2} ---",
                    label, mul, go.transform.lossyScale.ToString("F3")));
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                {
                    var caps = c as CapsuleCollider; var box = c as BoxCollider; var sph = c as SphereCollider;
                    string extra = caps != null ? ("Capsule h=" + caps.height.ToString("F3") + " r=" + caps.radius.ToString("F3") + " c=" + caps.center.ToString("F3"))
                                 : box != null ? ("Box size=" + box.size.ToString("F3") + " c=" + box.center.ToString("F3"))
                                 : sph != null ? ("Sphere r=" + sph.radius.ToString("F3") + " c=" + sph.center.ToString("F3"))
                                 : c.GetType().Name;
                    sb.AppendLine(string.Format(
                        "[SPLIT]     {0} trig={1} 局部scale={2}  世界Y=[{3:F3}..{4:F3}] 高={5:F3}   {6}",
                        c.GetType().Name, c.isTrigger, c.transform.lossyScale.ToString("F3"),
                        c.bounds.min.y, c.bounds.max.y, c.bounds.max.y - c.bounds.min.y, extra));
                }
                float top = float.MinValue;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) top = Mathf.Max(top, c.bounds.max.y);
                if (!float.IsNaN(muzzleY))
                    sb.AppendLine(string.Format("[SPLIT]     => 最高碰撞体顶 {0:F3} vs 枪口 {1:F3}  ⇒ 水平弹道{2}",
                        top, muzzleY, top >= muzzleY ? "【命中】" : "【从头顶飞过 · 打不中】"));
                Object.DestroyImmediate(go);
            }
        }
        sb.AppendLine("==== [SPLIT] end ====");
        Debug.Log(sb.ToString());
        EditorApplication.Exit(0);
    }
}
