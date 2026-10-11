// P2.5 · S5-5：扫 _Project/Audio/SFX → 生成/刷新 SoundLibrary.asset + 统一导入设置
//   菜单：Tools ▸ GUNBOND ▸ 音效-生成 SoundLibrary（幂等，保留 GUID）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEngine;

public static class P2_5_AudioWire
{
    const string SfxRoot = "Assets/_Project/Audio/SFX";
    const string AssetDir = "Assets/Resources/GUNBOND";
    const string AssetPath = AssetDir + "/SoundLibrary.asset";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\audio";

    // 期望事件清单（覆盖报告用）—— 与 P2.5_S5_音效事件清单.md 一致
    static readonly string[] EXPECT = {
        "SFX_Fire_AR","SFX_Fire_SR","SFX_Fire_SG","SFX_Fire_FT","SFX_Fire_GL",
        "SFX_Elem_Burn_Ignite","SFX_Elem_Frost_Freeze","SFX_Elem_Blast_Boom","SFX_Elem_Frag_Shards","SFX_Elem_Pierce_Hit","SFX_Elem_Siphon_Drain",
        "SFX_Hit_Enemy","SFX_Explosion","SFX_Enemy_Hurt_Fast","SFX_Enemy_Hurt_Tank","SFX_Enemy_Hurt_Big","SFX_Death_Small","SFX_Death_Big",
        "SFX_Player_Hurt","SFX_Player_Death","SFX_Player_Heal","SFX_Player_Armor",
        "SFX_Pickup_Material","SFX_Pickup_Heart","SFX_Fusion_Success","SFX_Upgrade_Choose",
        "SFX_Entrance_Burst","SFX_Entrance_Drop","SFX_Entrance_Mist",
        "SFX_UI_Click","SFX_UI_Back","SFX_UI_Open","SFX_UI_Close","SFX_UI_Select","SFX_UI_Error","SFX_UI_Switch",
    };

    [MenuItem("Tools/GUNBOND/音效-生成 SoundLibrary + 导入设置", false, 72)]
    public static void Build()
    {
        var sb = new StringBuilder(); sb.AppendLine("== P2.5 S5-5 音效接线：SoundLibrary 生成 ==");

        // ---------- 1) 导入设置 ----------
        var files = new List<string>();
        if (Directory.Exists(SfxRoot))
            foreach (var f in Directory.GetFiles(SfxRoot, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".ogg" || ext == ".wav" || ext == ".mp3") files.Add(f.Replace('\\', '/'));
            }
        int impN = 0, impFail = 0;
        foreach (var p in files)
        {
            try
            {
                var imp = AssetImporter.GetAtPath(p) as AudioImporter;
                if (imp == null) continue;
                imp.forceToMono = true;
                var s = imp.defaultSampleSettings;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.preloadAudioData = true;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
                impN++;
            }
            catch { impFail++; }
        }
        sb.AppendLine("① 统一导入设置（Mono/DecompressOnLoad/Preload/Vorbis70）：成功 " + impN + " 失败 " + impFail);

        // ---------- 2) 按「事件名 = 去掉 _NN」分组 ----------
        var groups = new Dictionary<string, List<AudioClip>>();
        foreach (var p in files)
        {
            string name = Path.GetFileNameWithoutExtension(p);          // SFX_Fire_AR_00
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            if (clip == null) continue;
            int cut = name.LastIndexOf('_');
            string id = (cut > 0 && name.Length - cut <= 3) ? name.Substring(0, cut) : name;   // 去掉 _00
            if (!groups.ContainsKey(id)) groups[id] = new List<AudioClip>();
            groups[id].Add(clip);
        }
        sb.AppendLine("② 扫到音效文件 " + files.Count + " 个 → 事件 " + groups.Count + " 条");

        // ---------- 3) 生成/刷新资产（原地改，保留 GUID） ----------
        Directory.CreateDirectory(AssetDir);
        var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(AssetPath);
        bool created = false;
        if (lib == null) { lib = ScriptableObject.CreateInstance<SoundLibrary>(); AssetDatabase.CreateAsset(lib, AssetPath); created = true; }

        // 【S5-5c】保留上一次「音量平衡 pass」写入的 volume / clipGains（按事件名 + clip 名匹配）
        var oldVol = new Dictionary<string, float>();
        var oldGain = new Dictionary<string, float>();
        if (lib != null && lib.entries != null)
            foreach (var oe in lib.entries)
            {
                if (oe == null || string.IsNullOrEmpty(oe.id)) continue;
                oldVol[oe.id] = oe.volume;
                if (oe.clips == null || oe.clipGains == null) continue;
                for (int i = 0; i < oe.clips.Length && i < oe.clipGains.Length; i++)
                    if (oe.clips[i] != null && oe.clipGains[i] > 0f) oldGain[oe.clips[i].name] = oe.clipGains[i];
            }

        var keep = new List<SoundLibrary.Entry>();
        foreach (var kv in groups)
        {
            var list = kv.Value; list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var e = new SoundLibrary.Entry { id = kv.Key, clips = list.ToArray(), volume = 1f, loop = false };
            var gg = new float[list.Count];
            for (int i = 0; i < list.Count; i++) { float g0; gg[i] = oldGain.TryGetValue(list[i].name, out g0) ? g0 : 1f; }
            e.clipGains = gg;
            float ov; if (oldVol.TryGetValue(kv.Key, out ov)) e.volume = ov;
            if (kv.Key == "SFX_Fire_FT") e.loop = true;     // loop 每次都设
            bool isNew = !oldVol.ContainsKey(kv.Key);       // 音量只在「新事件」给默认值，否则会盖掉 S5-5c 的平衡
            if (isNew)
            {
                if (kv.Key == "SFX_Fire_FT") e.volume = 0.8f;
                if (kv.Key == "SFX_Explosion") e.volume = 0.9f;
                if (kv.Key == "SFX_UI_Click") e.volume = 0.6f;
                if (kv.Key.StartsWith("SFX_Elem_")) e.volume = 0.85f;
                if (kv.Key.StartsWith("SFX_Entrance_")) e.volume = 0.8f;
            }
            keep.Add(e);
        }
        lib.entries = keep;
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        sb.AppendLine("③ SoundLibrary " + (created ? "新建" : "刷新") + " → " + AssetPath + "  事件 " + keep.Count + " 条");

        // ---------- 4) 覆盖报告 ----------
        int ok = 0; var miss = new List<string>();
        foreach (var id in EXPECT) { if (groups.ContainsKey(id)) ok++; else miss.Add(id); }
        sb.AppendLine("④ 期望事件覆盖 = " + ok + "/" + EXPECT.Length);
        if (miss.Count > 0) sb.AppendLine("   ⛔ 缺（按设计去 Freesound 筛 CC0 补）：" + string.Join(", ", miss.ToArray()));
        // 多余事件（Kenney 里下了但没进清单的）
        var extra = new List<string>();
        foreach (var kv in groups) { bool f = false; foreach (var id in EXPECT) if (id == kv.Key) { f = true; break; } if (!f) extra.Add(kv.Key); }
        if (extra.Count > 0) sb.AppendLine("   ➕ 清单外（备用）：" + string.Join(", ", extra.ToArray()));

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "audiowire.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[AudioWire]\n" + sb.ToString());
    }
}
