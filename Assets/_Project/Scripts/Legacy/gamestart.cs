using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class gamestart : MonoBehaviour
{
    public GameObject startPanel;   // ”√¿¥Õœ Pane

    void Start()
    {
        Time.timeScale = 0f; // ‘›Õ£”Œœ∑
    }
    public void StartGame()
    {
        Time.timeScale = 1f;     // ”Œœ∑ª÷∏¥
        startPanel.SetActive(false); // “˛≤ÿ Pane

       
    }
}