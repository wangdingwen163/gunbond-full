using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GrenadeLauncher : MonoBehaviour
{
    float time = 0f;
    public float timebetween = 0.15f;

    private AudioSource audioSource;
    private Light muzzleLight;
    private LineRenderer line;
    private ParticleSystem muzzlePS;
    private Ray shootray;
    private RaycastHit shootHit;
    private int mask;

    // ----------------------------
    // Light 自动消失设置
    // ----------------------------
    [Header("Light Settings")]
    public float lightDuration = 0.1f;
    private float lightTimer = 0f;

    // ----------------------------
    // 激光自动消失设置
    // ----------------------------
    [Header("Laser Settings")]
    public float laserDuration = 0.1f;
    private float laserTimer = 0f;

    // ----------------------------
    // Explosion Settings
    // ----------------------------
    [Header("Explosion Settings")]
    public float explosionRadius = 3f;
    public float explosionDamage = 30f;
    public float explosionYOffset = 0.5f;
    public ParticleSystem ExplosionFX;
    public AudioClip ExplosionSound;

    [Header("Destroy Settings")]
    public float explosionDestroyTime = 0f;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        muzzleLight = GetComponent<Light>();
        line = GetComponent<LineRenderer>();
        muzzlePS = GetComponent<ParticleSystem>();

        mask = LayerMask.GetMask("shootable");

        // 初始关闭激光
        line.enabled = false;
        muzzleLight.enabled = false;
    }

    void Update()
    {
        time += Time.deltaTime;

        // ----------------------------
        // 自动关闭 LIGHT
        // ----------------------------
        if (muzzleLight.enabled)
        {
            lightTimer += Time.deltaTime;
            if (lightTimer >= lightDuration)
                muzzleLight.enabled = false;
        }

        // ----------------------------
        // 自动关闭 激光线
        // ----------------------------
        if (line.enabled)
        {
            laserTimer += Time.deltaTime;
            if (laserTimer >= laserDuration)
                line.enabled = false;
        }

        // 触发射击
        if (!CombatUtil.CanFire())
            return;

        if (Input.GetButton("Fire1") && time >= CombatUtil.FireInterval(timebetween) && MaterialWallet.mat > 0)
            Shoot();
    }

    void Shoot()
    {
        CombatUtil.SpendAmmo(0.8m);    // 材料消耗
        time = 0;

        if (muzzlePS != null)
            muzzlePS.Play();
        CombatUtil.PlayGunShot(audioSource);

        // ----------------------------
        // Light 开启
        // ----------------------------
        muzzleLight.enabled = true;
        lightTimer = 0f;

        // ----------------------------
        // 激光开启
        // ----------------------------
        Vector3 origin = transform.position;
        Vector3 end = origin + transform.forward * 100f;
        shootray.origin = origin;
        shootray.direction = transform.forward;

        if (CombatUtil.Hitscan(shootray.origin, shootray.direction, 100, mask, out shootHit))
        {
            end = shootHit.point;

            CombatUtil.HurtEnemiesInSphere(shootHit.point, explosionRadius, (int)explosionDamage, mask);

            if (ExplosionFX != null)
            {
                Vector3 explosionPos = shootHit.point + Vector3.up * explosionYOffset;

                ParticleSystem exp = Instantiate(ExplosionFX, explosionPos, Quaternion.identity);
                exp.Play();

                float destroyTime = explosionDestroyTime;
                if (destroyTime <= 0f)
                    destroyTime = exp.main.duration + exp.main.startLifetime.constantMax;

                Destroy(exp.gameObject, destroyTime);
            }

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
