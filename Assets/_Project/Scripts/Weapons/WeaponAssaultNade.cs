using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WeaponAssaultNade : MonoBehaviour
{
    float time = 0f;
    public float timebetween = 0.15f;
    private AudioSource audioSource;
    private Light muzzleLight;
    private float eff = 0.2f;
    private LineRenderer line;
    private ParticleSystem muzzlePS;  // 枪口粒子
    private Ray shootray;
    private RaycastHit shootHit;
    private int mask;

    [Header("Explosion Settings")]
    public float explosionRadius = 3f;
    public float explosionDamage = 30f;
    public float explosionYOffset = 0.5f; // ⭐ 爆炸高度偏移
    public ParticleSystem ExplosionFX;     // 爆炸特效预制体
    public AudioClip ExplosionSound;       // 爆炸音效

    [Header("Destroy Settings")]
    public float explosionDestroyTime = 0f; // ⭐ 可设定销毁时间（0 或以下=自动计算）

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        muzzleLight = GetComponent<Light>();
        line = GetComponent<LineRenderer>();
        muzzlePS = GetComponent<ParticleSystem>();

        mask = LayerMask.GetMask("shootable");
    }

    void Update()
    {
        time += Time.deltaTime;

        if (!CombatUtil.CanFire())
            return;

        if (Input.GetButton("Fire1") && time >= CombatUtil.FireInterval(timebetween) && MaterialWallet.mat > 0)
        {
            Shoot();
        }

        if (time >= CombatUtil.FireInterval(timebetween) * eff)
        {
            muzzleLight.enabled = false;
            line.enabled = false;
        }
    }

    void Shoot()
    {
        CombatUtil.SpendAmmo(0.6m);
        if (muzzlePS != null)
            muzzlePS.Play();
        if (muzzleLight != null)
            muzzleLight.enabled = true;
        CombatUtil.PlayGunShot(audioSource);

        time = 0;
        Vector3 origin = transform.position;
        Vector3 end = origin + transform.forward * 100f;
        shootray.origin = origin;
        shootray.direction = transform.forward;

        if (CombatUtil.Hitscan(shootray.origin, shootray.direction, 100, mask, out shootHit))
        {
            end = shootHit.point;

            // ======= ⭐ 范围伤害 ⭐ =======
            CombatUtil.HurtEnemiesInSphere(shootHit.point, explosionRadius, (int)explosionDamage, mask);

            // ======= ⭐ 爆炸特效（可设置销毁时间） ⭐ =======
            if (ExplosionFX != null)
            {
                Vector3 explosionPos = shootHit.point + Vector3.up * explosionYOffset;

                ParticleSystem exp = Instantiate(ExplosionFX, explosionPos, Quaternion.identity);
                exp.Play();

                // ⭐ 若 explosionDestroyTime > 0 使用自定义时间
                float destroyTime = explosionDestroyTime;

                // ⭐ 否则自动计算粒子系统持续时间
                if (destroyTime <= 0f)
                {
                    destroyTime = exp.main.duration + exp.main.startLifetime.constantMax;
                }

                Destroy(exp.gameObject, destroyTime);
            }

            // ======= ⭐ 爆炸声音 ⭐ =======
            if (ExplosionSound != null)
            {
                Vector3 soundPos = shootHit.point + Vector3.up * explosionYOffset;
                AudioSource.PlayClipAtPoint(ExplosionSound, soundPos, 1f);
            }
        }

        GunMuzzle.FlashOn(this, origin, end);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(shootHit.point, explosionRadius);
    }
}
