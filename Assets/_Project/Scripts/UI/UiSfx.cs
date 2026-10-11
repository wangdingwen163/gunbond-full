using UnityEngine;

/// <summary>【P2.5-80】UI 音效统一出口。
///
/// 之前 SoundLibrary 里 7 条 `SFX_UI_*` 全是「有素材、零调用」—— 界面点击**完全没有声音**。
/// 集中到一处的好处：以后统一改音量/换素材只动这里；库里没有该事件时 Play 返回 false，静默无副作用。
/// </summary>
public static class UiSfx
{
    public static void Click()  { SoundLibrary.Play("SFX_UI_Click"); }
    public static void Open()   { SoundLibrary.Play("SFX_UI_Open"); }
    public static void Close()  { SoundLibrary.Play("SFX_UI_Close"); }
    public static void Select() { SoundLibrary.Play("SFX_UI_Select"); }
    public static void Back()   { SoundLibrary.Play("SFX_UI_Back"); }
    public static void Error()  { SoundLibrary.Play("SFX_UI_Error"); }
    public static void Switch() { SoundLibrary.Play("SFX_UI_Switch"); }
}
