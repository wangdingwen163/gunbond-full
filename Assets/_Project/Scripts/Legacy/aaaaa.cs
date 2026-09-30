using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class aaaaaa : MonoBehaviour
{
    public GameObject startPane;   // ÓÃÀ´ÍÏ Pane

    void Start()
    {
        Time.timeScale = 0f;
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
