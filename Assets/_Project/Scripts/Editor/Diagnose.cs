using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;

/// <summary>
/// 【M4 排障】无头诊断：开主场景，检查启动链所需的一切。
/// 只读，不改任何东西。
/// </summary>
public static class Diagnose
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string DbResourcePath = "Data/WeaponDatabase";

    [MenuItem("Tools/GUNBOND/诊断主场景", false, 200)]
    public static void Scene()
    {
        Scene scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
            ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);

        Debug.Log("[Diag] ===== 场景根物体 =====");
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject go = roots[i];
            Debug.Log("[Diag] root: " + go.name + "   active=" + go.activeSelf);
            Component[] cs = go.GetComponentsInChildren<Component>(true);
            int missing = 0;
            for (int j = 0; j < cs.Length; j++)
                if (cs[j] == null) missing++;
            if (missing > 0)
                Debug.Log("[Diag]   !! 该分支下有 " + missing + " 个丢失脚本（Missing Script）");
        }

        Debug.Log("[Diag] ===== 关键单例（场景里是否存在）=====");
        Debug.Log("[Diag] CoverUI       = " + UnityEngine.Object.FindObjectOfType<CoverUI>(true));
        Debug.Log("[Diag] UpgradeManager= " + UnityEngine.Object.FindObjectOfType<UpgradeManager>(true));
        Debug.Log("[Diag] GameManager   = " + UnityEngine.Object.FindObjectOfType<GameManager>(true));
        Debug.Log("[Diag] PauseMenu     = " + UnityEngine.Object.FindObjectOfType<PauseMenu>(true));
        Debug.Log("[Diag] ScoreBoard    = " + UnityEngine.Object.FindObjectOfType<ScoreBoard>(true));
        Canvas[] cv = UnityEngine.Object.FindObjectsOfType<Canvas>(true);
        Debug.Log("[Diag] Canvas 数量   = " + cv.Length + "（GunSelectUI/CoverUI 靠 FindObjectOfType<Canvas> 建面板）");

        GunManager gm = UnityEngine.Object.FindObjectOfType<GunManager>(true);
        Debug.Log("[Diag] ===== GunManager =====");
        if (gm == null)
        {
            Debug.LogError("[Diag] 场景里没有 GunManager！");
        }
        else
        {
            Debug.Log("[Diag] 挂在 '" + gm.gameObject.name + "'  activeInHierarchy=" + gm.gameObject.activeInHierarchy);
            WeaponRuntime rt = gm.GetComponentInChildren<WeaponRuntime>(true);
            Debug.Log("[Diag] 子物体里的 WeaponRuntime = " + (rt != null ? rt.gameObject.name : "null"));
            Component[] cs = gm.gameObject.GetComponentsInChildren<Component>(true);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < cs.Length; i++)
                sb.Append(cs[i] == null ? "[丢失脚本] " : (cs[i].GetType().Name + " "));
            Debug.Log("[Diag] Player 分支组件: " + sb.ToString());
        }

        Debug.Log("[Diag] ===== 数据表 Resources.Load =====");
        WeaponDatabase db = Resources.Load<WeaponDatabase>(DbResourcePath);
        if (db == null)
        {
            Debug.LogError("[Diag] Resources.Load<WeaponDatabase>(\"" + DbResourcePath + "\") = null  ← 这就是问题");
        }
        else
        {
            db.Rebuild();
            Debug.Log("[Diag] weapons=" + db.weapons.Count + "  starterWeapons=" + db.starterWeapons.Count +
                      "  recipes=" + db.recipes.Count);
            for (int i = 0; i < db.starterWeapons.Count; i++)
            {
                WeaponDefinition d = db.starterWeapons[i];
                Debug.Log("[Diag]   starter[" + i + "] = " + (d == null ? "null" : (d.id + " / " + d.displayName)));
            }
        }

        Debug.Log("[Diag] ===== 全场景丢失脚本统计 =====");
        Component[] all = UnityEngine.Object.FindObjectsOfType<Component>(true);
        int miss = 0;
        for (int i = 0; i < all.Length; i++)
            if (all[i] == null) miss++;
        Debug.Log("[Diag] 丢失脚本总数 = " + miss);
        Debug.Log("[Diag] ===== 诊断结束 =====");
    }
}
