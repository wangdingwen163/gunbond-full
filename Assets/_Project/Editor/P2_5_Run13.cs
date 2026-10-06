// P2.5-13 wrapper：先改环境再跑遮挡探针（同一次 Unity 会话）
public static class P2_5_Run13
{
    public static void Run()
    {
        P2_5_EnvBarrier.Run();
        P2_5_OcclusionProbe.Run();
    }
}