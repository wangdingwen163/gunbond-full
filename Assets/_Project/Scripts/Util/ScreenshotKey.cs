using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>【2026-10-28 · 取证】游戏内一键截图：F11
///
/// 背景：地砖缝亮线查了三轮都没定位到是谁在发亮。鼎文说他打的时候没法截图，
///   只能他自己按一下、把图发我。那就给他一个键，按完什么都不用管。
///
/// 按下 F11 会连拍 3 张（间隔 0.2s），并且**自动拍一组 A/B 对照**：
///   _A          原样
///   _B_nopostfx 同一帧强制关后处理（Bloom/曝光/ACES）—— 用来判定"光是不是后处理提亮的"
///   _C          再恢复原样（验证 A/B 不是偶然）
/// 注意：不是靠 F9 去手动切（鼎文实测 F9 没用），这里直接改 PostFxCamera.effectOn，绕开热键。
///
/// 每张图同一帧写两处日志：
///   · Debug.Log("[SHOT] ...")           —— 进 Player.log
///   · <截图目录>/shots.log（追加）      —— 就算 Player.log 丢了也能对上
/// 日志里有 相机位姿/玩家坐标/关卡/阶段/剩余怪/枪 ID/分辨率，方便我把图复现成同机位。
///
/// 存档位置：<exe 同级>/shots/
///   exe 同级 = Directory.GetParent(Application.dataPath)：玩家包里 dataPath=<exe>_Data，
///   编辑器里 dataPath=<工程>/Assets —— 两种都能落到"工程根 / exe 同级"，不用分支。
/// </summary>
public class ScreenshotKey : MonoBehaviour
{
    public static KeyCode hotkey = KeyCode.F11;

    const float StepGap = 0.20f;    // 三张之间的间隔（real 时间，暂停/慢动作也照拍）

    static ScreenshotKey inst;
    bool busy;
    string toast;
    float toastUntil;
    int pressCount;

    // ---------------- 启动：整个进程只建一次 ----------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (inst != null) return;
        GameObject go = new GameObject("ScreenshotKey");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<ScreenshotKey>();
        Debug.Log("[SHOT] 截图键就绪：" + hotkey + " → " + OutDir()
                  + "（按一次连拍 A 原样 / B 关后处理 / C 恢复）");
    }

    static string OutDir()
    {
        string custom = System.Environment.GetEnvironmentVariable("GB_SHOTDIR");
        if (!string.IsNullOrEmpty(custom)) return custom;

        string root = Application.dataPath;
        string parent = Directory.GetParent(root) != null
            ? Directory.GetParent(root).FullName
            : root;
        return Path.Combine(parent, "shots");
    }

    void Update()
    {
        AutoTest();
        if (!Input.GetKeyDown(hotkey)) return;
        if (busy) return;                       // 连拍期间再按忽略，避免叠加
        StartCoroutine(Burst());
    }

    bool autoTested;
    /// <summary>GB_SHOTTEST=1：无键盘环境下自证一次（batchmode 里 ScreenCapture 可能拍不到画面，
    ///   但能验证目录/文件名/日志字段都对）。</summary>
    void AutoTest()
    {
        if (autoTested) return;
        if (System.Environment.GetEnvironmentVariable("GB_SHOTTEST") == null) return;
        if (Time.realtimeSinceStartup < 5f) return;
        autoTested = true;
        Debug.Log("[SHOT] 自检模式，自动触发一次连拍");
        StartCoroutine(Burst());
    }

    // ---------------- 连拍主体 ----------------
    IEnumerator Burst()
    {
        busy = true;
        pressCount++;

        string dir = OutDir();
        try { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); }
        catch (System.Exception e) { Debug.LogWarning("[SHOT] 建目录失败 " + e.Message); }

        string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string baseName = "shot_" + stamp + "_p" + pressCount;

        PostFxCamera fx = Camera.main != null ? Camera.main.GetComponent<PostFxCamera>() : null;
        bool fx0 = fx != null && fx.effectOn;

        string[] tags = new string[] { "A", "B_nopostfx", "C" };
        string[] files = new string[3];

        for (int i = 0; i < tags.Length; i++)
        {
            // B 这一张把后处理关掉：直接改字段，不依赖 F9 热键
            if (fx != null) fx.effectOn = (i == 1) ? false : fx0;

            yield return null;                       // 过一帧，让 effectOn 生效
            yield return null;                       // 再过一帧（不要用 WaitForEndOfFrame：batchmode 下不触发，协程会卡死）

            string path = Path.Combine(dir, baseName + "_" + tags[i] + ".png");
            files[i] = path;
            try
            {
                ScreenCapture.CaptureScreenshot(path);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[SHOT] CaptureScreenshot 失败 " + e.Message);
                path = "(失败) " + e.Message;
            }

            string info = "[SHOT] " + tags[i] + " -> " + path + " | " + Describe(fx, i == 1);
            Debug.Log(info);
            AppendLog(dir, baseName + "_" + tags[i], info);

            toast = "已截图 " + (i + 1) + "/3" + (i == 1 ? "（关后处理）" : "");
            toastUntil = Time.unscaledTime + 1.0f;

            yield return new WaitForSecondsRealtime(StepGap);
        }

        if (fx != null) fx.effectOn = fx0;           // 恢复原状
        busy = false;

        toast = "已保存 3 张：" + baseName + "*";
        toastUntil = Time.unscaledTime + 2.5f;
        Debug.Log("[SHOT] 连拍完成 " + baseName + " 目录 " + dir + "\n  " + string.Join("\n  ", files));
    }

    /// <summary>把"这一帧到底是什么状态"写成一行，方便我复现同机位。</summary>
    string Describe(PostFxCamera fx, bool forcedOff)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("size=").Append(Screen.width).Append("x").Append(Screen.height);
        sb.Append(" q=").Append(QualitySettings.GetQualityLevel());
        sb.Append(" postfx=").Append(fx == null ? "无组件" : (fx.effectOn ? "on" : "off"));
        if (forcedOff) sb.Append("(强制关)");
        if (fx != null)
        {
            sb.Append(" thr=").Append(fx.threshold.ToString("F2"));
            sb.Append(" bloom=").Append(fx.bloomStrength.ToString("F2"));
            sb.Append(" exp=").Append(fx.exposure.ToString("F2"));
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 p = cam.transform.position;
            Vector3 e = cam.transform.eulerAngles;
            sb.Append(" cam=(").Append(p.x.ToString("F2")).Append(",").Append(p.y.ToString("F2")).Append(",").Append(p.z.ToString("F2")).Append(")");
            sb.Append(" rot=(").Append(e.x.ToString("F1")).Append(",").Append(e.y.ToString("F1")).Append(",").Append(e.z.ToString("F1")).Append(")");
            sb.Append(" fov=").Append(cam.fieldOfView.ToString("F1"));
        }

        PlayerHealth ph = Object.FindObjectOfType<PlayerHealth>();
        if (ph != null)
        {
            Vector3 pp = ph.transform.position;
            sb.Append(" player=(").Append(pp.x.ToString("F2")).Append(",").Append(pp.y.ToString("F2")).Append(",").Append(pp.z.ToString("F2")).Append(")");
            sb.Append(" hp=").Append(ph.starthealth).Append("/").Append(ph.maxHealth);
        }

        LevelDirector ld = LevelDirector.instance;
        if (ld != null)
        {
            sb.Append(" level=").Append(ld.WaveLevel);
            sb.Append(" wave=").Append(ld.WaveNo).Append("/").Append(ld.WaveTotal);
            sb.Append(" phase=").Append(ld.CurrentPhase);
            sb.Append(" queued=").Append(ld.QueuedEnemies);
        }

        WeaponRuntime wr = Object.FindObjectOfType<WeaponRuntime>();
        if (wr != null && wr.def != null) sb.Append(" gun=").Append(wr.def.id);

        return sb.ToString();
    }

    static void AppendLog(string dir, string name, string line)
    {
        try
        {
            File.AppendAllText(Path.Combine(dir, "shots.log"),
                System.DateTime.Now.ToString("HH:mm:ss") + " " + name + " " + line + "\n",
                new UTF8Encoding(false));
        }
        catch { /* 写日志失败不影响截图 */ }
    }

    // ---------------- 屏幕提示（很小，不挡视线） ----------------
    void OnGUI()
    {
        if (string.IsNullOrEmpty(toast) || Time.unscaledTime > toastUntil) return;

        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.fontSize = Mathf.Max(14, Screen.height / 45);
        st.alignment = TextAnchor.UpperRight;
        st.normal.textColor = Color.white;

        string s = toast;
        Vector2 sz = st.CalcSize(new GUIContent(s));
        Rect r = new Rect(Screen.width - sz.x - 24f, 16f, sz.x + 8f, sz.y + 4f);

        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(r, s, st);
    }
}
