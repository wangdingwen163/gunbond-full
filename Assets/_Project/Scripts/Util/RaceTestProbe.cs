// 【2026-11-28 · 验证】GB_RACETEST=1：复现「A 打开致谢页 → 同一帧被自己关掉」的竞态。
//   做法：手工把 InputHub 的 A 边沿置 true，模拟 CoverUI.Update 里的 onClick，
//   再**同一帧**调用 CreditsUI.Update()（它就是排在 CoverUI 之后跑的那个）。
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

public class RaceTestProbe : MonoBehaviour
{
    const string TAG = "[RACETEST] ";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_RACETEST") != "1") return;
        var go = new GameObject("RaceTestProbe");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<RaceTestProbe>();
    }

    static FieldInfo edgeField = typeof(InputHub).GetField("padEdge", BindingFlags.NonPublic | BindingFlags.Static);
    static MethodInfo credUpdate = typeof(CreditsUI).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);

    static void SetAEdge(bool v)
    {
        var arr = (bool[])edgeField.GetValue(null);
        if (arr == null) { Debug.Log(TAG + "!! padEdge 取不到"); return; }
        arr[InputHub.PadA] = v;
    }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(3f);

        Button btn = null;
        foreach (var b in Resources.FindObjectsOfTypeAll<Button>())
            if (b != null && b.name == "致谢" && b.gameObject.scene.IsValid()) { btn = b; break; }
        if (btn == null) { Debug.Log(TAG + "!! 找不到致谢按钮"); Application.Quit(); yield break; }

        var cred = CreditsUI.instance;
        Debug.Log(TAG + "开场 IsOpen=" + CreditsUI.IsOpen + " cred实例=" + (cred != null) + " Update方法=" + (credUpdate != null));

        // ① 模拟「A 按下」这一帧：封面 onClick → 紧接着 credits.Update
        SetAEdge(true);
        btn.onClick.Invoke();                                  // CoverUI.Update 里发生的事
        if (cred != null && credUpdate != null) credUpdate.Invoke(CreditsUI.instance, null);   // 同一帧
        SetAEdge(false);
        yield return null;
        Debug.Log(TAG + "① 同帧打开后 IsOpen=" + CreditsUI.IsOpen + "（期望 True）");

        // ② 宽限期过后再按 A：应该关掉
        yield return new WaitForSecondsRealtime(0.4f);
        SetAEdge(true);
        if (credUpdate != null) credUpdate.Invoke(CreditsUI.instance, null);
        SetAEdge(false);
        yield return null;
        Debug.Log(TAG + "② 0.4s 后按 A → IsOpen=" + CreditsUI.IsOpen + "（期望 False）");

        // ③ 再打开一次，确认能反复开
        yield return new WaitForSecondsRealtime(0.3f);
        btn.onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.4f);
        Debug.Log(TAG + "③ 再点致谢 → IsOpen=" + CreditsUI.IsOpen + "（期望 True）");

        Application.Quit();
    }
}
