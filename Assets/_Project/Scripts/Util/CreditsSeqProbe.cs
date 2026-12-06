// 【2026-11-28 · 取证】GB_CREDSEQ=1：复现「先进致谢 → 开操作说明 → B 退出 → 致谢进不去」
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CreditsSeqProbe : MonoBehaviour
{
    const string TAG = "[CREDSEQ] ";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_CREDSEQ") != "1") return;
        var go = new GameObject("CreditsSeqProbe");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<CreditsSeqProbe>();
    }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(3f);
        var cover = CoverUI.instance;
        Debug.Log(TAG + "cover=" + (cover != null) + " PauseHub=" + PauseHub.Count);

        // 1) 第一次开致谢（鼠标路径的等价物：直接调 onClick）
        var btn = FindBtn("致谢");
        Debug.Log(TAG + "【步骤1】致谢按钮=" + (btn != null) + " 可交互=" + (btn != null && btn.interactable)
                       + " 激活=" + (btn != null && btn.gameObject.activeSelf));
        if (btn != null) btn.onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.4f);
        Debug.Log(TAG + "【步骤1】IsOpen=" + CreditsUI.IsOpen + " PauseHub=" + PauseHub.Count);
        if (CreditsUI.IsOpen) { CreditsUI.instance.Close(); Debug.Log(TAG + "【步骤1】已关致谢"); }
        yield return new WaitForSecondsRealtime(0.3f);

        // 2) 进操作说明
        MethodInfo miEnter = typeof(CoverUI).GetMethod("EnterTutorial", BindingFlags.Public | BindingFlags.Instance);
        if (miEnter != null) miEnter.Invoke(cover, null);
        else Debug.Log(TAG + "!! 找不到 EnterTutorial");
        yield return new WaitForSecondsRealtime(0.5f);
        Debug.Log(TAG + "【步骤2】TutorialOpen=" + CoverUI.TutorialOpen + " PauseHub=" + PauseHub.Count);

        // 3) B 退出（等价于 CoverUI.Update 里的 CloseTutorial 分支）
        MethodInfo miClose = typeof(CoverUI).GetMethod("CloseTutorial", BindingFlags.NonPublic | BindingFlags.Instance);
        if (miClose != null) miClose.Invoke(cover, null);
        else Debug.Log(TAG + "!! 找不到 CloseTutorial");
        yield return new WaitForSecondsRealtime(0.5f);
        Debug.Log(TAG + "【步骤3】TutorialOpen=" + CoverUI.TutorialOpen + " PauseHub=" + PauseHub.Count);

        // 4) 再看致谢按钮状态
        var btn2 = FindBtn("致谢");
        if (btn2 == null) { Debug.Log(TAG + "!! 步骤4 致谢按钮不见了"); yield break; }
        var rt = btn2.GetComponent<RectTransform>();
        Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, rt.position);
        Debug.Log(TAG + "【步骤4】致谢 可交互=" + btn2.interactable
                       + " activeSelf=" + btn2.gameObject.activeSelf
                       + " activeInHierarchy=" + btn2.gameObject.activeInHierarchy
                       + " 屏=" + sp.x.ToString("0") + "," + sp.y.ToString("0")
                       + " 尺寸=" + rt.rect.width.ToString("0") + "x" + rt.rect.height.ToString("0")
                       + " PauseHub=" + PauseHub.Count + " timeScale=" + Time.timeScale.ToString("0.00"));

        // 命中最上层是谁
        var es = EventSystem.current;
        var pd = new PointerEventData(es) { position = sp };
        var hits = new List<RaycastResult>();
        es.RaycastAll(pd, hits);
        for (int i = 0; i < hits.Count && i < 6; i++)
            Debug.Log(TAG + "   命中#" + i + " " + hits[i].gameObject.name + " depth=" + hits[i].depth);

        // 5) 点它
        btn2.onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.2f);
        Debug.Log(TAG + "【步骤5】点击后 IsOpen=" + CreditsUI.IsOpen);
        yield return new WaitForSecondsRealtime(1.2f);
        Debug.Log(TAG + "【步骤5】1.4s 后 IsOpen=" + CreditsUI.IsOpen + " PauseHub=" + PauseHub.Count);

        // 6) 直接派发 pointerClick（真鼠标路径）
        if (!CreditsUI.IsOpen)
        {
            ExecuteEvents.Execute(btn2.gameObject, new PointerEventData(es) { position = sp }, ExecuteEvents.pointerClickHandler);
            yield return new WaitForSecondsRealtime(0.2f);
            Debug.Log(TAG + "【步骤6】pointerClick 后 IsOpen=" + CreditsUI.IsOpen);
        }
        Application.Quit();
    }

    static Button FindBtn(string name)
    {
        foreach (var b in Resources.FindObjectsOfTypeAll<Button>())
        {
            if (b == null || b.name != name) continue;
            if (b.gameObject.scene.IsValid() == false) continue;
            return b;
        }
        return null;
    }
}
