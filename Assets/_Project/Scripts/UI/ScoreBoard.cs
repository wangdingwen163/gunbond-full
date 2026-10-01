using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ScoreBoard : MonoBehaviour
{
    public static ScoreBoard instance;   // ★ 新增单例
    public static int scroes = 0;     // ★ 原本变量保持不变
    public Text scroestext;           // ★ 保持原样

    void Awake()
    {
        instance = this;              // ★ 建立单例
    }

    void Update()
    {
        // ★ 保留你的原本分数显示功能
        if (scroestext != null)
            scroestext.text = $"score : {scroes}";
    }

    // ★ 可选：为了规范，也给你加一个加分方法（不影响原本使用）
    public void AddScore(int value)
    {
        scroes += value;
    }
}
