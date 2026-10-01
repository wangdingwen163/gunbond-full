using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MaterialWallet : MonoBehaviour
{
    public static decimal mat = 25;
    public Text mattext;
    public int buffEvery = 20;

    void Awake()
    {
        BuffRuntime.Reset();
        BuffRuntime.collectInterval = Mathf.Max(1, buffEvery);
        BuffRuntime.nextThreshold = BuffRuntime.collectInterval;
        CoverUI.EnsureExists();
        PauseMenu.EnsureExists();
        BuffChoiceUI.EnsureExists();
        GunSelectUI.EnsureExists();
    }

    void Update()
    {
        // ???????
        if (mattext != null)
            mattext.text = $"material:{mat}";

        // ?????????? UpgradeManager
        if (UpgradeManager.instance != null)
        {
            UpgradeManager.instance.material = (int)mat;
        }
    }
}