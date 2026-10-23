// P4-9 第二刀：① 接触阴影（blob shadow）② 三组视觉锚点道具
//
// 约束（鼎文 2026-10-23 定）：不新生成美术，只用工程里现成的 KayKit Dungeon 件。
// 遮挡红线（俯角 30° ⇒ 遮挡带 = h × 1.732）：场内脏东西高度一律 ≤ 1.1m，
// 即站在后面 0.3m 处也只遮到 0.93m（脚到腰），头和准星始终可见。
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class P4_9_Props
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ArtDir = "Assets/_Project/Art/KayKit/Dungeon";
    const string OutPath = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\p4_9_props_report.txt";
    const float GROUND_TOP = ContactShadow.DefaultGroundY;   // 0.272（地砖顶面）

    // 三组锚点：位置都在出生点 8~10m 半径内（开局镜头可见），组内 4~5 件
    struct Piece { public string obj; public float dx, dz, h, ry; }
    struct Group { public string name; public float x, z; public Piece[] pieces; }

    static readonly Group[] Groups =
    {
        new Group { name = "A_补给角", x = -8.6f, z = -5.6f, pieces = new[]
        {
            new Piece { obj = "barrel_small",  dx = -0.85f, dz =  0.15f, h = 1.05f, ry = 12f },
            new Piece { obj = "barrel_small",  dx = -0.75f, dz =  1.35f, h = 1.00f, ry = 250f },
            new Piece { obj = "box_small",     dx =  0.95f, dz =  0.55f, h = 0.95f, ry = 20f },
            new Piece { obj = "plate_stack",   dx =  1.95f, dz = -0.75f, h = 0.22f, ry = 0f },
            new Piece { obj = "bottle_A_brown",dx =  2.45f, dz =  0.15f, h = 0.34f, ry = 40f },
        }},
        new Group { name = "B_断木废墟", x = 8.2f, z = -8.4f, pieces = new[]
        {
            new Piece { obj = "trunk_small_A",            dx = -0.60f, dz =  0.30f, h = 0.55f, ry = 25f },
            new Piece { obj = "floor_tile_small_broken_A",dx =  0.90f, dz = -0.70f, h = 0.14f, ry = 0f },
            new Piece { obj = "floor_dirt_small_rocky",   dx = -1.80f, dz = -0.90f, h = 0.10f, ry = 70f },
            new Piece { obj = "spikes",                   dx =  1.95f, dz =  0.95f, h = 0.38f, ry = 0f },
            new Piece { obj = "barrel_small",             dx =  2.30f, dz = -1.30f, h = 0.85f, ry = 305f },
        }},
        new Group { name = "C_酒馆角落", x = -9.4f, z = 8.2f, pieces = new[]
        {
            new Piece { obj = "table_small",  dx =  0.00f, dz =  0.00f, h = 1.10f, ry = 18f },
            new Piece { obj = "stool",        dx =  1.55f, dz =  0.75f, h = 0.75f, ry = 0f },
            new Piece { obj = "bottle_B_green", dx = -0.25f, dz = -1.35f, h = 0.34f, ry = 0f },
            new Piece { obj = "plate_food_A", dx =  1.20f, dz = -1.10f, h = 0.22f, ry = 0f },
            new Piece { obj = "candle_triple",dx = -1.35f, dz =  0.95f, h = 0.32f, ry = 0f },
        }},
    };

    [MenuItem("Tools/GUNBOND/P4-9 道具+接触阴影（会保存场景）", false, 31)]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("== P4-9 三组锚点 + 接触阴影 ==");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) { Debug.LogError("[P4-9] 没找到 ENV_Dungeon"); return; }

        // 幂等：先删旧的
        var oldRoot = env.transform.Find("Anchors");
        if (oldRoot != null) Object.DestroyImmediate(oldRoot.gameObject);
        var oldPS = GameObject.Find("GB_PlayerShadow");
        if (oldPS != null) Object.DestroyImmediate(oldPS);

        // 取一份现成 Cover 件的材质当模板（保证和场地其余件一致）
        Material proto = null;
        var cover = env.transform.Find("Cover");
        if (cover != null)
            foreach (var r in cover.GetComponentsInChildren<Renderer>(true))
            { if (r.sharedMaterial != null && !r.sharedMaterial.shader.name.Contains("InternalError")) { proto = r.sharedMaterial; break; } }

        var root = new GameObject("Anchors");
        root.transform.SetParent(env.transform, false);

        int made = 0;
        foreach (var g in Groups)
        {
            var gRoot = new GameObject(g.name);
            gRoot.transform.SetParent(root.transform, false);
            gRoot.transform.position = new Vector3(g.x, GROUND_TOP, g.z);
            sb.AppendLine("-- " + g.name + " @" + g.x + "," + g.z);
            foreach (var pc in g.pieces)
            {
                var go = Spawn(pc.obj, gRoot.transform, new Vector3(pc.dx, 0f, pc.dz), pc.h, pc.ry);
                if (go == null) { sb.AppendLine("   X " + pc.obj + " 缺失"); continue; }
                made++;

                var b = Union(go);
                SetMat(go, proto);
                AddSolid(go, b);
                AddShadow(go, b);
                sb.AppendLine("   . " + pc.obj + " h=" + b.size.y.ToString("F2") + " size=" + b.size.ToString("F2")
                    + " maxY=" + b.max.y.ToString("F2"));
            }
        }

        // 玩家接触阴影（运行时跟随）
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            var ps = new GameObject("GB_PlayerShadow");
            ps.transform.SetParent(player.transform, false);
            var cs = ps.AddComponent<ContactShadow>();
            cs.followOwner = true;
            cs.diameter = 1.45f;
            cs.opacity = 0.62f;
            cs.fadeHeight = 2.5f;
            sb.AppendLine("player shadow ok");
        }
        else sb.AppendLine("!! player 没找到");
        // 已有 16 件 Cover 道具也补接触影（它们此前只有方向光投影，底部同样发飘）
        int coverShadow = 0;
        if (cover != null)
            foreach (Transform c in cover)
            {
                if (c.Find("Shadow") != null) continue;
                var b = Union(c.gameObject);
                AddShadow(c.gameObject, b);
                coverShadow++;
            }
        sb.AppendLine("cover shadows=" + coverShadow);

        UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("props=" + made + "  scene saved");

        File.WriteAllText(OutPath, sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[P4-9-PROPS] DONE");
    }

    // ------------------------------------------------------------------ 工具

    static GameObject Spawn(string objName, Transform parent, Vector3 localXZ, float targetH, float rotY)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ArtDir + "/" + objName + ".obj");
        if (asset == null) return null;
        var inst = (GameObject)Object.Instantiate(asset, parent);
        inst.name = objName;
        foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        SetLayer(inst, 0);

        var b = Union(inst);
        float s = b.size.y > 1e-4f ? targetH / b.size.y : 1f;
        inst.transform.localScale = Vector3.one * s;

        // 摆位：先把包围盒底面对齐 y=0、中心对齐本地 XZ，再平移
        var b2 = Union(inst);
        Vector3 delta = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
        // 旋转后重新量一次，按世界偏移摆放
        var b3 = Union(inst);
        Vector3 want = parent.position + localXZ;
        want.y = GROUND_TOP;
        inst.transform.position += new Vector3(want.x - b3.center.x, 0f, want.z - b3.center.z);
        inst.transform.position += new Vector3(0f, want.y - Union(inst).min.y + 0.002f, 0f);
        return inst;
    }

    static void SetMat(GameObject go, Material proto)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (proto != null) { r.sharedMaterial = proto; continue; }
            var m = r.sharedMaterial;
            if (m == null || m.shader == null || m.shader.name.Contains("InternalError"))
                r.sharedMaterial = new Material(Shader.Find("Standard"));
        }
    }

    /// <summary>加实体碰撞 + NavMesh 雕刻（玩家要绕行、敌人自动绕开；不用重烘整张 NavMesh 的代价也在这）</summary>
    static void AddSolid(GameObject go, Bounds worldB)
    {
        var bc = go.AddComponent<BoxCollider>();
        var local = LocalAABB(go);
        bc.center = local.center;
        bc.size = local.size;

        // 扁平件（碎地/盘堆）不加障碍，踩过去就行
        if (worldB.size.y >= 0.30f)
        {
            var ob = go.AddComponent<NavMeshObstacle>();
            ob.shape = NavMeshObstacleShape.Box;
            ob.center = local.center;
            ob.size = local.size;
            ob.carving = true;
        }
    }

    /// <summary>静态接触阴影：直径略大于脚印，透明度按高度分档</summary>
    static void AddShadow(GameObject go, Bounds worldB)
    {
        float foot = Mathf.Max(worldB.size.x, worldB.size.z);
        var sh = new GameObject("Shadow");
        sh.transform.SetParent(go.transform, false);
        var cs = sh.AddComponent<ContactShadow>();
        cs.followOwner = false;
        cs.diameter = Mathf.Clamp(foot * 1.12f, 0.5f, 6f);
        // 矮件影子实一点，高件淡一点（避免大块死黑）
        cs.opacity = Mathf.Lerp(0.52f, 0.34f, Mathf.InverseLerp(0.1f, 1.1f, worldB.size.y));
    }

    /// <summary>根局部坐标下的 AABB（用 Renderer.localBounds 8 角，避免旋转被算两次）</summary>
    static Bounds LocalAABB(GameObject root)
    {
        bool first = true; Bounds acc = default;
        var toRoot = root.transform.worldToLocalMatrix;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var lb = r.localBounds;
            var m = toRoot * r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3(
                    (i & 1) == 0 ? lb.min.x : lb.max.x,
                    (i & 2) == 0 ? lb.min.y : lb.max.y,
                    (i & 4) == 0 ? lb.min.z : lb.max.z);
                var p = m.MultiplyPoint3x4(c);
                if (first) { acc = new Bounds(p, Vector3.zero); first = false; }
                else acc.Encapsulate(p);
            }
        }
        if (first) acc = new Bounds(Vector3.zero, Vector3.one * 0.5f);
        return acc;
    }

    static void SetLayer(GameObject go, int l) { go.layer = l; foreach (Transform t in go.transform) SetLayer(t.gameObject, l); }

    static Bounds Union(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        if (first) b = new Bounds(root.transform.position, Vector3.one * 0.4f);
        return b;
    }
}
