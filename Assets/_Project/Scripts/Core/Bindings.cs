using UnityEngine;

/// <summary>【v0.2dg】可改键绑定表。
///
/// 【为什么单独一层】
///   InputHub 负责「这一帧算不算按下」，Bindings 负责「哪个键算这个动作」。
///   分开之后：改键只动这张表，输入层不动；HUD 提示文案也从这张表取名字，
///   不会出现「设置里改成 Y，HUD 还写着按 E」。
///
/// 【存档】
///   字段写进 SaveData.bindKeys / bindPads（只加不改名，旧档读不到就用默认值）。
///   KeyCode 存 int（枚举底层就是 int，跨版本稳定）。
///
/// 【冲突】
///   改键撞车时**交换**两个动作的键，而不是拒绝——玩家不用先解绑再绑。
/// </summary>
public static class Bindings
{
    public const int Count = 4;

    /// <summary>界面展示顺序 = 索引顺序，改这里要同步改 Count。</summary>
    static readonly GameAction[] Order =
    {
        GameAction.Fire,
        GameAction.Fusion,
        GameAction.BloodSwap,
        GameAction.Pause
    };

    static readonly string[] Names =
    {
        "射击",
        "融合",
        "换血",
        "暂停"
    };

    static KeyCode[] keys = new KeyCode[Count];
    static int[] pads = new int[Count];
    static bool loaded;

    // 默认：与 v0.2de 之前各家自己写死的一致
    static readonly KeyCode[] DefKeys =
    {
        KeyCode.Mouse0,   // 射击
        KeyCode.E,        // 融合
        KeyCode.Q,        // 换血
        KeyCode.Escape    // 暂停
    };

    static readonly int[] DefPads =
    {
        InputHub.PadRB,     // 射击
        InputHub.PadY,      // 融合
        InputHub.PadX,      // 换血
        InputHub.PadStart   // 暂停
    };

    public static int IndexOf(GameAction a)
    {
        for (int i = 0; i < Order.Length; i++) if (Order[i] == a) return i;
        return -1;
    }

    public static GameAction ActionAt(int i) { return Order[i]; }
    public static string NameAt(int i) { return Names[i]; }

    public static KeyCode KeyOf(GameAction a)
    {
        EnsureLoaded();
        int i = IndexOf(a);
        return i < 0 ? KeyCode.None : keys[i];
    }

    public static int PadOf(GameAction a)
    {
        EnsureLoaded();
        int i = IndexOf(a);
        return i < 0 ? -1 : pads[i];
    }

    public static bool Down(GameAction a)
    {
        EnsureLoaded();
        int i = IndexOf(a);
        if (i < 0) return false;
        if (keys[i] != KeyCode.None && Input.GetKeyDown(keys[i])) return true;
        return pads[i] >= 0 && InputHub.PadDown(pads[i]);
    }

    public static bool Held(GameAction a)
    {
        EnsureLoaded();
        int i = IndexOf(a);
        if (i < 0) return false;
        if (keys[i] != KeyCode.None && Input.GetKey(keys[i])) return true;
        return pads[i] >= 0 && InputHub.PadHeld(pads[i]);
    }

    /// <summary>改键盘键。撞车就交换。返回是否真的改了。</summary>
    public static bool SetKey(GameAction a, KeyCode k)
    {
        EnsureLoaded();
        int i = IndexOf(a);
        if (i < 0 || k == KeyCode.None) return false;

        for (int j = 0; j < Count; j++)
        {
            if (j == i || keys[j] != k) continue;
            keys[j] = keys[i];      // 交换，避免两个动作共用一个键
        }
        keys[i] = k;
        Persist();
        return true;
    }

    /// <summary>改手柄键。撞车同样交换。</summary>
    public static bool SetPad(GameAction a, int pad)
    {
        EnsureLoaded();
        int i = IndexOf(a);
        if (i < 0) return false;

        for (int j = 0; j < Count; j++)
        {
            if (j == i || pads[j] != pad) continue;
            pads[j] = pads[i];
        }
        pads[i] = pad;
        Persist();
        return true;
    }

    public static void ResetDefaults()
    {
        for (int i = 0; i < Count; i++)
        {
            keys[i] = DefKeys[i];
            pads[i] = DefPads[i];
        }
        loaded = true;
        Persist();
    }

    static void Persist()
    {
        try
        {
            SaveData d = SaveSystem.Data;
            if (d == null) return;
            d.bindKeys = new int[Count];
            d.bindPads = new int[Count];
            for (int i = 0; i < Count; i++)
            {
                d.bindKeys[i] = (int)keys[i];
                d.bindPads[i] = pads[i];
            }
            SaveSystem.Save();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[BIND] 保存失败：" + e.Message);
        }
    }

    static void EnsureLoaded()
    {
        if (loaded) return;
        Load();
    }

    static void Load()
    {
        loaded = true;
        for (int i = 0; i < Count; i++)
        {
            keys[i] = DefKeys[i];
            pads[i] = DefPads[i];
        }

        try
        {
            SaveData d = SaveSystem.Data;
            if (d == null || d.bindKeys == null || d.bindPads == null) return;
            if (d.bindKeys.Length != Count || d.bindPads.Length != Count) return;

            for (int i = 0; i < Count; i++)
            {
                KeyCode k = (KeyCode)d.bindKeys[i];
                if (k != KeyCode.None) keys[i] = k;
                pads[i] = d.bindPads[i];
            }
            Debug.Log("[BIND] 已加载：射击=" + LabelOf(GameAction.Fire)
                + " 融合=" + LabelOf(GameAction.Fusion)
                + " 换血=" + LabelOf(GameAction.BloodSwap)
                + " 暂停=" + LabelOf(GameAction.Pause));
        }
        catch { }
    }

    /// <summary>按当前设备给出提示文案用的名字（手柄时给手柄键名）。</summary>
    public static string LabelOf(GameAction a)
    {
        EnsureLoaded();
        int i = IndexOf(a);
        if (i < 0) return "—";
        return InputHub.UsingGamepad ? PadName(pads[i]) : KeyName(keys[i]);
    }

    /// <summary>不管设备，两栏都给，用于设置面板。</summary>
    public static string KeyNameAt(int i)
    {
        EnsureLoaded();
        return KeyName(keys[i]);
    }

    public static string PadNameAt(int i)
    {
        EnsureLoaded();
        return PadName(pads[i]);
    }

    public static string PadName(int pad)
    {
        switch (pad)
        {
            case InputHub.PadA: return "A";
            case InputHub.PadB: return "B";
            case InputHub.PadX: return "X";
            case InputHub.PadY: return "Y";
            case InputHub.PadLB: return "LB";
            case InputHub.PadRB: return "RB";
            case InputHub.PadBack: return "Back";
            case InputHub.PadStart: return "Start";
            case InputHub.PadLStick: return "LS";
            case InputHub.PadRStick: return "RS";
            default: return pad < 0 ? "无" : ("键" + pad);
        }
    }

    public static string KeyName(KeyCode k)
    {
        if (k == KeyCode.None) return "无";
        switch (k)
        {
            case KeyCode.Mouse0: return "鼠标左键";
            case KeyCode.Mouse1: return "鼠标右键";
            case KeyCode.Mouse2: return "鼠标中键";
            case KeyCode.Space: return "空格";
            case KeyCode.Escape: return "Esc";
            case KeyCode.Return: return "回车";
            case KeyCode.Backspace: return "退格";
            case KeyCode.Tab: return "Tab";
            case KeyCode.LeftShift: return "左Shift";
            case KeyCode.RightShift: return "右Shift";
            case KeyCode.LeftControl: return "左Ctrl";
            case KeyCode.RightControl: return "右Ctrl";
            case KeyCode.LeftAlt: return "左Alt";
            case KeyCode.RightAlt: return "右Alt";
            case KeyCode.UpArrow: return "↑";
            case KeyCode.DownArrow: return "↓";
            case KeyCode.LeftArrow: return "←";
            case KeyCode.RightArrow: return "→";
            case KeyCode.BackQuote: return "`";
        }
        string s = k.ToString();
        if (s.Length == 6 && s.StartsWith("Alpha")) return s.Substring(5);
        if (s.Length == 7 && s.StartsWith("Keypad")) return "小键盘" + s.Substring(6);
        return s;
    }
}
