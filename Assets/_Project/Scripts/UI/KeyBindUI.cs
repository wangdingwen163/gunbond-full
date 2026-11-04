using UnityEngine;

/// <summary>【v0.2dg】按键设置面板。
///
/// 【入口】暂停菜单「按键设置」。也可以 F8 直接开（调试用）。
///
/// 【改键方式】点一行右边的键位格 → 格子变成「按任意键…」→ 下一个按下的键/手柄键即生效。
///   Esc 取消本轮捕获（所以 Esc 本身不能这样绑，要改回去用「恢复默认」）。
///   撞车自动交换：把「融合」改成 Q 时，原本 Q 的「换血」会接走「融合」原来的键。
///
/// 【为什么用 IMGUI 而不是 UGUI】
///   设置面板是低频界面，UGUI 要手搓布局；OnGUI 直接用 CjkFont + GUILayout，
///   改一行文字不用重建预制体。代价：手柄不能在面板里导航（只能用鼠标 + 键盘 + 直接按手柄键绑定）。
///   这点已知，留作后续：要手柄导航得改成 UGUI Selectable。
/// </summary>
public class KeyBindUI : MonoBehaviour
{
    static KeyBindUI instance;
    public static bool IsOpen { get { return instance != null && instance.open; } }

    bool open;
    int capturing = -1;      // -1 = 没在捕获；否则是要改的行索引
    bool capturePad;         // 本行正在等手柄键（先按了手柄才置 true）
    string flash;
    float flashUntil;

    GUIStyle head, body, mono, dim, center;
    Texture2D bg;
    bool stylesReady;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void BootReg()
    {
        // 只注册 F8 监听，不建面板（面板第一次打开时才建）
        if (instance != null) return;
        var go = new GameObject("KeyBindUI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<KeyBindUI>();
    }

    public static void Show()
    {
        if (instance == null) BootReg();
        if (instance == null) return;
        instance.open = true;
        instance.capturing = -1;
        Debug.Log("[BIND] 打开按键设置");
    }

    public static void Hide()
    {
        if (instance == null) return;
        instance.open = false;
        instance.capturing = -1;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F8))
        {
            if (open) Hide(); else Show();
        }
        if (!open) return;

        if (capturing < 0) return;

        // 捕获：先看键盘/鼠标（0~349），再看手柄按钮（350~359）
        int cap = capturing;
        for (int i = 1; i < 350; i++)
        {
            KeyCode k = (KeyCode)i;
            if (!Input.GetKeyDown(k)) continue;

            // Esc 是「取消捕获」的约定键，不当成可绑定键（要恢复 Esc 用恢复默认）
            if (k == KeyCode.Escape) { CancelCapture(); return; }

            GameAction a = Bindings.ActionAt(cap);
            Bindings.SetKey(a, k);
            Flash("「" + Bindings.NameAt(cap) + "」已设为 " + Bindings.KeyName(k));
            Debug.Log("[BIND] 键盘 " + Bindings.NameAt(cap) + " = " + k);
            capturing = -1;
            return;
        }

        for (int b = 0; b < 10; b++)
        {
            if (!InputHub.PadDown(b)) continue;
            GameAction a = Bindings.ActionAt(cap);
            Bindings.SetPad(a, b);
            Flash("「" + Bindings.NameAt(cap) + "」手柄键已设为 " + Bindings.PadName(b));
            Debug.Log("[BIND] 手柄 " + Bindings.NameAt(cap) + " = " + Bindings.PadName(b));
            capturing = -1;
            return;
        }
    }

    void CancelCapture()
    {
        capturing = -1;
        Flash("已取消");
    }

    void Flash(string msg)
    {
        flash = msg;
        flashUntil = Time.unscaledTime + 2.2f;
    }

    void InitStyles()
    {
        Font f = CjkFont.Get();
        head = new GUIStyle(GUI.skin.label) { font = f, fontSize = 22, fontStyle = FontStyle.Bold };
        head.normal.textColor = new Color(1f, 0.90f, 0.60f);
        body = new GUIStyle(GUI.skin.label) { font = f, fontSize = 17 };
        body.normal.textColor = new Color(0.94f, 0.93f, 0.90f);
        mono = new GUIStyle(body) { fontSize = 16 };
        mono.normal.textColor = new Color(0.78f, 0.90f, 1f);
        dim = new GUIStyle(body) { fontSize = 15 };
        dim.normal.textColor = new Color(0.66f, 0.64f, 0.60f);
        center = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter };

        bg = new Texture2D(1, 1);
        bg.SetPixel(0, 0, new Color(0.06f, 0.06f, 0.08f, 0.95f));
        bg.Apply();
        stylesReady = true;
    }

    void OnGUI()
    {
        if (!open) return;
        if (!stylesReady) InitStyles();

        // 底层压暗（暂停菜单还开着，避免两层文字叠在一起看不清）
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), bg);

        const float W = 640f, H = 470f;
        Rect card = new Rect((Screen.width - W) * 0.5f, (Screen.height - H) * 0.5f, W, H);
        GUI.DrawTexture(card, bg);
        GUI.Box(card, GUIContent.none);

        GUILayout.BeginArea(new Rect(card.x + 26f, card.y + 18f, W - 52f, H - 32f));
        GUILayout.Label("按键设置", head);
        GUILayout.Label("点键位格 → 按下新键；Esc 取消。撞车会自动和别的动作交换。", dim);
        GUILayout.Space(8f);

        for (int i = 0; i < Bindings.Count; i++)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Bindings.NameAt(i), body, GUILayout.Width(90f));

            string keyLabel = (capturing == i) ? "按任意键…" : Bindings.KeyNameAt(i);
            if (GUILayout.Button(keyLabel, GUILayout.Width(200f), GUILayout.Height(38f)))
            {
                capturing = i;
                Flash("正在改「" + Bindings.NameAt(i) + "」的键盘键");
            }

            string padLabel = (capturing == i) ? "按手柄…" : Bindings.PadNameAt(i);
            if (GUILayout.Button(padLabel, GUILayout.Width(120f), GUILayout.Height(38f)))
            {
                capturing = i;
                Flash("正在改「" + Bindings.NameAt(i) + "」的手柄键");
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
        }

        GUILayout.Space(10f);
        if (!string.IsNullOrEmpty(flash) && Time.unscaledTime < flashUntil)
            GUILayout.Label(flash, mono);
        else
            GUILayout.Label("提示：射击默认是鼠标左键；手柄默认 RB。", dim);

        GUILayout.Space(8f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("恢复默认", GUILayout.Width(150f), GUILayout.Height(40f)))
        {
            Bindings.ResetDefaults();
            capturing = -1;
            Flash("已恢复默认");
        }
        if (GUILayout.Button("关闭", GUILayout.Width(150f), GUILayout.Height(40f)))
            Hide();
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }
}
