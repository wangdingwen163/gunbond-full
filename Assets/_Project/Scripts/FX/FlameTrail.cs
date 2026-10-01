using System.Collections.Generic;
using UnityEngine;

public class FlameTrail : MonoBehaviour
{
    Vector3 a;
    Vector3 b;
    float life;
    float dps;
    float tick;
    int mask;
    int pierceCount = 3;
    LineRenderer line;

    public static void Spawn(Vector3 from, Vector3 to, float duration, float burnDps, int pierce = 3)
    {
        var go = new GameObject("FlameTrail");
        var trail = go.AddComponent<FlameTrail>();
        trail.Init(from, to, duration, burnDps, pierce);
    }

    void Init(Vector3 from, Vector3 to, float duration, float burnDps, int pierce)
    {
        a = from;
        b = to;
        life = duration;
        dps = burnDps;
        pierceCount = Mathf.Max(1, pierce);
        mask = LayerMask.GetMask("shootable");

        line = gameObject.AddComponent<LineRenderer>();
        line.positionCount = 2;
        line.SetPosition(0, a);
        line.SetPosition(1, b);
        line.startWidth = 0.55f;
        line.endWidth = 0.7f;
        line.numCapVertices = 4;
        var shader = Shader.Find("Unlit/Color");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            var mat = new Material(shader);
            mat.color = new Color(1f, 0.35f, 0.08f, 1f);
            line.material = mat;
            line.startColor = new Color(1f, 0.55f, 0.15f, 0.95f);
            line.endColor = new Color(1f, 0.2f, 0.05f, 0.7f);
        }

        int sparks = 8;
        Vector3 delta = b - a;
        for (int i = 0; i <= sparks; i++)
        {
            float t = i / (float)sparks;
            var psGo = new GameObject("TrailFire");
            psGo.transform.SetParent(transform, false);
            psGo.transform.position = a + delta * t;
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.4f;
            main.startSpeed = 1.2f;
            main.startSize = 0.45f;
            main.startColor = new Color(1f, 0.5f, 0.12f, 1f);
            main.maxParticles = 24;
            var emission = ps.emission;
            emission.rateOverTime = 14f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
            FlameFx.Tint(ps, new Color(1f, 0.4f, 0.08f, 0.85f));
            ps.Play();
        }
    }

    void Update()
    {
        life -= Time.deltaTime;
        tick += Time.deltaTime;
        if (tick >= 0.2f)
        {
            tick = 0f;
            Pulse();
        }

        if (line != null)
        {
            Color c = line.startColor;
            c.a = Mathf.Clamp01(life / 0.4f) * 0.9f;
            line.startColor = c;
        }

        if (life <= 0f)
            Destroy(gameObject);
    }

    void Pulse()
    {
        Vector3 delta = b - a;
        float dist = delta.magnitude;
        if (dist < 0.1f)
            return;

        Vector3 dir = delta / dist;
        RaycastHit[] hits = Physics.SphereCastAll(a, CombatUtil.ScaleRadius(0.7f), dir, dist, mask);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));

        var seen = new HashSet<EnemyHealth>();
        int n = 0;
        for (int i = 0; i < hits.Length; i++)
        {
            EnemyHealth enemy = hits[i].collider.GetComponent<EnemyHealth>() ?? hits[i].collider.GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.isdead || !seen.Add(enemy))
                continue;
            EnemyBurn.Apply(enemy, dps, false, 1.25f);
            n++;
            if (n >= pierceCount)
                break;
        }
    }
}
