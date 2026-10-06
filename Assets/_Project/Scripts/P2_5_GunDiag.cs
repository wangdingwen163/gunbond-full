// P2.5-25 运行期探针：把「枪 / 玩家 / 材质」的真机状态写文件（Play 后自动跑 40 秒）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public class P2_5_GunDiag : MonoBehaviour
{
    const string Out = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gundiag.txt";
    float t, next; StringBuilder sb = new StringBuilder(); bool started; int lines;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { var go = new GameObject("__GUNDIAG__"); go.AddComponent<P2_5_GunDiag>(); Object.DontDestroyOnLoad(go); }

    void Update()
    {
        t += Time.deltaTime;
        if (!started) { started = true; sb.AppendLine("==== GUNDIAG start " + System.DateTime.Now.ToString("HH:mm:ss") + " ===="); }
        if (t < next) return;
        next = t + 1f;
        if (t > 40f || lines > 40) { enabled = false; return; }
        lines++;
        try
        {
            var cam = Camera.main;
            sb.AppendLine("--- t=" + t.ToString("F1") + "s  screen=" + Screen.width + "x" + Screen.height + " ---");
            var pl = GameObject.FindGameObjectWithTag("Player");
            if (pl == null) { sb.AppendLine("player: 未找到"); Dump(); return; }
            sb.AppendLine("Player pos=" + pl.transform.position.ToString("F3") + " rot=" + pl.transform.rotation.eulerAngles.ToString("F0"));
            Transform rifle = null;
            foreach (var tt in pl.GetComponentsInChildren<Transform>(true)) if (tt.name == "Gun_SpaceRanger_Rifle") rifle = tt;
            if (rifle == null) sb.AppendLine("枪: 不存在！");
            else
            {
                var rr = rifle.GetComponent<Renderer>();
                sb.AppendLine("枪: active链=" + rifle.gameObject.activeInHierarchy + " en=" + rr.enabled
                    + " 材质=" + (rr.sharedMaterial != null ? rr.sharedMaterial.name : "<null>")
                    + " 位置=" + rifle.position.ToString("F3") + " 旋转=" + rifle.rotation.eulerAngles.ToString("F0")
                    + " lossyScale=" + rifle.lossyScale.ToString("F2"));
                var b = rr.bounds;
                sb.AppendLine("枪 bounds center=" + b.center.ToString("F3") + " size=" + b.size.ToString("F3"));
                if (cam != null)
                {
                    var sp = cam.WorldToScreenPoint(b.center);
                    sb.AppendLine("枪 屏幕中心=(" + sp.x.ToString("F0") + "," + sp.y.ToString("F0") + ",z" + sp.z.ToString("F1") + ")");
                    int vis = 0, tot = 0;
                    for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2)
                    {
                        tot++;
                        Vector3 c = b.center + new Vector3(b.extents.x * sx, b.extents.y * sy, b.extents.z * sz);
                        Vector3 s2 = cam.WorldToScreenPoint(c);
                        if (s2.z <= 0) continue;
                        float pd = Vector3.Dot(c - cam.transform.position, cam.transform.forward);
                        RaycastHit h2; float nd = pd;
                        if (Physics.Raycast(cam.ScreenPointToRay(s2), out h2, pd)) nd = h2.distance;
                        if (nd >= pd - 0.02f) vis++;
                    }
                    sb.AppendLine("枪包围盒 8 角点 相机可见 = " + vis + " / " + tot);
                    // 从相机到枪中心，第一个挡路的
                    RaycastHit h3;
                    if (Physics.Raycast(cam.transform.position, (b.center - cam.transform.position).normalized, out h3, 300f))
                        sb.AppendLine("相机->枪 第一个命中 = " + h3.collider.gameObject.name + " @ " + h3.distance.ToString("F2") + "m");
                }
            }
            sb.AppendLine("Player 各部件屏幕位置:");
            foreach (var r in pl.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds; var sp = cam != null ? cam.WorldToScreenPoint(b.center) : Vector3.zero;
                sb.AppendLine(string.Format("   {0,-30} en={1} 屏幕=({2:F0},{3:F0},z{4:F1}) 世界中心z={5:F2} 尺寸={6}",
                    r.name, r.enabled, sp.x, sp.y, sp.z, b.center.z, b.size.ToString("F2")));
            }
        }
        catch (System.Exception e) { sb.AppendLine("!! 异常 " + e.Message); }
        Dump();
    }
    void Dump() { try { File.WriteAllText(Out, sb.ToString(), new UTF8Encoding(false)); } catch { } }
}