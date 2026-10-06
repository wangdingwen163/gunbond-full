// P2.5-16 编排：掉落物 -> 环境地面 -> 场内布局 -> 分段遮挡探针
using UnityEditor;
using UnityEngine;

public static class P2_5_Run16
{
    [MenuItem("Tools/GUNBOND/P2.5-16 全部", false, 44)]
    public static void Run()
    {
        P2_5_EnvV4.Run();
        P2_5_DropV2.Run();
        P2_5_CoverV1.Run();
        P2_5_OcclusionProbe.Run();
        Debug.Log("[P2.5-16] ALL DONE");
    }
}