using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class gamestart : MonoBehaviour
{
    public GameObject startPanel;   // 用来拖 Pane

    // 【gh24 · 2026-11-28 · P5-4 清账】早期「旧开始面板」的遗留脚本。
    //   原来在 Start() 里直接写 Time.timeScale = 0，绕过 PauseHub：
    //   一旦与 PauseHub 的释放顺序错开（PauseHub 说 1、这里说 0）游戏会被永久冻住。
    //   暂停权现在只归 PauseHub，这里不再碰 timeScale。
    void Start()
    {
        // 原：Time.timeScale = 0f;  ← 已删（开局暂停由 PauseHub.Acquire("cover") 负责）
    }
    public void StartGame()
    {
        startPanel.SetActive(false); // 只负责收掉旧面板

       
    }
}