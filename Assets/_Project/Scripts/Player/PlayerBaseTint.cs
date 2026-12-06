// 玩家基色（P4-9 第五刀 · debug-friendly）
//   玩家用的是 KayKit FBX 内嵌材质 `engineer`（Standard，_Color 纯白），没有 MPB 覆盖，
//   所以这里直接改共享材质的 _Color 即可生效。
//   环境变量 GUNBOND_PTINTSCALE 可整体缩放（取证用）。
using UnityEngine;

public class PlayerBaseTint : MonoBehaviour
{
    public static Color Tint = new Color(0.62f, 0.57f, 0.48f);

    bool done;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("PlayerBaseTint");
        DontDestroyOnLoad(go);
        go.AddComponent<PlayerBaseTint>();
    }

    void Update()
    {
        if (done) return;
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl == null) return;
        Apply(pl);
        done = true;
    }

    public static void Apply(GameObject pl)
    {
        float scale = 1f;
        string s = System.Environment.GetEnvironmentVariable("GUNBOND_PTINTSCALE");
        if (!string.IsNullOrEmpty(s)) float.TryParse(s, out scale);
        if (scale <= 0f) scale = 1f;

        Color c = Tint * scale;
        c.a = 1f;

        var rs = pl.GetComponentsInChildren<Renderer>(true);
        int n = 0;
        for (int i = 0; i < rs.Length; i++)
        {
            if (rs[i] == null || rs[i] is ParticleSystemRenderer || rs[i] is LineRenderer) continue;
            var m = rs[i].sharedMaterial;
            if (m == null) continue;
            string nm = m.name.ToLowerInvariant();
            if (!(nm.Contains("engineer") || nm.Contains("hero"))) continue;
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
            n++;
        }
        Dbg.Log("[PTINT] player tinted " + n + " renderers -> " + c.ToString("F2"));
    }
}
