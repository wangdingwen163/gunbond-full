// 【2026-11-14 · 菜单曲听不见】GB_AUDIODIAG=1：在封面（什么都不点）静态采样 20 秒，
//   把「此刻到底有哪些音源在响、音量多少、放的是哪个 clip、走到第几秒」全部打出来。
//   目的：分清是「没播」（isPlaying=false / volume=0 / clip 空）还是「播了但听不见」（音量低 / 频段不对 / 被 duck）。
//   只在 GB_AUDIODIAG=1 时挂载，正常游戏零影响。
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Audio;

public class MenuAudioProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_AUDIODIAG") != "1") return;
        var go = new GameObject("MenuAudioProbe");
        DontDestroyOnLoad(go);
        go.AddComponent<MenuAudioProbe>();
    }

    static void L(string s) { Debug.Log("[AUDIODIAG] " + s); }

    static AudioSource FindMusic()
    {
        var all = Object.FindObjectsOfType<AudioSource>();
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && all[i].gameObject.name == "music") return all[i];
        return null;
    }

    IEnumerator Start()
    {
        L("AudioListener.volume=" + AudioListener.volume
          + "  outputSampleRate=" + AudioSettings.outputSampleRate
          + "  speakerMode=" + AudioSettings.speakerMode
          + "  MusicVolume=" + AudioManager.MusicVolume
          + "  MusicBoost=" + BgmDirector.MusicBoost);

        for (int tick = 0; tick < 10; tick++)
        {
            yield return new WaitForSecondsRealtime(2f);
            var all = Object.FindObjectsOfType<AudioSource>();
            var sb = new StringBuilder();
            int shown = 0;
            for (int i = 0; i < all.Length; i++)
            {
                AudioSource a = all[i];
                if (a == null) continue;
                bool interesting = a.isPlaying || a.volume > 0.001f;
                if (!interesting) continue;
                shown++;
                if (shown > 12) break;
                AudioMixerGroup g = a.outputAudioMixerGroup;
                sb.Append("\n  [" + tick + "s] " + a.gameObject.name
                          + " playing=" + a.isPlaying
                          + " vol=" + a.volume.ToString("F3")
                          + " mute=" + a.mute
                          + " loop=" + a.loop
                          + " blend=" + a.spatialBlend.ToString("F2")
                          + " time=" + (a.clip != null ? a.time.ToString("F1") : "-")
                          + " clip=" + (a.clip != null ? a.clip.name + "(" + a.clip.length.ToString("F1") + "s)" : "null")
                          + " mixer=" + (g != null ? g.name : "none")
                          + " pos=" + a.transform.position.ToString("F1"));
            }
            // 【关键证据】直接读 DSP 输出缓冲：非 0 就证明「真的在往声卡送声音」
            var music = FindMusic();
            if (music != null)
            {
                var chunk = new float[1024];
                music.GetOutputData(chunk, 0);   // 返回 void，填满 chunk
                int got = chunk.Length;
                double sum = 0; float peakv = 0f;
                for (int i = 0; i < got; i++) { sum += chunk[i] * chunk[i]; if (Mathf.Abs(chunk[i]) > peakv) peakv = Mathf.Abs(chunk[i]); }
                float rms = got > 0 ? Mathf.Sqrt((float)(sum / got)) : 0f;
                L("DSP 输出[" + (tick * 2) + "s]：样本=" + got
                  + " RMS=" + (rms > 0f ? (20f * Mathf.Log10(rms)).ToString("F1") + " dBFS" : "-inf")
                  + " 峰值=" + (peakv > 0f ? (20f * Mathf.Log10(peakv)).ToString("F1") + " dBFS" : "-inf")
                  + " → " + (rms > 0.0005f ? "有声" : "**静音**"));
            }
            L("采样 " + (tick * 2) + "s：有声音源 " + shown + " 个" + sb.ToString());
        }

        L("采样结束");
        Application.Quit();
    }
}
