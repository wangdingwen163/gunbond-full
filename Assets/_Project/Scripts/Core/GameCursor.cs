using UnityEngine;

/// <summary>【P2.5-81 路 P3-05】鼠标光标：**只在「正在玩」时隐藏**。
///
/// 之前全工程 0 处 Cursor 调用 —— 打枪时鼠标指针一直飘在画面上。
///
/// 为什么不 lockState = Locked：
///   `PlayerMovement.cs` 用 `Camera.main.ScreenPointToRay(Input.mousePosition)` 决定角色朝向，
///   一旦把光标锁到屏幕中心，鼠标位置就恒为定点 ⇒ **角色再也不能转向**。
///   所以这里只隐藏（visible=false），不锁定、不限制移动。
/// </summary>
public class GameCursor : MonoBehaviour
{
    public static GameCursor instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { Ensure(); }

    public static void Ensure()
    {
        if (instance != null)
            return;
        var go = new GameObject("GameCursor");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameCursor>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Apply(true);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    /// <summary>正在玩 = Playing 且没有任何面板挡着（暂停 / 图鉴 / 增益三选一）。</summary>
    static bool IsActuallyPlaying()
    {
        if (GameManager.State != GameState.Playing)
            return false;
        if (PauseMenu.isOpen || BuffRuntime.uiOpen)
            return false;
        if (CoverUI.IsShowing || GunSelectUI.IsShowing)
            return false;
        if (CreditsUI.IsOpen)   // 【gh23】致谢页（可从暂停里开）
            return false;
        return true;
    }

    void Update() { Apply(false); }

    static bool last = true;
    static void Apply(bool force)
    {
        bool hide = IsActuallyPlaying();
        if (!force && hide == last)
            return;
        last = hide;
        Cursor.visible = !hide;
        Cursor.lockState = CursorLockMode.None;   // 永不锁定：锁定会毁掉鼠标转向
    }
}
