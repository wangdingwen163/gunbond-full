using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class aaaaaa : MonoBehaviour
{
    public GameObject startPane;   // 脫脙脌麓脥脧 Pane

    // 【gh24 · 2026-11-28 · P5-4 清账】同 gamestart.cs：不再直接写 Time.timeScale，
    //   暂停只由 PauseHub 管。
    void Start()
    {
        if (CoverUI.instance != null)
            CoverUI.instance.BindTutorialPanel(startPane);

        if ((CoverUI.isOpen || CoverUI.hideTutorial) && startPane != null)
            startPane.SetActive(false);
        CoverUI.hideTutorial = false;
    }
    public void StartGame()
    {
       
        startPane.SetActive(false);
        GunSelectUI.EnsureExists();
        GunSelectUI.instance?.ShowFirst();


    }
}
