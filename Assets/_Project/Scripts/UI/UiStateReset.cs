using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>【2026-10-27 · P0 修】跨场景重载的 UI「门闩」复位。
///
/// 背景（鼎文 2026-10-27 打包版实测）：死了 3 次、重开过几次之后，
///   **HUD 血量/关卡字幕全部消失、Esc 不出暂停菜单、退不出游戏、关间休整面板点不动**。
///
/// 根因：这些界面都用 `static bool` 当「开没开」的门闩，而「再战一局」走的是
///   `SceneManager.LoadScene(0)` —— 场景里的对象销毁了，但**静态字段不会复位**
///   （player 包里没有程序域重载，`[RuntimeInitializeOnLoadMethod]` 只在启动时跑一次）。
///   → `PauseMenu.isOpen` / `ResultScreenUI.isOpen` / `BuffRuntime.uiOpen` 卡在 true：
///      `LevelDirector.RefreshHud()` 里 `menu == true` ⇒ HUD 永远隐藏；
///      `PauseMenu` 自己认为已打开 ⇒ 再按 Esc 直接 return ⇒ 暂停/退出都没了。
///   → `IntermissionUI.IsOpen` 卡在 true ⇒ `Phase.Upgrade` 里 `break`，导演永久停摆。
///
/// 修法：每次场景加载完成时把这几个门闩复位。
///   · 不动 CoverUI.isOpen —— 它在 Awake 里按存档/跳过设置自己定，复位反而会打架。
///   · 不动任何 `instance` —— Unity 对已销毁对象做假 null，`EnsureExists()` 本来就能重建。
/// </summary>
public static class UiStateReset
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 只在「重载」时会有残留；第一局全是 false，打印出来便于对照
        bool any = IntermissionUI.IsOpen || PauseMenu.isOpen
                   || ResultScreenUI.isOpen || BuffRuntime.uiOpen;
        Dbg.Log("[UiReset] 场景载入 " + scene.name
                  + " · 复位前 inter=" + IntermissionUI.IsOpen
                  + " pause=" + PauseMenu.isOpen
                  + " result=" + ResultScreenUI.isOpen
                  + " uiOpen=" + BuffRuntime.uiOpen
                  + (any ? "  ← 有残留，已强制复位" : "  （无残留）"));

        IntermissionUI.IsOpen = false;
        PauseMenu.isOpen = false;
        ResultScreenUI.isOpen = false;
        BuffRuntime.uiOpen = false;
    }
}
