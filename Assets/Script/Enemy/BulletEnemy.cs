using System.Collections.Generic;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BulletEnemy : MonoBehaviour
{
    private const float SeenFor = 0.25f;
    private const float ShellClearance = 0.3f;
    private const float StraightLifetime = 4f;
    private const float LookInterval = 0.2f;

    private static readonly List<BulletEnemy> ActiveEnemies = new List<BulletEnemy>();
    private static readonly float[] TripleSpreadAngles = { -TierCombat.TripleSpreadDegrees, 0f, TierCombat.TripleSpreadDegrees };

    private static GameObject cannonShell;
    private static GameObject arcShell;
    private static GameObject seekerShell;
    private static GameObject cachedPlayerObject;
    private static Collider cachedPlayerTrigger;
    private static bool playerTriggerResolved;
    private static bool sceneHookRegistered;

    internal Transform tower;
    internal Transform pointbullet;
    internal int volleyShot;

    public GameObject Bullet;

    private GameObject player;
    private Collider[] cachedColliders;
    private BoxCollider selfBoxCollider;
    private float lastSeen = float.NegativeInfinity;
    private bool canbullet = true;
    private float nextLookTime;
    private bool reloadPending;
    private float reloadAt;
    private bool followUpPending;
    private float followUpAt;
    private int volleyRemaining;
    private float nextVolleyAt;
    private TierCombat activeVolleyCombat;

    internal static void ClearCachedPlayer(GameObject destroyedPlayer)
    {
        if (destroyedPlayer == null || cachedPlayerObject == destroyedPlayer)
        {
            cachedPlayerObject = null;
            cachedPlayerTrigger = null;
            playerTriggerResolved = false;
        }
    }

    private static void EnsureSceneHook()
    {
        if (sceneHookRegistered)
            return;
        sceneHookRegistered = true;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private static void OnSceneUnloaded(Scene _)
    {
        cachedPlayerObject = null;
        cachedPlayerTrigger = null;
        playerTriggerResolved = false;
    }

    private void Awake()
    {
        EnsureSceneHook();
        cachedColliders = GetComponentsInChildren<Collider>();
        selfBoxCollider = GetComponent<BoxCollider>();
    }

    private void OnEnable()
    {
        EnsureSceneHook();
        if (!ActiveEnemies.Contains(this))
            ActiveEnemies.Add(this);
    }

    private void OnDisable()
    {
        ActiveEnemies.Remove(this);
        volleyRemaining = 0;
        followUpPending = false;
        reloadPending = false;
        canbullet = true;
        if (ActiveEnemies.Count == 0 && cachedPlayerObject == null)
        {
            cachedPlayerTrigger = null;
            playerTriggerResolved = false;
        }
    }

    void Start()
    {
        tower = transform.GetChild(0);
        selfBoxCollider = GetComponent<BoxCollider>();
        pointbullet = tower.GetChild(0);
        if (cachedPlayerObject == null)
            cachedPlayerObject = PlayerMoverment.instance != null
                ? PlayerMoverment.instance.gameObject
                : GameObject.FindGameObjectWithTag("player");
        player = cachedPlayerObject;
        nextLookTime = Time.time + LookInterval;
    }

    private void Update()
    {
        var now = Time.time;
        if (now >= nextLookTime)
        {
            nextLookTime = now + LookInterval;
            LookPlayer();
        }

        if (volleyRemaining > 0 && now >= nextVolleyAt)
        {
            if (player == null)
            {
                volleyRemaining = 0;
            }
            else
            {
                Fire(TierCombat.VolleyWeapon(volleyShot++), activeVolleyCombat);
                volleyRemaining--;
                nextVolleyAt += TierCombat.VolleyGap;
            }
        }

        if (followUpPending && now >= followUpAt)
        {
            followUpPending = false;
            FireOwnShell();
        }

        if (reloadPending && now >= reloadAt)
        {
            reloadPending = false;
            canbullet = true;
            if (now - lastSeen <= SeenFor)
                BulletPlayer();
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
            reloadPending = true;
            reloadAt = Time.time + 3f / progress.TierModifiers.EnemyFireRate;
            if (enabled && player != null)
            {
                Fire(TierCombat.VolleyWeapon(volleyShot++), combat);
                volleyRemaining = combat.VolleyShots - 1;
                activeVolleyCombat = combat;
                nextVolleyAt = Time.time + TierCombat.VolleyGap;
            }
            return;
        }

        if (!CompareTag("emnemyred"))
        {
            canbullet = false;
            FireOwnShell();
            var fireRate = progress.TierModifiers.EnemyFireRate;
            followUpPending = true;
            followUpAt = Time.time + 1f / fireRate;
            reloadPending = true;
            reloadAt = Time.time + 3f / fireRate;
        }
    }

    private void FireOwnShell()
    {
        if (Bullet == null)
            return;
        var pooled = ProjectileImpact.AcquireShell(Bullet, pointbullet.position, pointbullet.rotation);
        var obj = pooled.gameObject;
        TreadShredEnemyShells.Fired(obj);
        var body = pooled.Body;
        if (body != null)
        {
            var dir = tower.position - pointbullet.position;
            if (CompareTag("emnemyblack"))
                body.linearVelocity = -dir.normalized * 5f;
            else if (!CompareTag("emnemyorange"))
                body.linearVelocity = -dir.normalized * 15f;
        }
        pooled.NotifyLaunched();
    }

    internal void Fire(EnemyWeapon weapon, TierCombat combat)
    {
        var speed = 15f * combat.ShellSpeed;
        var hitBox = HitBox();
        var aim = Aim(combat, speed, hitBox);
        switch (weapon)
        {
            case EnemyWeapon.TripleShot:
                var triplePrefab = Shell(ref cannonShell, "BulletEmnemy");
                for (var i = 0; i < TripleSpreadAngles.Length; i++)
                    Launch(triplePrefab, Quaternion.AngleAxis(TripleSpreadAngles[i], Vector3.up) * aim * speed, true, hitBox.min.y, out _);
                break;
            case EnemyWeapon.ArcShot:
                Lob(Shell(ref arcShell, "BulletRed"), combat);
                break;
            case EnemyWeapon.Seeker when OnNavMesh():
                Launch(Shell(ref seekerShell, "BulletFindPlayer"), aim * 5f * combat.ShellSpeed, false, hitBox.min.y, out var seekerPool);
                if (seekerPool != null && seekerPool.NavAgent != null)
                    seekerPool.NavAgent.speed = seekerPool.DefaultAgentSpeed * combat.ShellSpeed;
                break;
            default:
                Launch(Shell(ref cannonShell, "BulletEmnemy"), aim * speed, true, hitBox.min.y, out _);
                break;
        }
    }

    Vector3 Barrel => (pointbullet.position - tower.position).normalized;

    Vector3 Aim(TierCombat combat, float speed, Bounds hitBox)
    {
        var from = pointbullet.position;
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
        if (cachedPlayerObject == null)
        {
            cachedPlayerTrigger = null;
            playerTriggerResolved = false;
        }
        if (cachedPlayerObject != player || !playerTriggerResolved)
        {
            cachedPlayerObject = player;
            cachedPlayerTrigger = null;
            playerTriggerResolved = true;
            if (player != null)
            {
                var colliders = player.GetComponentsInChildren<Collider>();
                for (var i = 0; i < colliders.Length; i++)
                {
                    var collider = colliders[i];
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
        var shell = Launch(prefab, velocity, false, 0f, out var pooled);
        if (shell == null)
            return;
        if (pooled.Body != null)
            pooled.Body.useGravity = true;
        pooled.SetLifetime(4f);
    }

    GameObject Launch(GameObject prefab, Vector3 velocity, bool straight, float hitBoxMinY, out ProjectileImpact.PooledShell pooled)
    {
        pooled = null;
        if (prefab == null)
            return null;
        var rotation = Quaternion.FromToRotation(Barrel, velocity.normalized) * pointbullet.rotation;
        pooled = ProjectileImpact.AcquireShell(prefab, pointbullet.position, rotation);
        var shell = pooled.gameObject;
        TreadShredEnemyShells.Fired(shell);
        var body = pooled.Body;
        if (body != null)
        {
            if (straight)
                body.constraints &= ~RigidbodyConstraints.FreezePositionY;
            body.linearVelocity = velocity;
        }
        pooled.NotifyLaunched();
        if (straight)
        {
            var shellCollider = pooled.ShellCollider;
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
            var drop = pointbullet.position.y - hitBoxMinY - ShellClearance;
            pooled.SetLifetime(velocity.y < -0.01f ? Mathf.Min(drop / -velocity.y, StraightLifetime) : StraightLifetime);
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
}
