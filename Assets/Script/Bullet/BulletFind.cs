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
    bool isFindEnemy;
    float nextRepathTime;

    public GameObject PrefabExplosionBullet;
    public GameObject PrefabExplosionTank;

    void Awake()
    {
        agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
    }

    void Start()
    {
        InitTargetAndRole();
    }

    internal void ResetForPool()
    {
        Target = null;
        timmecount = 0f;
        notagent = true;
        iscatched = false;
        completed = true;
        nextRepathTime = 0f;
        InitTargetAndRole();
    }

    private void InitTargetAndRole()
    {
        isFindEnemy = CompareTag("findemnemy");
        if (CompareTag("findplayer"))
            Target = PlayerMoverment.instance != null ? PlayerMoverment.instance.gameObject : GameObject.FindWithTag("player");
    }

    void Update()
    {
        timmecount += Time.deltaTime;
        if (timmecount > timedelay)
        {
            notagent = false;
            ProjectileImpact.Burst(gameObject);
            return;
        }

        if (Target != null && notagent)
        {
            iscatched = true;
            if (Time.time >= nextRepathTime)
            {
                nextRepathTime = Time.time + RepathInterval;
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                    agent.SetDestination(Target.transform.position);
            }
        }
        else if (isFindEnemy && Target == null && iscatched)
        {
            ProjectileImpact.Burst(gameObject);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (CompareTag("findplayer"))
        {
            if (other.CompareTag("thanh"))
            {
                ProjectileImpact.Burst(gameObject);
            }
            else if (other.CompareTag("player"))
            {
                PlayerMoverment.instance.DeadPlayer(1);
                ProjectileImpact.Burst(gameObject);
            }
            return;
        }

        if (!CompareTag("findemnemy"))
            return;

        if (other.CompareTag("thanh"))
        {
            ProjectileImpact.Burst(gameObject);
            return;
        }

        if (ProjectileImpact.TryDamageEnemy(gameObject, other))
            return;

        if (!other.CompareTag("targetMask"))
            return;

        if (TreadShredTargetHealth.Survives(other.gameObject))
        {
            ProjectileImpact.Burst(gameObject);
            return;
        }

        if (completed && ManagerScore.instance.ClaimKill(other.gameObject))
        {
            completed = false;
            ManagerScore.instance.CurDieEmnemy += 1;
            TreadShredImpact.Kill(other.transform.position, other.gameObject, PrefabExplosionTank);
            ProjectileImpact.CompleteKill(gameObject, other.gameObject);
        }
    }
}
