// GUNBOND · 启动期诊断日志的总闸（A4 清调试件）
//
// 背景：玩家 / 上架审核看到的是「安静启动」，但排查问题时又需要这些一次性日志
//   （画布尺寸、玩家染色、文字套皮、血条校准……）。
// 所以：**编辑器里、Development Build 里默认打；Release 包里默认不打**，
//   需要时在启动前设 `GB_VERBOSE=1` 也能开（不用重新打包）。
//
// 用法：把纯诊断的 Debug.Log 换成 Dbg.Log；有玩法意义的（关卡/绑定/报错警告）保持 Debug.Log。
using UnityEngine;

public static class Dbg
{
    static int mode = -1;

    public static bool On
    {
        get
        {
            if (mode < 0)
            {
                bool dev = false;
#if UNITY_EDITOR
                dev = true;
#endif
#if DEVELOPMENT_BUILD
                dev = true;
#endif
                bool env = System.Environment.GetEnvironmentVariable("GB_VERBOSE") == "1";
                mode = (dev || env) ? 1 : 0;
            }
            return mode == 1;
        }
    }

    public static void Log(string msg)
    {
        if (On) Debug.Log(msg);
    }

    public static void Warn(string msg)
    {
        if (On) Debug.LogWarning(msg);
    }
}
