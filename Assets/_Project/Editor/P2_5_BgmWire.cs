// P2.5-73 S5-4：BGM 两首的导入设置（Mono / Streaming 不必；用 CompressedInMemory + Vorbis）
using System.IO; using System.Text;
using UnityEditor; using UnityEngine;

public static class P2_5_BgmWire
{
    const string Dir = "Assets/Resources/GUNBOND";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\audio";

    [MenuItem("Tools/GUNBOND/P2.5-73 BGM 导入设置", false, 86)]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("== S5-4 BGM 导入设置 ==");
        foreach (var name in new string[] { "BGM_Menu", "BGM_Battle" })
        {
            string p = Dir + "/" + name + ".wav";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            var imp = AssetImporter.GetAtPath(p) as AudioImporter;
            if (clip == null || imp == null) { sb.AppendLine("  !! 找不到 " + p); continue; }
            imp.forceToMono = true;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;   // BGM 较长：常驻内存压缩，别 DecompressOnLoad
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            s.preloadAudioData = true;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
            sb.AppendLine("  " + name + "  时长 " + clip.length.ToString("F1") + "s  声道 " + clip.channels
                + "  频率 " + clip.frequency + "  -> CompressedInMemory/Vorbis60/Mono");
        }

        // 资源加载自检
        var m = Resources.Load<AudioClip>("GUNBOND/BGM_Menu");
        var b = Resources.Load<AudioClip>("GUNBOND/BGM_Battle");
        sb.AppendLine();
        sb.AppendLine("Resources.Load 自检: BGM_Menu=" + (m != null ? m.name + " " + m.length.ToString("F1") + "s" : "null")
            + "  BGM_Battle=" + (b != null ? b.name + " " + b.length.ToString("F1") + "s" : "null"));

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "bgmwire.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[S5-4] DONE");
    }
}
