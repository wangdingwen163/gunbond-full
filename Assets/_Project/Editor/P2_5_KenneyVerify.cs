// GUNBOND 路 P2.5 Kenney 绱犳潗楠岃瘉宸ュ叿锛圗ditor Only 路 涓存椂宸ュ叿锛岄獙璇佸畬鍙垹锛?
//
// 鈽?v2 鏀瑰姩锛?026-10-04 娣卞锛岀涓€娆℃病璺戣捣鏉ヤ箣鍚庯級锛?
//   1) 鏀逛负 **鍏ㄨ嚜鍔?*锛氱紪璇戝畬鎴愬悗鑷姩鎵ц涓€娆★紙涓嶄緷璧栫偣鑿滃崟锛夛紝鍐欏畬缁撴灉灏卞仠
//   2) **涓嶅啀鏂板缓/淇濆瓨鍦烘櫙** 鈫?鏀逛负鍦ㄥ綋鍓嶅満鏅噷寤轰竴涓复鏃舵牴瀵硅薄锛屽嚭瀹屽浘绔嬪埢閿€姣?
//      锛堝師鐗?NewScene 浼氬脊銆屼繚瀛樺満鏅?銆嶅璇濇锛屾槸瀹冩病璺戣捣鏉ョ殑鏈€鍙兘鍘熷洜锛?
//   3) 鐢?*涓撶敤 Layer 30** 闅旂锛氫复鏃剁浉鏈?鐏厜鍙収 Layer 30 鈫?**瀹屽叏涓嶆薄鏌撲綘褰撳墠鍦烘櫙鐨勭敾闈?*
//   4) 鐩告満鏀逛负**鐩存帴寮曠敤**锛堜笉鐢?Camera.main锛岄伩鍏嶅鐩告満姝т箟锛?
//   5) 鍦?Play 妯″紡涓嬭嚜鍔?*绛夊緟**锛岄€€鍑?Play 鍚庤嚜鍔ㄦ墽琛?
//
// 鑿滃崟锛堟墜鍔ㄩ噸璺戠敤锛夛細Tools 鈻?GUNBOND 鈻?P2.5-Kenney

using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class P2_5_KenneyVerify
{
    const string KenneyRoot = "Assets/_Project/Art/Kenney";
    const string OutDir      = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const int    TempLayer   = 30;   // 涓撶敤闅旂灞傦紙鐩告満/鐏厜鍙収杩欎竴灞傦級

    // 娓告垙鐪熸満鐩告満锛堜粠 Gunbond_Main.unity 瀹炴祴鎶勫嚭锛?
    static readonly Vector3 CamPos = new Vector3(1f, 15f, -22f);
    static readonly Vector3 CamRot = new Vector3(30f, 0f, 0f);
    const float CamOrthoSize = 6.75f;
    // 鈽?鐪熸満鐩告満鐨?*娉ㄨ鐐?*锛氫粠 (1,15,-22) 娌?30掳 淇鎵撳埌 y=0 骞抽潰鐨勮惤鐐?
    //   = (1, 0, 3.98) 鈥斺€?绔炴妧鍦哄繀椤讳互瀹冧负涓績锛屽惁鍒欎富浣撲細璺戝嚭灞忓箷
    static readonly Vector3 ArenaCenter = new Vector3(1f, 0f, 4f);

    static Camera tempCam;
    static PostFxCamera tempPostFx;
    static bool hasSavedPostFx;
    static float s_threshold, s_bloom, s_exposure, s_sat, s_vig, s_shStart, s_shWidth, s_shDesat, s_shDark;

    // 娓叉煋鏈熼棿瑕佷复鏃跺叧鎺夌殑涓滆タ锛堝畬浜嬪師鏍锋仮澶嶏級
    static readonly System.Collections.Generic.List<Light> mutedLights = new System.Collections.Generic.List<Light>();
    static UnityEngine.Rendering.AmbientMode savedAmbMode;
    static Color savedAmbLight;
    static float savedAmbIntensity;

    // ============================================================ 鑷姩鎵ц

    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        if (!System.IO.Directory.Exists(OutDir)) System.IO.Directory.CreateDirectory(OutDir);
        string done = Path.Combine(OutDir, "_auto_done.txt");
        if (File.Exists(done)) return;                 // 宸茬粡鎴愬姛璺戣繃锛屼笉鍐嶆墦鎵?

        double t0 = EditorApplication.timeSinceStartup;
        int waited = 0;

        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            // 绛?Play 妯″紡缁撴潫锛堝缓鐗╀綋/娓叉煋蹇呴』鍦ㄩ潪 Play 涓嬪仛锛?
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                waited++;
                if (waited == 1)
                    Debug.Log("[P2.5] 妫€娴嬪埌 Play 妯″紡 鈥斺€?閫€鍑?Play锛堟寜 鈻?鍋滄锛夊悗鎴戜細鑷姩寮€濮嬨€?);
                if (EditorApplication.timeSinceStartup - t0 > 1800) EditorApplication.update -= tick;
                return;
            }
            if (waited > 0)
                Debug.Log("[P2.5] Play 妯″紡宸查€€鍑?鈥斺€?寮€濮嬭嚜鍔ㄩ獙璇佲€?);
            EditorApplication.update -= tick;
            try
            {
                RunAll();
                File.WriteAllText(done, System.DateTime.Now.ToString("s"), new UTF8Encoding(false));
                Debug.Log("[P2.5] 鉁?鑷姩楠岃瘉瀹屾垚锛岀粨鏋滃湪锛? + OutDir);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[P2.5] 鑷姩楠岃瘉澶辫触锛? + e);
            }
        };
        EditorApplication.update += tick;
    }

    [MenuItem("Tools/GUNBOND/P2.5-Kenney/鈽?鎵嬪姩璺戜竴閬嶏紙寤轰复鏃跺満 鈫?鎶ュ憡 鈫?涓ゅ紶鍥撅級", false, 20)]
    public static void RunAll()
    {
        // ---- 闃舵 1锛欿enney 缁煎悎鍦猴紙绱犳潗/鏉愯川/灏哄锛?---
        var root = BuildTempScene();
        if (root == null) { Debug.LogError("[P2.5] 涓存椂鍦哄缓涓嶈捣鏉ワ紝涓"); return; }
        try
        {
            Report();
            // ① 素材体检图（无后处理，纯粹看素材）
            if (tempPostFx != null) tempPostFx.effectOn = false;
            Shot(1600, 900, "kenney_native_1600x900.png", 0, 0);
            // ② ★ 接近最终观感：开**游戏真正的后处理**
            if (tempPostFx != null) tempPostFx.effectOn = true;
            Shot(1600, 900, "look_withPostFx_1600x900.png", 0, 0);
            // ③ 后处理 + 像素化
            Shot(480, 270, "look_withPostFx_pixel_480x270.png", 1600, 900);
            if (tempPostFx != null) tempPostFx.effectOn = false;
        }
        finally
        {
            Object.DestroyImmediate(root);
            RestoreScene();
            Debug.Log("[P2.5] 闃舵 1 瀹屾垚锛圞enney 缁煎悎鍦猴級");
        }

        // ---- 闃舵 2锛氬叚鍏冪礌 VFX 鍙鎬?----
        var root2 = BuildElementScene();
        try
        {
            Shot(1600, 900, "elements_native_1600x900.png", 0, 0);
            Shot(480, 270, "elements_pixel_480x270.png", 1600, 900);
        }
        finally
        {
            Object.DestroyImmediate(root2);
            RestoreScene();
            Debug.Log("[P2.5] 闃舵 2 瀹屾垚锛堝叚鍏冪礌 VFX锛?);
        }

        // ---- 闃舵 3锛氭晫浜?Plan-A 涓夋€佹紨绀?----
        var root3 = BuildPlanAScene();
        try
        {
            Shot(1600, 900, "enemy_planA_native_1600x900.png", 0, 0);
            Shot(480, 270, "enemy_planA_pixel_480x270.png", 1600, 900);
        }
        finally
        {
            Object.DestroyImmediate(root3);
            RestoreScene();
            Debug.Log("[P2.5] 闃舵 3 瀹屾垚锛堟晫浜?Plan-A锛?);
        }

        Debug.Log("[P2.5] 鉁?鍏ㄩ儴瀹屾垚锛屽浘鍦細" + OutDir);
    }

    // ============================================================ 鍑嗗鐏厜/鐜锛堝叡鐢級

    static void PrepareLighting()
    {
        mutedLights.Clear();
        foreach (var l in Object.FindObjectsOfType<Light>(true))
            if (l.enabled) { mutedLights.Add(l); l.enabled = false; }
        savedAmbMode = RenderSettings.ambientMode;
        savedAmbLight = RenderSettings.ambientLight;
        savedAmbIntensity = RenderSettings.ambientIntensity;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.24f, 0.30f);
        RenderSettings.ambientIntensity = 1f;
    }

    static void MakeCamAndLight(GameObject root, out Camera cam)
    {
        // 先把场景里现成的 PostFxCamera（游戏真正的后处理）参数抄下来
        if (!hasSavedPostFx)
        {
            var src = Object.FindObjectOfType<PostFxCamera>(true);
            if (src != null)
            {
                s_threshold = src.threshold; s_bloom = src.bloomStrength; s_exposure = src.exposure;
                s_sat = src.saturation; s_vig = src.vignette;
                s_shStart = src.shadowStart; s_shWidth = src.shadowWidth;
                s_shDesat = src.shadowDesat; s_shDark = src.shadowDarken;
                hasSavedPostFx = true;
                Debug.Log("[P2.5] 已抄下游戏后处理参数（Bloom " + s_bloom + " / 曝光 " + s_exposure + " / 暗角 " + s_vig + "）");
            }
            else Debug.LogWarning("[P2.5] 当前场景里没找到 PostFxCamera —— 对比图不会有后处理");
        }

        var lightGo = new GameObject("TempLight");
        lightGo.transform.SetParent(root.transform, false);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.05f;
        light.color = new Color(1f, 0.97f, 0.92f);
        light.shadows = LightShadows.Soft;          // ★ 开阴影
        light.shadowStrength = 0.62f;
        light.cullingMask = 1 << TempLayer;
        lightGo.transform.rotation = Quaternion.Euler(52f, -28f, 0f);

        var camGo = new GameObject("TempCam");
        camGo.transform.SetParent(root.transform, false);
        cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = CamOrthoSize;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 1000f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.13f, 0.16f, 0.22f);
        cam.cullingMask = 1 << TempLayer;
        cam.allowHDR = true;                         // ★ 开 HDR（后处理需要）
        camGo.transform.position = CamPos;
        camGo.transform.rotation = Quaternion.Euler(CamRot);

        // ★ 把游戏的后处理挂到临时相机上
        tempPostFx = camGo.AddComponent<PostFxCamera>();
        if (hasSavedPostFx)
        {
            tempPostFx.threshold = s_threshold; tempPostFx.bloomStrength = s_bloom;
            tempPostFx.exposure = s_exposure; tempPostFx.saturation = s_sat; tempPostFx.vignette = s_vig;
            tempPostFx.shadowStart = s_shStart; tempPostFx.shadowWidth = s_shWidth;
            tempPostFx.shadowDesat = s_shDesat; tempPostFx.shadowDarken = s_shDark;
        }
        tempPostFx.hotkeyEnabled = false;
        tempPostFx.effectOn = false;                 // 默认关，由 RunAll 控制

        tempCam = cam;
    }

    static Material MakeEmissive(Color baseCol, Color emis, float emisStr)
    {
        var sh = Shader.Find("Standard");
        var m = new Material(sh);
        m.SetColor("_Color", baseCol);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emis * emisStr);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        return m;
    }

    static GameObject SpawnPrim(PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, GameObject root)
    {
        var go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(root.transform, true);
        go.transform.position = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        SetLayerRecursive(go, TempLayer);
        return go;
    }

    // ============================================================ 闃舵 2锛氬叚鍏冪礌 VFX

    // 娓告垙鐪熷疄鐨?6 鍏冪礌锛堜笌浠ｇ爜/鏁版嵁琛ㄤ竴鑷达級
    static readonly string[] ElemNames = { "鐏肩儳 BURN", "绌块€?PIERCE", "鐖嗚 BLAST", "鐮寸墖 FRAG", "鍐板喕 FROST", "鍚歌 SIPHON" };
    static readonly Color[] ElemColors = {
        new Color(1.00f, 0.45f, 0.05f),  // 鐏肩儳 = 姗?
        new Color(1.00f, 0.90f, 0.10f),  // 绌块€?= 榛?
        new Color(1.00f, 0.15f, 0.10f),  // 鐖嗚 = 绾?
        new Color(0.70f, 0.25f, 0.95f),  // 鐮寸墖 = 绱?
        new Color(0.20f, 0.85f, 1.00f),  // 鍐板喕 = 闈?
        new Color(0.25f, 0.95f, 0.35f),  // 鍚歌 = 缁?
    };

    static GameObject BuildElementScene()
    {
        PrepareLighting();
        var root = new GameObject("__P2_5_ELEM__");
        SetLayerRecursive(root, TempLayer);
        MakeCamAndLight(root, out Camera cam);

        // 鍦伴潰锛氫竴鎺掕崏鍦扮綉鏍?
        for (int x = -6; x <= 6; x++)
            for (int z = -4; z <= 4; z++)
                Spawn("mini-forest/patch-grass", ArenaCenter + new Vector3(x, 0f, z), root);

        // 6 涓厓绱狅細姣忎釜 = 涓€涓彂鍏夌悆 + 鍦伴潰鍏夋檿 + 鍑犵矑椋炴暎绮掑瓙锛堢敤灏忕悆浠ｆ浛锛?
        for (int i = 0; i < 6; i++)
        {
            float px = ArenaCenter.x + (i - 2.5f) * 1.9f;
            float pz = ArenaCenter.z + 0.2f;
            var col = ElemColors[i];

            // 涓荤悆锛堝彂鍏夛級
            var mat = MakeEmissive(col, col, 2.2f);
            var ball = SpawnPrim(PrimitiveType.Sphere, new Vector3(px, 0.75f, pz), Vector3.one * 0.95f, mat, root);
            ball.name = "elem_" + i;

            // 鍦伴潰鎶曞奖鍏夋檿
            var mat2 = MakeEmissive(col * 0.35f, col, 1.1f);
            SpawnPrim(PrimitiveType.Cylinder, new Vector3(px, 0.19f, pz), new Vector3(1.5f, 0.02f, 1.5f), mat2, root).name = "glow_" + i;

            // 鍥涙暎绮掑瓙锛堝皬鐞冿級
            for (int k = 0; k < 4; k++)
            {
                float a = k * 90f * Mathf.Deg2Rad + i * 0.6f;
                float rr = 0.9f + 0.15f * k;
                var pm = MakeEmissive(col, col, 2.6f);
                SpawnPrim(PrimitiveType.Sphere,
                    new Vector3(px + Mathf.Cos(a) * rr, 0.45f + 0.25f * ((k % 2) + 1), pz + Mathf.Sin(a) * rr),
                    Vector3.one * 0.22f, pm, root);
            }
        }

        Debug.Log("[P2.5] 鍏厓绱犲満鎼ソ锛氱伡鐑?绌块€?鐖嗚/鐮寸墖/鍐板喕/鍚歌");
        return root;
    }

    // ============================================================ 闃舵 3锛氭晫浜?Plan-A 涓夋€?

    static GameObject BuildPlanAScene()
    {
        PrepareLighting();
        var root = new GameObject("__P2_5_PLANA__");
        SetLayerRecursive(root, TempLayer);
        MakeCamAndLight(root, out Camera cam);

        string[] packs = { "cube-pets/animal-polar", "cube-pets/animal-bunny", "cube-pets/animal-elephant" };

        // 3 琛岋紙鐘舵€侊級 脳 3 鍒楋紙鏁屼汉锛?
        // 琛?0 = 姝ｅ父銆€琛?1 = 鍙楀嚮闂櫧銆€琛?2 = 姝讳骸纰庡潡
        for (int col = 0; col < 3; col++)
        {
            for (int row = 0; row < 3; row++)
            {
                var pos = ArenaCenter + new Vector3((col - 1) * 2.6f, 0f, (row - 1) * 2.6f);
                var go = Spawn(packs[col], pos, root);
                if (go == null) continue;
                go.name = string.Format("p{0}_r{1}", col, row);

                if (row == 1)
                {
                    // 鍙楀嚮鎬侊細鍏ㄨ韩鎺ㄧ櫧 + 楂樿嚜鍙戝厜锛堟ā鎷熼棯鐧斤級
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        var m = r.material;
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_Color", Color.white);
                        m.SetColor("_EmissionColor", new Color(1.4f, 1.4f, 1.4f));
                    }
                }
                else if (row == 2)
                {
                    // 姝讳骸鎬侊細鎶婃墍鏈夊瓙鍧楁寜闅忔満鏂瑰悜鎶涙暎 + 鏃嬭浆锛堟ā鎷熴€岀Н鏈ㄦ暎钀姐€嶏級
                    var children = new System.Collections.Generic.List<Transform>();
                    foreach (Transform t in go.transform) children.Add(t);
                    var rng = new System.Random(1234 + col);
                    foreach (var t in children)
                    {
                        float ang = (float)(rng.NextDouble() * Mathf.PI * 2f);
                        float dist = 0.25f + (float)rng.NextDouble() * 0.75f;
                        float up = 0.10f + (float)rng.NextDouble() * 0.75f;
                        t.localPosition += new Vector3(Mathf.Cos(ang) * dist, up, Mathf.Sin(ang) * dist);
                        t.localRotation *= Quaternion.Euler(
                            (float)(rng.NextDouble() * 180 - 90),
                            (float)(rng.NextDouble() * 360),
                            (float)(rng.NextDouble() * 180 - 90));
                    }
                    // 纰庡潡绋嶅井鍙樻殫锛堝け鍘荤敓鍛藉姏锛?
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        var m = r.material;
                        m.SetColor("_Color", new Color(0.55f, 0.55f, 0.60f, 1f));
                    }
                }
            }
        }

        Debug.Log("[P2.5] Plan-A 婕旂ず鍦烘惌濂斤細3 鏁屼汉 脳 3 鎬侊紙姝ｅ父 / 鍙楀嚮闂櫧 / 姝讳骸纰庡潡锛?);
        return root;
    }

    // ============================================================ 鍑哄浘

    // ============================================================ 寤轰复鏃跺満

    static GameObject BuildTempScene()
    {
        // ---- 鍏堝睆钄藉満鏅師鏈夌伅鍏?+ 鎺ョ鐜鍏夛紙鍚﹀垯涓庡師鐏弻閲嶆墦鍏?鈫?鍏ㄧ櫧杩囨洕锛?---
        mutedLights.Clear();
        foreach (var l in Object.FindObjectsOfType<Light>(true))
        {
            if (l.enabled) { mutedLights.Add(l); l.enabled = false; }
        }
        savedAmbMode = RenderSettings.ambientMode;
        savedAmbLight = RenderSettings.ambientLight;
        savedAmbIntensity = RenderSettings.ambientIntensity;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.24f, 0.30f);
        RenderSettings.ambientIntensity = 1f;

        var root = new GameObject("__P2_5_TEMP__");
        SetLayerRecursive(root, TempLayer);

        // 鍏夛紙鍦烘櫙鐏凡琚叧锛岃繖涓€鐩忓氨鏄敮涓€鍏夋簮锛?
        var lightGo = new GameObject("TempLight");
        lightGo.transform.SetParent(root.transform, false);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 0.92f;
        light.color = new Color(1f, 0.97f, 0.92f);
        light.cullingMask = 1 << TempLayer;
        lightGo.transform.rotation = Quaternion.Euler(52f, -28f, 0f);

        // 鐩告満锛堢収鎶勭湡鏈猴紱鍙収 Layer 30锛?
        var camGo = new GameObject("TempCam");
        camGo.transform.SetParent(root.transform, false);
        tempCam = camGo.AddComponent<Camera>();
        tempCam.orthographic = true;
        tempCam.orthographicSize = CamOrthoSize;
        tempCam.nearClipPlane = 0.3f;
        tempCam.farClipPlane = 1000f;
        tempCam.clearFlags = CameraClearFlags.SolidColor;
        tempCam.backgroundColor = new Color(0.16f, 0.19f, 0.25f);
        tempCam.cullingMask = 1 << TempLayer;
        tempCam.allowHDR = false;          // 鏃?ACES 鑹茶皟鏄犲皠 鈫?鍏虫帀 HDR 闃叉孩鍑?
        camGo.transform.position = CamPos;
        camGo.transform.rotation = Quaternion.Euler(CamRot);

        // 鍦伴潰锛歮ini-forest patch-grass锛堝疄娴?1.0 x 1.0 缃戞牸锛夛紝浠ユ敞瑙嗙偣涓轰腑蹇?
        for (int x = -6; x <= 6; x++)
            for (int z = -4; z <= 4; z++)
                Spawn("mini-forest/patch-grass", ArenaCenter + new Vector3(x, 0f, z), root);

        // 鏁屼汉锛歝ube-pets 涓夊彧锛堢唺 / 鍏?/ 璞★級鈥斺€?鎽嗘垚涓€鍙ぇ锛堣薄锛夈€佷竴鍙腑锛堢唺锛夈€佷竴鍙皬锛堝厰锛変究浜庣湅浣撻噺宸?
        Spawn("cube-pets/animal-elephant", ArenaCenter + new Vector3(-2.5f, 0f,  1.5f), root);
        Spawn("cube-pets/animal-polar",    ArenaCenter + new Vector3( 0.5f, 0f,  1.8f), root);
        Spawn("cube-pets/animal-bunny",    ArenaCenter + new Vector3( 3.0f, 0f,  1.2f), root);

        // 鐜╁锛歮ini-forest archer + blaster-kit 鏋?
        var hero = Spawn("mini-forest/character-archer", ArenaCenter + new Vector3(0.5f, 0f, -1.6f), root);
        if (hero != null)
        {
            hero.transform.localScale = Vector3.one * 1.6f;   // archer 鍘熷浠?0.82 楂?
            var gun = Spawn("blaster-kit/blaster-a", Vector3.zero, root);
            if (gun != null)
            {
                gun.transform.SetParent(hero.transform, false);
                gun.transform.localPosition = new Vector3(0f, 0.45f, 0.3f);
                gun.transform.localScale = Vector3.one * 1.2f;
            }
        }

        // 閬撳叿
        Spawn("mini-forest/tree",            ArenaCenter + new Vector3(-5f, 0f, -3f), root);
        Spawn("mini-forest/rocks-low",       ArenaCenter + new Vector3( 5f, 0f, -3f), root);
        Spawn("mini-dungeon/barrel",         ArenaCenter + new Vector3( 4.5f, 0f, 2.5f), root);
        Spawn("mini-dungeon/wood-structure", ArenaCenter + new Vector3(-4.5f, 0f, 2.5f), root);

        Debug.Log("[P2.5] 涓存椂鍦烘惌濂斤細3 鏁屼汉(璞?鐔?鍏? + 鐜╁(archer+鏋? + 13x9 鑽夊湴 + 閬撳叿锛屼腑蹇?" + ArenaCenter);
        return root;
    }

    static void RestoreScene()
    {
        foreach (var l in mutedLights) if (l != null) l.enabled = true;
        mutedLights.Clear();
        RenderSettings.ambientMode = savedAmbMode;
        RenderSettings.ambientLight = savedAmbLight;
        RenderSettings.ambientIntensity = savedAmbIntensity;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
    }

    static GameObject Spawn(string rel, Vector3 pos, GameObject root)
    {
        string p = KenneyRoot + "/" + rel + ".fbx";
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(p);
        if (asset == null) { Debug.LogWarning("[P2.5] 鎵句笉鍒版ā鍨嬶細" + p); return null; }
        var inst = (GameObject)Object.Instantiate(asset);
        inst.name = Path.GetFileNameWithoutExtension(rel);
        inst.transform.SetParent(root.transform, true);
        inst.transform.position = pos;
        SetLayerRecursive(inst, TempLayer);
        // 淇濆簳锛氳嫢 FBX 鑷姩鎸傝创鍥炬病鐢熸晥锛屾墜鍔ㄦ寕涓婅鍖呯殑 colormap.png
        // 锛堢敤 renderer.material 鐢熸垚瀹炰緥锛屼笉鍔ㄨ祫浜ф湰浣擄級
        string pack = rel.Substring(0, rel.IndexOf('/'));
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(KenneyRoot + "/" + pack + "/colormap.png");
        if (atlas != null)
        {
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.material;
                if (m != null && m.HasProperty("_MainTex") && m.GetTexture("_MainTex") == null)
                {
                    m.SetTexture("_MainTex", atlas);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                }
            }
        }
        return inst;
    }

    // ============================================================ 鎶ュ憡

    [MenuItem("Tools/GUNBOND/P2.5-Kenney/鈶?鍙墦鍗版姤鍛婏紙娲嬬孩 / 鍔ㄧ敾鍚?/ 灏哄锛?, false, 1)]
    public static void Report()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=============== P2.5 Kenney 楠岃瘉鎶ュ憡 ===============");
        sb.AppendLine("鏃堕棿锛? + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

        string[] dirs = { "cube-pets", "blaster-kit", "mini-forest", "mini-dungeon" };
        int magenta = 0, totalMat = 0;

        foreach (var d in dirs)
        {
            string abs = KenneyRoot + "/" + d;
            if (!AssetDatabase.IsValidFolder(abs)) { sb.AppendLine("\n### " + d + "  (鐩綍涓嶅瓨鍦?"); continue; }
            sb.AppendLine("\n### " + d);

            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { abs }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!p.EndsWith(".fbx")) continue;

                var clips = new List<string>();
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                {
                    var c = o as AnimationClip;
                    if (c != null && !c.name.StartsWith("__preview__")) clips.Add(c.name);
                }

                var root = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                int badHere = 0;
                string dim = "-";
                if (root != null)
                {
                    var rends = root.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in rends)
                    {
                        foreach (var m in r.sharedMaterials)
                        {
                            totalMat++;
                            string sn = (m == null || m.shader == null) ? "<NULL>" : m.shader.name;
                            if (m == null || m.shader == null || sn == "Hidden/InternalErrorShader")
                            { magenta++; badHere++; }
                        }
                    }
                    // 鍏ㄦā鍨嬪悎骞跺寘鍥寸洅锛堟瘮鍙彇绗竴涓?Renderer 鍑嗭級
                    if (rends.Length > 0)
                    {
                        var b = rends[0].bounds;
                        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                        dim = string.Format("H={0:F2} W={1:F2} D={2:F2}", b.size.y, b.size.x, b.size.z);
                    }
                }

                sb.AppendLine(string.Format("  {0,-24} clips={1,-2} {2,-26} {3}{4}",
                    Path.GetFileNameWithoutExtension(p), clips.Count, dim,
                    clips.Count > 0 ? "[" + string.Join(", ", clips.ToArray()) + "]" : "",
                    badHere > 0 ? "  <<< 娲嬬孩 x" + badHere : ""));
            }
        }

        sb.AppendLine("\n=============== 姹囨€?===============");
        sb.AppendLine("鏉愯川鎬绘暟 = " + totalMat + "   娲嬬孩/涓hader = " + magenta);
        sb.AppendLine(magenta == 0
            ? "缁撹锛氣渽 Kenney 绱犳潗鍦?Built-in RP 涓?**鏃犳磱绾?*锛屽彲鐩存帴浣跨敤"
            : "缁撹锛氿煍?瀛樺湪娲嬬孩鏉愯川锛岄渶瑕佽浆鎹?閲嶈 shader");

        Debug.Log(sb.ToString());
        System.IO.Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "kenney_report.txt"), sb.ToString(), new UTF8Encoding(false));
    }

    // ============================================================ 鍑哄浘

    static void Shot(int rw, int rh, string file, int upW, int upH)
    {
        if (tempCam == null) { Debug.LogError("[P2.5] 涓存椂鐩告満涓嶅瓨鍦紙瑕佸厛寤哄満锛?); return; }
        System.IO.Directory.CreateDirectory(OutDir);

        var rt = new RenderTexture(rw, rh, 24, RenderTextureFormat.ARGB32);
        rt.filterMode = FilterMode.Point;
        var prev = tempCam.targetTexture;
        tempCam.targetTexture = rt;
        tempCam.Render();

        var prevActive = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rw, rh, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rw, rh), 0, 0);
        tex.Apply();

        string outPath = Path.Combine(OutDir, file);
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Debug.Log("[P2.5] 鍑哄浘锛? + outPath + "  (" + rw + "x" + rh + ")");

        if (upW > 0 && upH > 0)
        {
            var big = new Texture2D(upW, upH, TextureFormat.RGB24, false);
            var px = tex.GetPixels();
            var outPx = new Color[upW * upH];
            for (int y = 0; y < upH; y++)
            {
                int sy = Mathf.Clamp(y * rh / upH, 0, rh - 1);
                for (int x = 0; x < upW; x++)
                {
                    int sx = Mathf.Clamp(x * rw / upW, 0, rw - 1);
                    outPx[y * upW + x] = px[sy * rw + sx];
                }
            }
            big.SetPixels(outPx);
            big.Apply();
            string up = Path.Combine(OutDir, Path.GetFileNameWithoutExtension(file) + "_UPSCALED_" + upW + "x" + upH + ".png");
            File.WriteAllBytes(up, big.EncodeToPNG());
            Debug.Log("[P2.5] 鍍忕礌鍖栨斁澶у浘锛? + up);
            Object.DestroyImmediate(big);
        }

        tempCam.targetTexture = prev;
        RenderTexture.active = prevActive;
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }
}
