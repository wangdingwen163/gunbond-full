// P4-9 material sample sheet (debug only, env-gated: GUNBOND_MATSHEET=1)
//   1.0s : force playing, hide overlay canvases
//   3.0s : pick one Fast / Tank / Big enemy, teleport them into a fixed lineup in front of the camera,
//          disable AI + navmesh + entrance so they stand still
//   5.0s : log per-enemy screen rect (body renderers only) + capture scene_matsheet.png
//   6.5s : quit
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

public class MatSheetProbe : MonoBehaviour
{
    static MatSheetProbe inst;
    float t0 = -1f;
    bool pushed, lined;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GUNBOND_MATSHEET") != "1") return;
        if (inst != null) return;
        var go = new GameObject("MatSheetProbe");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<MatSheetProbe>();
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
        }

        if (!lined && el > 12.0f)
        {
            lined = true;
            Lineup();
        }

        if (lined && el > 14.0f && el < 20f)
        {
            Dump();
            string p = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "scene_matsheet.png");
            ScreenCapture.CaptureScreenshot(p);
            Debug.Log("[SHEET] shot -> " + p);
            Invoke("QuitNow", 1.5f);
            lined = false;
            t0 = -1f;
        }
    }

    void QuitNow() { Application.Quit(); }

    static void Lineup()
    {
        var cam = Camera.main;
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (cam == null || pl == null) { Debug.Log("[SHEET] no cam/player"); return; }

        Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        Vector3 right = cam.transform.right;
        Vector3 basePos = pl.transform.position + fwd * 5.0f;

        var ehs = Object.FindObjectsOfType<EnemyHealth>();
        EnemyHealth fast = null, tank = null, big = null;
        for (int i = 0; i < ehs.Length; i++)
        {
            if (ehs[i] == null) continue;
            string n = ehs[i].gameObject.name;
            if (fast == null && n.Contains("Fast")) fast = ehs[i];
            else if (tank == null && n.Contains("Tank")) tank = ehs[i];
            else if (big == null && n.Contains("Big")) big = ehs[i];
        }

        // place every enemy in a row so each role shows up
        int idx = 0;
        var all = Object.FindObjectsOfType<EnemyHealth>();
        for (int i = 0; i < all.Length && idx < 6; i++)
        {
            if (all[i] == null) continue;
            float off = (idx - 2.5f) * 1.5f;
            Place(all[i], basePos + right * off);
            idx++;
        }
        Place(fast, basePos - right * 2.0f);
        Place(tank, basePos);
        Place(big, basePos + right * 2.0f);
        Debug.Log("[SHEET] lineup fast=" + (fast != null) + " tank=" + (tank != null) + " big=" + (big != null)
            + " total=" + ehs.Length);
    }

    static void Place(EnemyHealth e, Vector3 pos)
    {
        if (e == null) return;
        var go = e.gameObject;
        var ag = go.GetComponent<NavMeshAgent>();
        if (ag != null) ag.enabled = false;
        var mv = go.GetComponent<EnemyMovement>();
        if (mv != null) mv.enabled = false;
        var at = go.GetComponent<EnemyAttack>();
        if (at != null) at.enabled = false;
        go.transform.position = new Vector3(pos.x, 0.05f, pos.z);
        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 dir = cam.transform.position - go.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(dir.normalized);
        }
    }

    static void Dump()
    {
        var cam = Camera.main;
        var ehs = Object.FindObjectsOfType<EnemyHealth>();
        var sb = new StringBuilder();
        for (int i = 0; i < ehs.Length; i++)
        {
            if (ehs[i] == null) continue;
            var go = ehs[i].gameObject;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            var body = new List<Renderer>();
            for (int k = 0; k < rs.Length; k++)
                if (rs[k] != null && !(rs[k] is ParticleSystemRenderer)) body.Add(rs[k]);
            if (body.Count == 0) continue;

            Bounds b = body[0].bounds;
            for (int k = 1; k < body.Count; k++) b.Encapsulate(body[k].bounds);

            Vector3 c0 = b.center, e0 = b.extents;
            float minX = 1e9f, minY = 1e9f, maxX = -1e9f, maxY = -1e9f;
            for (int s = 0; s < 8; s++)
            {
                Vector3 corner = c0 + new Vector3((s & 1) == 0 ? -e0.x : e0.x,
                                                  (s & 2) == 0 ? -e0.y : e0.y,
                                                  (s & 4) == 0 ? -e0.z : e0.z);
                Vector3 sp = cam != null ? cam.WorldToScreenPoint(corner) : Vector3.zero;
                if (sp.x < minX) minX = sp.x;
                if (sp.y < minY) minY = sp.y;
                if (sp.x > maxX) maxX = sp.x;
                if (sp.y > maxY) maxY = sp.y;
            }

            var m = body[0].sharedMaterial;
            sb.Append(" [" + i + "]" + go.name.Replace("(Clone)", "") + " mat=" + (m != null ? m.name : "-")
                + " col=" + ((m != null && m.HasProperty("_Color")) ? m.GetColor("_Color").ToString("F2") : "-")
                + " rect=" + minX.ToString("F0") + "," + minY.ToString("F0") + "," + maxX.ToString("F0") + "," + maxY.ToString("F0"));
        }
        Debug.Log("[SHEET] " + sb.ToString());
    }
}
