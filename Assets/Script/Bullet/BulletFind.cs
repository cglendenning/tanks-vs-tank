using UnityEngine;

public class BulletFind : MonoBehaviour
{
    public GameObject Target;
    UnityEngine.AI.NavMeshAgent agent;

    private const float RepathInterval = 0.2f;

    float timedelay = 6f;
    public float timmecount;
    bool notagent = true;
    bool iscatched;
    bool completed = true;
    float nextRepathTime;

    public GameObject PrefabExplosionBullet;
    public GameObject PrefabExplosionTank;

    void Start()
    {
        if (CompareTag("findplayer"))
            Target = GameObject.FindWithTag("player");

        agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
    }

    void Update()
    {
        timmecount += Time.deltaTime;
        if (timmecount > timedelay)
        {
            notagent = false;
            ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
            return;
        }

        if (Target != null && notagent)
        {
            iscatched = true;
            if (Time.time >= nextRepathTime)
            {
                nextRepathTime = Time.time + RepathInterval;
                agent.SetDestination(Target.transform.position);
            }
        }
        else if (CompareTag("findemnemy") && Target == null && iscatched)
        {
            ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (CompareTag("findplayer"))
        {
            if (other.CompareTag("thanh"))
            {
                ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
            }
            else if (other.CompareTag("player"))
            {
                PlayerMoverment.instance.DeadPlayer(1);
                ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
            }
            return;
        }

        if (!CompareTag("findemnemy"))
            return;

        if (other.CompareTag("thanh"))
        {
            ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
            return;
        }

        if (ProjectileImpact.TryDamageEnemy(gameObject, other, PrefabExplosionBullet))
            return;

        if (!other.CompareTag("targetMask"))
            return;

        // D-046-AC-06: on Veteran and Elite a target takes the tier's health; a hit it survives only bursts the shell.
        if (TreadShredTargetHealth.Survives(other.gameObject))
        {
            ProjectileImpact.Burst(gameObject, PrefabExplosionBullet);
            return;
        }

        // D-032-AC-01: completed stops this round counting twice; ClaimKill stops two rounds counting one enemy.
        if (completed && ManagerScore.instance.ClaimKill(other.gameObject))
        {
            completed = false;
            ManagerScore.instance.CurDieEmnemy += 1;
            TreadShredImpact.Kill(other.transform.position, other.gameObject, PrefabExplosionTank);
            ProjectileImpact.CompleteKill(gameObject, other.gameObject, PrefabExplosionTank, PrefabExplosionBullet);
        }
    }
}
