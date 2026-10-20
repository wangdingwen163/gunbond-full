using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ScoreBoard : MonoBehaviour
{
    public static ScoreBoard instance;   // ★ 单例
    public static int scroes = 0;        // ★ 分数
    public Text scroestext;              // ★ 分数文本

    void Awake()
    {
        instance = this;

        // 【P3-14c】顶部防重叠：score 原来 anchor=(0.5,1)、y=-55，和关卡 HUD 的
        //   Wave(y=-24,h46) / Remain(y=-66,h30) 三段相压。改为右上角独立占位。
        if (scroestext != null)
        {
            RectTransform rt = scroestext.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-16f, -70f);   // 紧贴在「暂停 Esc」按钮下方（按钮 150x48，右上 -16,-16）
            rt.sizeDelta = new Vector2(260f, 28f);
            scroestext.alignment = TextAnchor.UpperRight;
            scroestext.fontSize = 20;
            scroestext.color = new Color(0.92f, 0.9f, 0.86f, 0.85f);
            scroestext.horizontalOverflow = HorizontalWrapMode.Overflow;
            scroestext.verticalOverflow = VerticalWrapMode.Overflow;
        }
    }

    void Update()
    {
        if (scroestext != null)
            scroestext.text = $"score : {scroes}";
    }

    public void AddScore(int value)
    {
        scroes += value;
    }
}
