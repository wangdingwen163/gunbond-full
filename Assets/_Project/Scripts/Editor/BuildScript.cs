using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 一键打包（Windows x64）。
///
/// 用法（命令行）：
///   Unity.exe -batchmode -nographics -quit -projectPath &lt;repo&gt; ^
///             -logFile - -executeMethod BuildScript.BuildWindows -out E:/GUNBOND_Builds [-mono] [-dev]
///
///   * 默认 IL2CPP + Release
///   * `-mono` 走 Mono（本机未装 Windows IL2CPP 模块时用，快很多）
///   * `-dev`  Development Build（带 Profiler / 调试符号）
///
/// 脚本会**先记下原来的 ScriptingBackend，打完再改回去**，不污染工程设置。
/// </summary>
public static class BuildScript
{
    public const string MainScene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ProductName = "GUNBOND";

    static string Arg(string[] args, string key, string def)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        return def;
    }

    static bool Flag(string[] args, string key)
    {
        for (int i = 0; i < args.Length; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    public static void BuildWindows()
    {
        string[] args = Environment.GetCommandLineArgs();

        bool mono  = Flag(args, "-mono");
        bool dev   = Flag(args, "-dev");
        string outRoot = Arg(args, "-out", "E:/GUNBOND_Builds");

        string tag = (mono ? "mono" : "il2cpp") + (dev ? "-dev" : "-release");
        string outDir = Path.Combine(outRoot, tag).Replace('\\', '/');
        Directory.CreateDirectory(outDir);

        var group = BuildTargetGroup.Standalone;
        var target = BuildTarget.StandaloneWindows64;

        // ---- 记下原设置，打完还原 ----
        ScriptingImplementation prevBackend = PlayerSettings.GetScriptingBackend(group);
        Il2CppCompilerConfiguration prevCfg = PlayerSettings.GetIl2CppCompilerConfiguration(group);

        var sb = new StringBuilder();
        sb.AppendLine("[BUILD] 目标        = " + target);
        sb.AppendLine("[BUILD] 后端        = " + (mono ? "Mono" : "IL2CPP"));
        sb.AppendLine("[BUILD] 配置        = " + (dev ? "Development" : "Release"));
        sb.AppendLine("[BUILD] 输出        = " + outDir);
        sb.AppendLine("[BUILD] 产品名      = " + PlayerSettings.productName);
        sb.AppendLine("[BUILD] 公司名      = " + PlayerSettings.companyName);
        sb.AppendLine("[BUILD] 版本        = " + PlayerSettings.bundleVersion);
        sb.AppendLine("[BUILD] 场景        = " + MainScene);
        Debug.Log(sb.ToString());

        int exit = 0;
        try
        {
            PlayerSettings.SetScriptingBackend(group,
                mono ? ScriptingImplementation.Mono2x : ScriptingImplementation.IL2CPP);
            if (!mono)
                PlayerSettings.SetIl2CppCompilerConfiguration(group, Il2CppCompilerConfiguration.Release);

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { MainScene },
                locationPathName = Path.Combine(outDir, ProductName + ".exe"),
                target = target,
                targetGroup = group,
                options = dev ? BuildOptions.Development : BuildOptions.None,
            };

            DateTime t0 = DateTime.Now;
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            TimeSpan dt = DateTime.Now - t0;

            BuildSummary sum = rep.summary;
            Debug.Log("[BUILD] 结果 = " + sum.result
                      + "  成功 " + sum.totalSize + " B"
                      + "  错误 " + sum.totalErrors + "  警告 " + sum.totalWarnings
                      + "  耗时 " + dt.TotalSeconds.ToString("F1") + "s");

            if (sum.result != BuildResult.Succeeded)
            {
                Debug.LogError("[BUILD] 打包失败");
                exit = 1;
            }
            else
            {
                string exe = Path.Combine(outDir, ProductName + ".exe");
                Debug.Log("[BUILD] ✅ 产物 = " + exe
                          + "  (" + (File.Exists(exe) ? new FileInfo(exe).Length + " B" : "文件不存在?!") + ")");
                Debug.Log("[BUILD] 目录文件数 = " + Directory.GetFiles(outDir, "*", SearchOption.AllDirectories).Length);
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[BUILD] 异常: " + e);
            exit = 1;
        }
        finally
        {
            // ---- 还原设置，别把工程改脏 ----
            PlayerSettings.SetScriptingBackend(group, prevBackend);
            PlayerSettings.SetIl2CppCompilerConfiguration(group, prevCfg);
            AssetDatabase.SaveAssets();
        }

        EditorApplication.Exit(exit);
    }
}
