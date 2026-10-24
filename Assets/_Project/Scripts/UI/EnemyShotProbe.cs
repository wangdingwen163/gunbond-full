// P4-9 enemy-color shot probe (debug only, env-gated)
//   set GUNBOND_ENEMYSHOT=1 && GUNBOND.exe
//   at t=1.0s: hide overlay canvases, force state to Playing
//   at t=SHOT_AT (default 12s): log enemy screen positions, screenshot -> scene_enemies.png, quit
// No gameplay effect unless GUNBOND_ENEMYSHOT=1.
using System.IO;
using System.Text;
using UnityEngine;

public class EnemyShotProbe : MonoBehaviour
{
    static EnemyShotProbe inst;
    float t0 = -1f;
    bool pushed;
    static bool loggedShader;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GUNBOND_ENEMYSHOT") != "1") return;
        if (inst != null) return;
        var go = new GameObject("EnemyShotProbe");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<EnemyShotProbe>();
    }

    static float EnvF(string k, float dflt)
    {
        string s = System.Environment.GetEnvironmentVariable(k);
        float v;
        if (!string.IsNullOrEmpty(s) && float.TryParse(s, out v)) return v;
        return dflt;
    }

    void Update()
    {
        if (t0 < 0f) t0 = Time.realtimeSinceStartup;
        float el = Time.realtimeSinceStartup - t0;

        if (!pushed && el > 1.0f)
        {
            pushed = true;
            var cov = GameObject.Find("GunbondCover");
            if (cov != null) cov.SetActive(false);
            CoverUI.isOpen = false;
            var gsu = Object.FindObjectOfType<GunSelectUI>();
            if (gsu != null) { try { gsu.Hide(); } catch { } }
            var um = UpgradeManager.instance;
            if (um != null) { try { um.selectedGun = 0; } catch { } }
            Time.timeScale = 1f;
            var cans = Object.FindObjectsOfType<Canvas>(true);
            for (int i = 0; i < cans.Length; i++)
                if (cans[i] != null && cans[i].renderMode == RenderMode.ScreenSpaceOverlay)
                    cans[i].gameObject.SetActive(false);
            Debug.Log("[ESHOT] state pushed, playing");
        }

        float shotAt = EnvF("GUNBOND_SHOT_AT", 12f);
        if (!loggedShader && el > 2.5f)
        {
            loggedShader = true;
            var eh0 = Object.FindObjectOfType<EnemyHealth>();
            if (eh0 != null)
            {
                var rd = eh0.GetComponentInChildren<Renderer>();
                if (rd != null && rd.sharedMaterial != null)
                {
                    var sh = rd.sharedMaterial.shader;
                    var sb2 = new StringBuilder();
                    for (int i = 0; i < sh.GetPropertyCount(); i++) sb2.Append(sh.GetPropertyName(i)).Append(",");
                    Debug.Log("[ESHOT] enemy shader=" + sh.name + " mat=" + rd.sharedMaterial.name + " props=" + sb2);
                }
                else Debug.Log("[ESHOT] enemy renderer/material null");
            }
            else Debug.Log("[ESHOT] no enemy yet at 2.5s");
        }
        if (pushed && el > shotAt)
        {
            LogEnemies();
            string name = System.Environment.GetEnvironmentVariable("GUNBOND_SHOT_NAME");
            if (string.IsNullOrEmpty(name)) name = "scene_enemies";
            string p = Path.Combine(Directory.GetParent(Application.dataPath).FullName, name + ".png");
            ScreenCapture.CaptureScreenshot(p);
            Debug.Log("[ESHOT] shot -> " + p);
            shotAt = 1e9f;
            Invoke("QuitNow", 1.5f);
        }
    }

    void QuitNow()
    {
        Application.Quit();
    }

    static void LogEnemies()
    {
        var cam = Camera.main;
        var ehs = Object.FindObjectsOfType<EnemyHealth>();
        int inView = 0;
        var sb = new StringBuilder();
        for (int i = 0; i < ehs.Length; i++)
        {
            if (ehs[i] == null) continue;
            var go = ehs[i].gameObject;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            var body = new System.Collections.Generic.List<Renderer>();
            for (int k = 0; k < rs.Length; k++)
                if (rs[k] != null && !(rs[k] is ParticleSystemRenderer)) body.Add(rs[k]);
            if (body.Count == 0) continue;

            // 用「非粒子」渲染器的包围盒投影出屏幕矩形，比用脚底点靠谱
            Bounds b = body[0].bounds;
            for (int k = 1; k < body.Count; k++) b.Encapsulate(body[k].bounds);
            Vector3 c0 = b.center, e0 = b.extents;
            float minX = 1e9f, minY = 1e9f, maxX = -1e9f, maxY = -1e9f;
            bool anyFront = false;
            for (int s = 0; s < 8; s++)
            {
                Vector3 corner = c0 + new Vector3((s & 1) == 0 ? -e0.x : e0.x,
                                                  (s & 2) == 0 ? -e0.y : e0.y,
                                                  (s & 4) == 0 ? -e0.z : e0.z);
                Vector3 sp = cam != null ? cam.WorldToScreenPoint(corner) : Vector3.zero;
                if (sp.z > 0) anyFront = true;
                if (sp.x < minX) minX = sp.x;
                if (sp.y < minY) minY = sp.y;
                if (sp.x > maxX) maxX = sp.x;
                if (sp.y > maxY) maxY = sp.y;
            }
            bool ok = anyFront && maxX > 0 && minX < Screen.width && maxY > 0 && minY < Screen.height;
            if (ok) inView++;

            var m = body[0].sharedMaterial;
            string matName = m != null ? m.name : "-";
            string matCol = (m != null && m.HasProperty("_Color")) ? m.GetColor("_Color").ToString("F2") : "-";

            sb.Append(" [" + i + "]" + go.name.Replace("(Clone)", "") + " mat=" + matName + " col=" + matCol
                + " rect=(" + minX.ToString("F0") + "," + minY.ToString("F0") + ")" + "-" + "("
                + maxX.ToString("F0") + "," + maxY.ToString("F0") + ")" + (ok ? " IN" : " OUT"));
        }
        Debug.Log("[ESHOT] enemies=" + ehs.Length + " inView=" + inView + sb.ToString());
    }
}
