// 【v0.2fg】手柄焦点仲裁层
//
// 【为什么需要】2026-11-08 真机暴露三类问题，根因是同一个：
//   每个面板各自读手柄按键，互相不知道对方存在。
//   · 图鉴打开时，封面焦点环还在后台吃 RB → 按 RB 图鉴不动、封面按钮在背后切
//   · 结算 + 封面同时开着，两个都抢 A → 「再战一局」按不出来
//   · 暂停 + 按键设置叠着，谁该吃键说不清
//
// 【做法】不维护「谁登记了」这种容易漏的生命周期，而是**实时问每个面板「你现在开着吗」**，
//   取优先级最高的那个；只有它能把按键交给手柄逻辑。面板关闭时自然失效，不会留下幽灵焦点。
using UnityEngine;

public static class PadFocus
{
    // 越靠后优先级越高
    //
    // 【2026-11-15 修 · 父子面板嵌套】codex / armory 是「从结算页（result）弹出来的子面板」，
    //   必须排在 result **之后**（优先级更高）。排错一次的实测后果：
    //     · result 抢走 A → 图鉴/军械库里按 A 变成「再战一局」
    //     · result 抢走 B → 图鉴/军械库里按 B 变成「返回封面」（直接丢掉这一局）
    //     · codex / armory 的 LB/RB / 摇杆全部失效 ← 这就是「图鉴不能切页」的真根因
    //   判据：**后打开的面板必须后置**（更靠右）。加新面板时照此写。
    static readonly string[] Order =
    {
        "cover", "gunselect", "intermission", "buff",
        "result",                       // 父面板：结算
        "codex", "armory",              // 子面板：从结算弹出，必须压住它
        "pause", "keybind",             // 最上层
        "credits"                       // 【gh23】致谢页：盖在封面上，必须压过 cover，
                                        //   否则开页时按 A/B 会同时触发封面背后的按钮
    };

    static bool Live(string n)
    {
        switch (n)
        {
            case "cover": return CoverUI.IsShowing;
            case "codex": return CodexUI.IsShowing;
            case "armory": return ArmoryUI.isOpen;
            case "gunselect": return GunSelectUI.instance != null && GunSelectUI.instance.AnyPanelVisible;
            case "intermission": return IntermissionUI.isOpen;
            case "buff": return BuffChoiceUI.isOpen;
            case "result": return ResultScreenUI.isOpen;
            case "pause": return PauseMenu.isOpen;
            case "keybind": return KeyBindUI.IsOpen;
            case "credits": return CreditsUI.IsOpen;
        }
        return false;
    }

    /// <summary>当前真正吃手柄的面板名；没人开就是「无」。</summary>
    public static string Top()
    {
        for (int i = Order.Length - 1; i >= 0; i--)
            if (Live(Order[i])) return Order[i];
        return "无";
    }

    static int consumedFrame = -1;

    /// <summary>【2026-11-15 · 同帧双吃】上层子面板处理完一次手柄按键后调用：
    ///   本帧其余面板的 Can() 一律返回 false。
    ///   为什么：图鉴 / 军械库按 B 关掉自己之后，结算页在**同一帧**还会读到 B
    ///   （PadDown 整帧有效）→ 直接 ReturnToCover。实测症状：
    ///   「结算页 Y 进图鉴 → 按 B → 回到开始游戏界面，回不去结算页」。
    ///   同类：X 进军械库 → B → 也是回封面。
    ///   判据：谁在最上层处理了按键，谁就 Consume()。加新面板时照此写。</summary>
    public static void Consume()
    {
        consumedFrame = Time.frameCount;
    }

    public static bool Can(string name)
    {
        if (!Live(name)) return false;
        if (consumedFrame == Time.frameCount) return false;
        return Top() == name;
    }
}
