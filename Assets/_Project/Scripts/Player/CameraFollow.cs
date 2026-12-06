using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

[DefaultExecutionOrder(100)]
public class CameraFollow : MonoBehaviour
{
    private GameObject player;
    private Vector3 offset;
    public float smoothing = 5f;
    // Start is called before the first frame update
    private void Awake()
    {
        player = GameObject.FindGameObjectWithTag("Player");
    }
    private void Start()
    {
        
        offset = transform.position - player.transform.position;
    }

    /// <summary>【S3·#2 · 2026-11-27】立刻贴到目标位置。
    ///   开局/传送时调用：否则相机会从「封面那一帧的位置」用 Lerp 滑过来，
    ///   玩家点「开始」的瞬间看到的就是一下明显的横向滑动/抖动。</summary>
    public void SnapToTarget()
    {
        if (player == null) return;
        transform.position = offset + player.transform.position;
    }

    // Update is called once per frame
    private void Update()
    {
        if (player == null) return;

        // 【S3·#2】两处加固：
        //   ① dt 上限 1/30 —— 开局那一下会有 35ms 的卡顿帧（实测 maxDt=0.035s），
        //      旧写法 smoothing*dt 会把插值系数推到 0.175，镜头一下窜一小段；
        //   ② 指数平滑 1-e^(-k*dt) —— 帧率无关，卡顿帧也不会过冲。
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        float t = 1f - Mathf.Exp(-smoothing * dt);
        transform.position = Vector3.Lerp(transform.position, offset + player.transform.position, t);
    }
}
