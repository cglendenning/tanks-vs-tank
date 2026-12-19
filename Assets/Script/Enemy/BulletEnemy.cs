using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using TreadShred.Progression;

public class BulletEnemy : MonoBehaviour
{
    private const float SeenFor = 0.25f;
    private const float ShellClearance = 0.3f;
    private const float StraightLifetime = 4f;

    private static readonly List<BulletEnemy> ActiveEnemies = new List<BulletEnemy>();
    private static readonly float[] TripleSpreadAngles = { -TierCombat.TripleSpreadDegrees, 0f, TierCombat.TripleSpreadDegrees };
    private static readonly WaitForSeconds LookWait = new WaitForSeconds(0.2f);
    private static readonly WaitForSeconds VolleyGapWait = new WaitForSeconds(TierCombat.VolleyGap);

    private static GameObject cannonShell;
    private static GameObject arcShell;
    private static GameObject seekerShell;
    private static GameObject cachedPlayerObject;
    private static Collider cachedPlayerTrigger;

    internal Transform tower;
    internal Transform pointbullet;
    internal int volleyShot;

    public GameObject Bullet;

    private GameObject player;
    private Collider[] cachedColliders;
    private BoxCollider selfBoxCollider;
    private float lastSeen = float.NegativeInfinity;
    private bool canbullet = true;

    private void Awake()
    {
        cachedColliders = GetComponentsInChildren<Collider>();
        selfBoxCollider = GetComponent<BoxCollider>();
    }

    private void OnEnable()
    {
        if (!ActiveEnemies.Contains(this))
            ActiveEnemies.Add(this);
    }

    private void OnDisable()
    {
        ActiveEnemies.Remove(this);
    }

    void Start()
    {
        tower = transform.GetChild(0);
        pointbullet = tower.GetChild(0);
        player = GameObject.FindGameObjectWithTag("player");
        StartCoroutine(TowerDelayRotate());
    }

    IEnumerator TowerDelayRotate()
    {
        while (true)
        {
            yield return LookWait;
            LookPlayer();
        }
    }

    internal void LookPlayer()
    {
        if (player != null)
        {
            var targetPosition = new Vector3(player.transform.position.x, transform.position.y, player.transform.position.z);
            tower.LookAt(targetPosition);
        }
    }

    public void BulletPlayer()
    {
        lastSeen = Time.time;
        var box = selfBoxCollider != null ? selfBoxCollider : GetComponent<BoxCollider>();
        if (!canbullet || box == null || !box.enabled)
            return;

        var progress = TreadShredProgress.Ensure();
        var combat = TierCombat.For(progress.SelectedTier);
        if (combat.VolleyShots > 0)
        {
            canbullet = false;
            StartCoroutine(Volley(combat));
            StartCoroutine(DelayBulletPlayer(3f / progress.TierModifiers.EnemyFireRate));
            return;
        }

        if (!CompareTag("emnemyred"))
        {
            canbullet = false;
            var obj = Instantiate(Bullet, pointbullet.position, pointbullet.rotation);
            TreadShredEnemyShells.Fired(obj);
            var dir = tower.position - pointbullet.position;

            if (!CompareTag("emnemyorange") && !CompareTag("emnemyblack"))
                obj.GetComponent<Rigidbody>().linearVelocity = -dir.normalized * 15f;
            else if (CompareTag("emnemyblack"))
                obj.GetComponent<Rigidbody>().linearVelocity = -dir.normalized * 5f;

            var fireRate = progress.TierModifiers.EnemyFireRate;
            StartCoroutine(BulletPlayerLan2(1f / fireRate));
            StartCoroutine(DelayBulletPlayer(3f / fireRate));
        }
    }

    IEnumerator Volley(TierCombat combat)
    {
        for (var shot = 0; shot < combat.VolleyShots; shot++)
        {
            if (shot > 0)
                yield return VolleyGapWait;
            if (!enabled || player == null)
                yield break;
            Fire(TierCombat.VolleyWeapon(volleyShot++), combat);
        }
    }

    internal void Fire(EnemyWeapon weapon, TierCombat combat)
    {
        var speed = 15f * combat.ShellSpeed;
        var aim = Aim(combat, speed);
        switch (weapon)
        {
            case EnemyWeapon.TripleShot:
                for (var i = 0; i < TripleSpreadAngles.Length; i++)
                    Launch(Shell(ref cannonShell, "BulletEmnemy"), Quaternion.AngleAxis(TripleSpreadAngles[i], Vector3.up) * aim * speed, straight: true);
                break;
            case EnemyWeapon.ArcShot:
                Lob(Shell(ref arcShell, "BulletRed"), combat);
                break;
            case EnemyWeapon.Seeker when OnNavMesh():
                var seeker = Launch(Shell(ref seekerShell, "BulletFindPlayer"), aim * 5f * combat.ShellSpeed);
                var agent = seeker != null ? seeker.GetComponent<UnityEngine.AI.NavMeshAgent>() : null;
                if (agent != null)
                    agent.speed *= combat.ShellSpeed;
                break;
            default:
                Launch(Shell(ref cannonShell, "BulletEmnemy"), aim * speed, straight: true);
                break;
        }
    }

    Vector3 Barrel => (pointbullet.position - tower.position).normalized;

    Vector3 Aim(TierCombat combat, float speed)
    {
        var from = pointbullet.position;
        var hitBox = HitBox();
        var target = hitBox.center;
        if (combat.LeadsShots && PlayerMoverment.instance != null)
        {
            var velocity = PlayerMoverment.instance.Velocity;
            var ahead = TierCombat.Lead(from.x, from.z, target.x, target.z, velocity.x, velocity.z, speed);
            target = new Vector3(ahead.x, target.y, ahead.z);
        }
        var line = target - from;
        return line.sqrMagnitude < 0.0001f ? Barrel : line.normalized;
    }

    Bounds HitBox()
    {
        if (cachedPlayerObject != player || cachedPlayerTrigger == null)
        {
            cachedPlayerObject = player;
            cachedPlayerTrigger = null;
            if (player != null)
            {
                foreach (var collider in player.GetComponentsInChildren<Collider>())
                {
                    if (collider.isTrigger && collider.enabled)
                    {
                        cachedPlayerTrigger = collider;
                        break;
                    }
                }
            }
        }
        if (cachedPlayerTrigger != null && cachedPlayerTrigger.enabled)
            return cachedPlayerTrigger.bounds;
        return new Bounds(player.transform.position + Vector3.up * 0.9f, new Vector3(1.5f, 1.8f, 1.5f));
    }

    void Lob(GameObject prefab, TierCombat combat)
    {
        if (player == null)
            return;
        var target = player.transform.position;
        if (combat.LeadsShots && PlayerMoverment.instance != null)
            target += PlayerMoverment.instance.Velocity * 1.1f;
        var from = pointbullet.position;
        var flat = new Vector3(target.x - from.x, 0f, target.z - from.z);
        var time = Mathf.Clamp(flat.magnitude / (12f * combat.ShellSpeed), 0.8f, 1.6f);
        var velocity = flat / time + Vector3.up * ((target.y - from.y) / time + 0.5f * -Physics.gravity.y * time);
        var shell = Launch(prefab, velocity);
        if (shell == null)
            return;
        var body = shell.GetComponent<Rigidbody>();
        if (body != null)
            body.useGravity = true;
        Destroy(shell, 4f);
    }

    GameObject Launch(GameObject prefab, Vector3 velocity, bool straight = false)
    {
        if (prefab == null)
            return null;
        var rotation = Quaternion.FromToRotation(Barrel, velocity.normalized) * pointbullet.rotation;
        var shell = Instantiate(prefab, pointbullet.position, rotation);
        TreadShredEnemyShells.Fired(shell);
        var body = shell.GetComponent<Rigidbody>();
        if (body != null)
        {
            if (straight)
                body.constraints &= ~RigidbodyConstraints.FreezePositionY;
            body.linearVelocity = velocity;
        }
        if (straight)
        {
            var shellCollider = shell.GetComponent<Collider>();
            if (shellCollider != null)
            {
                for (var i = 0; i < ActiveEnemies.Count; i++)
                {
                    var enemy = ActiveEnemies[i];
                    if (enemy == null || enemy.cachedColliders == null)
                        continue;
                    for (var c = 0; c < enemy.cachedColliders.Length; c++)
                    {
                        var enemyCollider = enemy.cachedColliders[c];
                        if (enemyCollider != null)
                            Physics.IgnoreCollision(shellCollider, enemyCollider);
                    }
                }
            }
            var drop = pointbullet.position.y - HitBox().min.y - ShellClearance;
            Destroy(shell, velocity.y < -0.01f ? Mathf.Min(drop / -velocity.y, StraightLifetime) : StraightLifetime);
        }
        return shell;
    }

    bool OnNavMesh() => UnityEngine.AI.NavMesh.SamplePosition(pointbullet.position, out _, 2f, UnityEngine.AI.NavMesh.AllAreas);

    static GameObject Shell(ref GameObject cached, string name)
    {
        if (cached == null)
        {
            cached = Resources.Load<GameObject>("EnemyShells/" + name);
            if (cached == null)
                Debug.LogError("[Volley] Resources/EnemyShells/" + name + " is missing; that shot is skipped");
        }
        return cached;
    }

    IEnumerator DelayBulletPlayer(float delay)
    {
        yield return new WaitForSeconds(delay);
        canbullet = true;
        if (Time.time - lastSeen <= SeenFor)
            BulletPlayer();
    }

    IEnumerator BulletPlayerLan2(float delay)
    {
        yield return new WaitForSeconds(delay);
        var obj = Instantiate(Bullet, pointbullet.position, pointbullet.rotation);
        TreadShredEnemyShells.Fired(obj);

        var dir = tower.position - pointbullet.position;
        if (CompareTag("emnemyblack"))
            obj.GetComponent<Rigidbody>().linearVelocity = -dir.normalized * 5f;
        else if (!CompareTag("emnemyorange"))
            obj.GetComponent<Rigidbody>().linearVelocity = -dir.normalized * 15f;
    }
}
