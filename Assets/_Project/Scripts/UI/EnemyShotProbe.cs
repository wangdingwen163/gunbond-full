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
            Vector3 wp = ehs[i].transform.position + Vector3.up * 0.6f;
            Vector3 sp = cam != null ? cam.WorldToScreenPoint(wp) : Vector3.zero;
            bool ok = cam != null && sp.z > 0 && sp.x > 0 && sp.x < Screen.width && sp.y > 0 && sp.y < Screen.height;
            if (ok) inView++;
            sb.Append(" [" + i + "]" + ehs[i].gameObject.name + " sp=(" + sp.x.ToString("F0") + "," + sp.y.ToString("F0") + ")" + (ok ? " IN" : " OUT"));
        }
        Debug.Log("[ESHOT] enemies=" + ehs.Length + " inView=" + inView + sb.ToString());
    }
}
