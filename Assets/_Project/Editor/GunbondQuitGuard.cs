#if UNITY_EDITOR
using System;
using System.IO;
using System.Threading;
using UnityEditor;

[InitializeOnLoad]
public static class GunbondQuitGuard
{
    const int STALL_SECONDS = 15;

    static GunbondQuitGuard()
    {
        // 【2026-10-24】批处理/无头跑跳过：本守卫会在日志 15s 不增长时 taskkill /T /F 整棵进程树，
        //   会把 AB/DPS 这类“跑到结束才写日志”的长跑验直接截断。
        if (System.Environment.GetEnvironmentVariable("GUNBOND_NO_QUITGUARD") == "1") return;
        EditorApplication.wantsToQuit += OnWantsQuit;
    }

    static bool OnWantsQuit()
    {
        try
        {
            string log = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Unity", "Editor", "Editor.log");
            if (!File.Exists(log)) return true;
            var t = new Thread(() => Watch(log)) { IsBackground = true, Name = "GunbondQuitGuard" };
            t.Start();
        }
        catch { }
        return true;
    }

    static void Watch(string log)
    {
        long lastLen = -1;
        int stalled = 0;
        for (int i = 0; i < 600; i++)
        {
            Thread.Sleep(1000);
            long len = -1;
            try { len = new FileInfo(log).Length; } catch { }
            if (len > 0 && len != lastLen) { lastLen = len; stalled = 0; }
            else stalled++;
            if (stalled >= STALL_SECONDS)
            {
                try
                {
                    string dbg = Path.Combine(Path.GetDirectoryName(log), "quitguard.log");
                    File.AppendAllText(dbg, System.DateTime.Now.ToString("HH:mm:ss") + " force-kill pid=" + System.Diagnostics.Process.GetCurrentProcess().Id + " logLen=" + len + System.Environment.NewLine);
                }
                catch { }
                try
                {
                    var me = System.Diagnostics.Process.GetCurrentProcess();
                    // 正确做法：延时在本线程里做，不要用 cmd + timeout（重定向会让 timeout 直接失败）
                    Thread.Sleep(1000);
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "taskkill.exe",
                        Arguments = "/PID " + me.Id + " /T /F",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
                catch { }
                return;
            }
        }
    }
}
#endif