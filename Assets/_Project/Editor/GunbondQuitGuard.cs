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
                    var me = System.Diagnostics.Process.GetCurrentProcess();
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = "/c timeout /t 1 >nul & taskkill /PID " + me.Id + " /T /F",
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