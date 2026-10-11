// P2.5-76 【只读验收】低位补偿验证：分裂怪能否被命中 + 掩体规则是否被破坏
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_AssistAudit
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string EnemyFast = "Assets/_Project/Prefabs/Enemies/Enemy_Fast_SkeletonMinion.prefab";

    [MenuItem("Tools/GUNBOND/P2.5-76 低位补偿验证")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("==== [ASSIST] 低位补偿验证 ====");
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);

        var wr = Object.FindObjectOfType<WeaponRuntime>();
        if (wr == null) { sb.AppendLine("[ASSIST] !! 找不到 WeaponRuntime"); Debug.Log(sb.ToString()); EditorApplication.Exit(1); return; }

        Vector3 origin = wr.transform.position;
        Vector3 dir = wr.transform.forward;
        int mask = LayerMask.GetMask("shootable");
        float dist = 60f;
        sb.AppendLine("[ASSIST] 开火原点 = " + origin.ToString("F4") + "  方向 = " + dir.ToString("F4"));
        sb.AppendLine("[ASSIST] 方向 Y 分量 = " + dir.y.ToString("F4") + " （0 = 纯水平）  mask(shootable)=" + mask);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyFast);
        if (prefab == null) { sb.AppendLine("[ASSIST] !! 缺敌 prefab"); Debug.Log(sb.ToString()); EditorApplication.Exit(1); return; }

        // ---------- 用例1/2/3：无掩体 ----------
        foreach (float mul in new[] { 1f, 0.5f })
        {
            Vector3 spawn = origin + dir * 8f;
            spawn.y = 0f;                       // ★ 敌人要站在地面上（上一版摆到枪口高度 → 用例失效）
            var go = (GameObject)Object.Instantiate(prefab, spawn, Quaternion.identity);
            go.transform.localScale = go.transform.localScale * mul;
            Physics.SyncTransforms();
            float cmin = float.MaxValue, cmax = float.MinValue;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) { cmin = Mathf.Min(cmin, c.bounds.min.y); cmax = Mathf.Max(cmax, c.bounds.max.y); }
            sb.AppendLine(string.Format("[ASSIST]     实际碰撞体世界Y = [{0:F3}..{1:F3}]", cmin, cmax));

            RaycastHit h1;
            bool oldHit = CombatUtil.Hitscan(origin, dir, dist, mask, out h1);
            RaycastHit h2;
            bool newHit = CombatUtil.HitscanAssist(origin, dir, dist, mask, out h2);

            sb.AppendLine(string.Format("[ASSIST] 敌人 x{0:0.##}  旧(裸射线)={1} {2}  新(带补偿)={3} {4}",
                mul,
                oldHit ? "命中" : "未命中", oldHit ? h1.collider.name + " y=" + h1.point.y.ToString("F3") : "",
                newHit ? "命中" : "未命中", newHit ? h2.collider.name + " y=" + h2.point.y.ToString("F3") : ""));
            var eh = newHit ? h2.collider.GetComponentInParent<EnemyHealth>() : null;
            sb.AppendLine(string.Format("[ASSIST]     → 新路径命中敌人 = {0}  命中高度 {1:F3}  参考: 补偿线高度 {2:F3}",
                eh != null ? "是" : "否", newHit ? h2.point.y : 0f, origin.y - CombatUtil.LowAssistDrop));
            Object.DestroyImmediate(go);
        }

        // ---------- 用例4：主射线被掩体挡住 ⇒ 不许补偿 ----------
        Vector3 epos = origin + dir * 9f; epos.y = 0f;
        var enemy = (GameObject)Object.Instantiate(prefab, epos, Quaternion.identity);
        enemy.transform.localScale = enemy.transform.localScale * 0.5f;
        Physics.SyncTransforms();

        var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.name = "__ASSIST_COVER__";
        cover.layer = LayerMask.NameToLayer("shootable");
        Vector3 cpos = origin + dir * 4f; cpos.y = 1.0f;      // ★ 掩体要挡住主射线(1.063)，不是飘在上面
        cover.transform.position = cpos;
        cover.transform.localScale = new Vector3(2f, 0.5f, 0.6f);
        Physics.SyncTransforms();

        RaycastHit hc;
        bool coverHit = CombatUtil.HitscanAssist(origin, dir, dist, mask, out hc);
        sb.AppendLine(string.Format("[ASSIST] 掩体用例：主射线被挡 ⇒ 新路径命中 = {0}，命中物 = {1}（应为掩体，不是敌人）",
            coverHit ? "是" : "否", coverHit ? hc.collider.name : "-"));
        var ehc = coverHit ? hc.collider.GetComponentInParent<EnemyHealth>() : null;
        sb.AppendLine("[ASSIST]     → 掩体规则" + (ehc == null ? "保持（没打到掩体后的敌人）" : "!! 被破坏"));
        Object.DestroyImmediate(cover);
        Object.DestroyImmediate(enemy);

        sb.AppendLine("==== [ASSIST] end ====");
        Debug.Log(sb.ToString());
        EditorApplication.Exit(0);
    }
}
