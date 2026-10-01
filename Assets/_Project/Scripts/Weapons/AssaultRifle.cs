using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AssaultRifle : MonoBehaviour
{
    public int dam;
    float time = 0f;
    public float timebetween = 0.15f;
    private AudioSource audioSource;
    private Light muzzleLight;
    private float eff = 0.2f;
    private LineRenderer line;
    private ParticleSystem particle;
    private Ray shootray;
    private RaycastHit shootHit;
    private int mask;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        muzzleLight = GetComponent<Light>();
        line = GetComponent<LineRenderer>();
        particle = GetComponent<ParticleSystem>();
        mask = LayerMask.GetMask("shootable");

    }
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        time = time + Time.deltaTime;
        if (!CombatUtil.CanFire())
            return;

        if (Input.GetButton("Fire1") && time >= CombatUtil.FireInterval(timebetween) && MaterialWallet.mat > 0)
            {
            shoot();
          
        }
        if (time >= CombatUtil.FireInterval(timebetween) *eff)
        {
            if (muzzleLight != null)
                muzzleLight.enabled = false;
        }




    }
    void shoot()
        {
        CombatUtil.SpendAmmo(0.1m);
        particle.Play();
        
        muzzleLight.enabled = true;
        time = 0;
        CombatUtil.PlayGunShot(audioSource);
        shootray.origin = transform.position;
        shootray.direction = transform.forward;
        Vector3 end = transform.position + transform.forward * 100;
        if (CombatUtil.Hitscan(shootray.origin, shootray.direction, 100, mask, out shootHit))
        {
            end = shootHit.point;
            CombatUtil.HurtEnemy(shootHit.collider, dam, shootHit.point);
        }
        GunMuzzle.FlashOn(this, transform.position, end);
    }
}
