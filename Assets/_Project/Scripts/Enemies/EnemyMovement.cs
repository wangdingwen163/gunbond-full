using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class EnemyMovement : MonoBehaviour
{
    private GameObject player;
    private NavMeshAgent nav;
    private EnemyHealth enemyHealth;
    private PlayerHealth myph;
    private float baseSpeed;
    private float cloneUnfrozenSpeed;
    private bool capturedCloneSpeed;

    private void Awake()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        nav = GetComponent<NavMeshAgent>();
        enemyHealth = GetComponent<EnemyHealth>();
        if (player != null)
            myph = player.GetComponent<PlayerHealth>();
        if (nav != null)
            baseSpeed = nav.speed;
    }

    void Update()
    {
        if (myph == null || enemyHealth == null || nav == null)
            return;

        if (enemyHealth.isdead == false && !myph.ispd)
        {
            nav.speed = CurrentSpeed();
            nav.SetDestination(player.transform.position);
        }
        else
            nav.enabled = false;
    }

    float CurrentSpeed()
    {
        float speed;
        if (!enemyHealth.isClone)
        {
            speed = baseSpeed * BuffRuntime.Get(enemyHealth.kind).speedMul;
        }
        else
        {
            if (!capturedCloneSpeed)
            {
                cloneUnfrozenSpeed = nav.speed;
                float freeze = BuffRuntime.Player.freezeSlow;
                if (enemyHealth.frozen && freeze > 0.001f && freeze < 0.999f)
                    cloneUnfrozenSpeed /= (1f - freeze);
                capturedCloneSpeed = true;
            }
            speed = cloneUnfrozenSpeed;
        }

        if (enemyHealth.frozen)
        {
            // 【P2-C1】武器触发的冻结（frostSlowOverride）与全局强化取较强的那个
            float slow = Mathf.Max(BuffRuntime.Player.freezeSlow, enemyHealth.frostSlowOverride);
            speed *= Mathf.Max(0.2f, 1f - slow);
        }

        return speed;
    }
}
