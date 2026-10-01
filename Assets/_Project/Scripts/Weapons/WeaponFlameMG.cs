using UnityEngine;

public class WeaponFlameMG : MonoBehaviour
{
    public float timebetween = 0.2f;
    public float damage = 7f;
    public decimal ammoCost = 0.2m;
    public float burnDps = 3f;

    float time;
    int mask;
    AudioSource audioSource;
    Light muzzleLight;
    ParticleSystem muzzle;
    LineRenderer line;
    float lightTimer;

    void Awake()
    {
        mask = LayerMask.GetMask("shootable");
        audioSource = GetComponent<AudioSource>();
        muzzleLight = GetComponent<Light>();
        muzzle = GetComponent<ParticleSystem>();
        line = GetComponent<LineRenderer>();
        if (line != null)
            line.enabled = false;
        if (muzzleLight != null)
            muzzleLight.enabled = false;
    }

    void Update()
    {
        time += Time.deltaTime;
        if (muzzleLight != null && muzzleLight.enabled)
        {
            lightTimer += Time.deltaTime;
            if (lightTimer > 0.08f)
                muzzleLight.enabled = false;
        }

        if (line != null && line.enabled && time > 0.06f)
            line.enabled = false;

        if (!CombatUtil.CanFire())
            return;

        if (Input.GetButton("Fire1") && time >= CombatUtil.FireInterval(timebetween) && MaterialWallet.mat > 0)
            Shoot();
    }

    void Shoot()
    {
        time = 0f;
        CombatUtil.SpendAmmo(ammoCost);
        if (muzzle != null)
            muzzle.Play();
        CombatUtil.PlayGunShot(audioSource);
        if (muzzleLight != null)
        {
            muzzleLight.enabled = true;
            lightTimer = 0f;
        }

        Vector3 origin = transform.position;
        Vector3 dir = transform.forward;
        Vector3 end = origin + dir * 100f;

        if (CombatUtil.Hitscan(origin, dir, 100f, mask, out RaycastHit hit))
        {
            end = hit.point;
            CombatUtil.HurtEnemy(hit.collider, damage, hit.point);
            EnemyHealth enemy = hit.collider.GetComponent<EnemyHealth>() ?? hit.collider.GetComponentInParent<EnemyHealth>();
            EnemyBurn.Apply(enemy, burnDps, false);
        }

        GunMuzzle.FlashOn(this, origin, end);
    }
}
