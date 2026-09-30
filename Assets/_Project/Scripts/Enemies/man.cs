using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class man : MonoBehaviour
{
    public GameObject enemy;
    private float creat = 0;
    public GameObject point;
    public float spawnInterval = 2f;
    private EnemyKind kind;
    // Update is called once per frame
    private void Start()
    {
        kind = BuffRuntime.DetectKind(enemy);
        spawm();
    }
    void Update()
    {
        creat += Time.deltaTime;
        float interval = spawnInterval / Mathf.Max(0.2f, BuffRuntime.Get(kind).spawnMul);
        if (creat >= interval)
            spawm();
    }

    private void spawm()
    {
        creat = 0;
        Instantiate(enemy,point.transform.position,point.transform.rotation);
    }
}
