// P4-9 enemy tint helper (ASCII only)
//   GUNBOND_ENEMYTINT=1           -> enable
//   GUNBOND_TINTMODE=simple       -> only set _Color on the existing (KayKit "skeleton") material instances
//   GUNBOND_TINTMODE=toon|unset   -> swap to a GUNBOND/ToonLit material instance
using UnityEngine;

public static class EnemyTintUtil
{
    static readonly Color[] RoleColors =
    {
        new Color(0.72f, 0.66f, 0.58f),   // 0 Fast  (rabbit) low-sat warm grey
        new Color(0.34f, 0.26f, 0.20f),   // 1 Tank  (bear)   dark brown
        new Color(0.44f, 0.50f, 0.60f)    // 2 Big   (elephant) slate blue
    };

    static Material[] roleMats;

    public static void Apply(GameObject go)
    {
        if (go == null) return;
        string n = go.name ?? "";
        int role = n.Contains("Fast") ? 0 : n.Contains("Tank") ? 1 : n.Contains("Big") ? 2 : -1;
        if (role < 0) return;

        string mode = System.Environment.GetEnvironmentVariable("GUNBOND_TINTMODE");
        if (mode == "simple") ApplySimple(go, RoleColors[role]);
        else ApplyToon(go, role);
    }

    static void ApplySimple(GameObject go, Color c)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            if (rs[i] == null || rs[i] is ParticleSystemRenderer) continue;
            var mats = rs[i].materials;   // instance copies, never touch shared assets
            for (int k = 0; k < mats.Length; k++)
            {
                var m = mats[k];
                if (m == null) continue;
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            }
        }
        Debug.Log("[TINT] simple " + go.name + " -> " + c.ToString("F2"));
    }

    static void ApplyToon(GameObject go, int role)
    {
        if (roleMats == null) roleMats = new Material[3];
        if (roleMats[role] == null)
        {
            // Shader.Find is unreliable in a player build; use a Resources material as the template
            var baseMat = Resources.Load<Material>("GUNBOND/M_Bean_Dash");
            if (baseMat == null) { Debug.LogWarning("[TINT] template material missing"); return; }
            var m = new Material(baseMat);
            m.name = "M_EnemyRole_" + role;
            m.SetColor("_Color", RoleColors[role]);
            m.SetFloat("_EmissionStrength", 0.05f);
            m.SetFloat("_RampSteps", 3f);
            m.SetFloat("_RampLow", 0.45f);
            m.SetFloat("_RimStrength", 0.12f);
            m.SetFloat("_OutlineWidth", 0.02f);
            roleMats[role] = m;
        }

        var rs = go.GetComponentsInChildren<Renderer>(true);
        int n = 0;
        for (int i = 0; i < rs.Length; i++)
        {
            if (rs[i] == null || rs[i] is ParticleSystemRenderer) continue;
            rs[i].sharedMaterial = roleMats[role];
            n++;
        }
        Debug.Log("[TINT] toon " + go.name + " -> role " + role + " renderers " + n);
    }
}
