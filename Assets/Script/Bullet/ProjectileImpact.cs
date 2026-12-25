using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class ProjectileImpact
{
    private const int MaxPooledEffectsPerPrefab = 24;
    private const int MaxPooledShellsPerPrefab = 32;

    private static readonly Dictionary<GameObject, Stack<PooledExplosionEffect>> EffectPools =
        new Dictionary<GameObject, Stack<PooledExplosionEffect>>();
    private static readonly Dictionary<GameObject, Stack<PooledShell>> ShellPools =
        new Dictionary<GameObject, Stack<PooledShell>>();
    private static readonly Dictionary<GameObject, PooledShell> ShellLookup =
        new Dictionary<GameObject, PooledShell>();
    private static readonly Dictionary<GameObject, PooledTripleChild> TripleChildLookup =
        new Dictionary<GameObject, PooledTripleChild>();
    private static readonly Dictionary<Collider, EnemyRed> EnemyCache = new Dictionary<Collider, EnemyRed>();
    private static bool sceneHookRegistered;

    public static GameObject SpawnEffect(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null,
        float scaleMultiplier = 1f)
    {
        if (prefab == null)
            return null;

        EnsureSceneHook();
        if (EffectPools.TryGetValue(prefab, out var pool))
        {
            while (pool.Count > 0)
            {
                var pooled = pool.Pop();
                if (pooled == null)
                    continue;
                var t = pooled.transform;
                t.SetParent(null, false);
                t.SetPositionAndRotation(position, rotation);
                t.localScale = pooled.DefaultScale * scaleMultiplier;
                if (parent != null)
                    t.SetParent(parent, true);
                pooled.gameObject.SetActive(true);
                pooled.Replay();
                return pooled.gameObject;
            }
        }

        var instance = Object.Instantiate(prefab, position, rotation);
        var defaultScale = prefab.transform.localScale;
        if (scaleMultiplier != 1f)
            instance.transform.localScale = defaultScale * scaleMultiplier;
        if (parent != null)
            instance.transform.SetParent(parent, true);

        var legacyDestroy = instance.GetComponent<DestroyExplosion>();
        if (legacyDestroy != null)
        {
            Object.Destroy(legacyDestroy);
            var pooled = instance.AddComponent<PooledExplosionEffect>();
            pooled.Initialize(prefab, instance.GetComponent<Animator>(), defaultScale);
        }

        return instance;
    }

    internal static PooledShell AcquireShell(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        return AcquireShell(prefab, position, rotation, out _);
    }

    internal static PooledShell AcquireShell(GameObject prefab, Vector3 position, Quaternion rotation, out int generation)
    {
        if (prefab == null)
        {
            generation = 0;
            return null;
        }

        EnsureSceneHook();
        if (ShellPools.TryGetValue(prefab, out var pool))
        {
            while (pool.Count > 0)
            {
                var pooled = pool.Pop();
                if (pooled == null)
                    continue;
                pooled.PrepareForReuse(position, rotation);
                generation = pooled.Generation;
                return pooled;
            }
        }

        var shell = Object.Instantiate(prefab, position, rotation);
        var component = shell.AddComponent<PooledShell>();
        component.Initialize(prefab);
        if (!shell.activeSelf)
            shell.SetActive(true);
        generation = component.Generation;
        return component;
    }

    internal static void ReleaseOrDestroyShell(GameObject shell)
    {
        if (shell == null)
            return;
        if (ShellLookup.TryGetValue(shell, out var pooled))
        {
            if (pooled != null)
                pooled.Release();
            return;
        }
        if (TripleChildLookup.TryGetValue(shell, out var child))
        {
            if (child != null)
                child.Release();
            return;
        }
        Object.Destroy(shell);
    }

    public static void Burst(GameObject shell, GameObject bulletExplosion = null)
    {
        if (shell != null)
        {
            var normal = ImpactNormal(shell);
            TreadShredExplosions.PlayImpactSparks(shell.transform.position, normal);
        }
        ReleaseOrDestroyShell(shell);
    }

    private static Vector3 ImpactNormal(GameObject shell)
    {
        Rigidbody body = null;
        if (ShellLookup.TryGetValue(shell, out var pooled) && pooled != null)
            body = pooled.Body;
        else if (TripleChildLookup.TryGetValue(shell, out var child) && child != null)
            body = child.Body;
        else
            shell.TryGetComponent(out body);

        if (body != null && body.linearVelocity.sqrMagnitude > 0.01f)
            return -body.linearVelocity.normalized;
        var back = -shell.transform.forward;
        return back.sqrMagnitude > 0.001f ? back.normalized : Vector3.up;
    }

    public static bool TryDamageEnemy(GameObject shell, Collider other, bool includeRed = true)
    {
        if (!other.CompareTag("emnemyorange") && !other.CompareTag("emnemyblack")
            && (!includeRed || !other.CompareTag("emnemyred")))
            return false;

        EnsureSceneHook();
        if (!EnemyCache.TryGetValue(other, out var enemy))
        {
            enemy = other.GetComponent<EnemyRed>();
            EnemyCache[other] = enemy;
        }
        if (enemy != null)
            enemy.DeadPlayer(1);
        if (shell != null)
        {
            var outward = shell.transform.position - other.bounds.center;
            outward.y = 0f;
            var normal = outward.sqrMagnitude > 0.001f ? outward.normalized : ImpactNormal(shell);
            TreadShredExplosions.PlayImpactSparks(shell.transform.position, normal);
        }
        ReleaseOrDestroyShell(shell);
        return true;
    }

    public static void CompleteKill(GameObject shell, GameObject target, GameObject tankExplosion = null, GameObject bulletExplosion = null)
    {
        PlayerPrefs.SetFloat("CountKill", PlayerPrefs.GetFloat("CountKill") + 1f);
        ManagerScore.instance.EnemyKilled();
        ManagerScore.instance.Rung();
        MusicManager.instance.ExplosionTank();
        Object.Destroy(target);
        Burst(shell);
    }

    private static void ReleaseEffect(GameObject prefab, PooledExplosionEffect effect)
    {
        if (effect == null)
            return;
        if (prefab == null)
        {
            Object.Destroy(effect.gameObject);
            return;
        }
        if (!EffectPools.TryGetValue(prefab, out var pool))
        {
            pool = new Stack<PooledExplosionEffect>();
            EffectPools[prefab] = pool;
        }
        if (pool.Count >= MaxPooledEffectsPerPrefab)
        {
            Object.Destroy(effect.gameObject);
            return;
        }
        effect.transform.SetParent(null, false);
        effect.gameObject.SetActive(false);
        pool.Push(effect);
    }

    private static void ReleaseShell(GameObject prefab, PooledShell shell)
    {
        if (shell == null)
            return;
        if (prefab == null)
        {
            Object.Destroy(shell.gameObject);
            return;
        }
        if (!ShellPools.TryGetValue(prefab, out var pool))
        {
            pool = new Stack<PooledShell>();
            ShellPools[prefab] = pool;
        }
        if (pool.Count >= MaxPooledShellsPerPrefab)
        {
            Object.Destroy(shell.gameObject);
            return;
        }
        shell.gameObject.SetActive(false);
        pool.Push(shell);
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
        EffectPools.Clear();
        ShellPools.Clear();
        ShellLookup.Clear();
        TripleChildLookup.Clear();
        EnemyCache.Clear();
    }

    private static void ClearTrails(TrailRenderer[] trails)
    {
        if (trails == null)
            return;
        for (var i = 0; i < trails.Length; i++)
        {
            if (trails[i] != null)
                trails[i].Clear();
        }
    }

    private static void ZeroBody(Rigidbody body)
    {
        if (body == null || body.isKinematic)
            return;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
    }

    private sealed class PooledExplosionEffect : MonoBehaviour
    {
        private GameObject prefab;
        private Animator animator;
        private Vector3 defaultScale;
        private bool released;

        public Vector3 DefaultScale => defaultScale;

        public void Initialize(GameObject sourcePrefab, Animator sourceAnimator, Vector3 scale)
        {
            prefab = sourcePrefab;
            animator = sourceAnimator;
            defaultScale = scale;
            released = false;
        }

        public void Replay()
        {
            released = false;
            if (animator != null && animator.runtimeAnimatorController != null)
                animator.Play(0, -1, 0f);
        }

        public void DestroyEx()
        {
            if (released)
                return;
            released = true;
            ReleaseEffect(prefab, this);
        }
    }

    private readonly struct TripleChildState
    {
        public readonly GameObject Go;
        public readonly Transform Transform;
        public readonly Bullet3 Bullet;
        public readonly Rigidbody Body;
        public readonly TrailRenderer[] Trails;
        public readonly Vector3 LocalPosition;
        public readonly Quaternion LocalRotation;
        public readonly Vector3 LocalScale;

        public TripleChildState(Bullet3 bullet)
        {
            Go = bullet.gameObject;
            Transform = bullet.transform;
            Bullet = bullet;
            Body = bullet.GetComponent<Rigidbody>();
            Trails = bullet.GetComponentsInChildren<TrailRenderer>(true);
            LocalPosition = Transform.localPosition;
            LocalRotation = Transform.localRotation;
            LocalScale = Transform.localScale;
        }
    }

    private sealed class PooledTripleChild : MonoBehaviour
    {
        private PooledShell parentShell;
        private Rigidbody body;
        private TrailRenderer[] trails;

        public Rigidbody Body => body;

        public void Initialize(PooledShell parent, Rigidbody childBody, TrailRenderer[] childTrails)
        {
            parentShell = parent;
            body = childBody;
            trails = childTrails;
            TripleChildLookup[gameObject] = this;
        }

        public void Release()
        {
            if (!gameObject.activeSelf)
                return;
            ZeroBody(body);
            ClearTrails(trails);
            gameObject.SetActive(false);
            if (parentShell != null)
                parentShell.OnTripleChildReleased();
        }

        private void OnDestroy()
        {
            TripleChildLookup.Remove(gameObject);
        }
    }

    internal sealed class PooledShell : MonoBehaviour
    {
        private GameObject prefab;
        private Rigidbody body;
        private Collider shellCollider;
        private TrailRenderer[] trails;
        private NavMeshAgent navAgent;
        private float defaultAgentSpeed;
        private bool defaultNavAgentEnabled;
        private RigidbodyConstraints defaultConstraints;
        private bool defaultUseGravity;
        private bool hasEnemyBullet;
        private Bullet bulletComponent;
        private BulletFind bulletFindComponent;
        private BulletRed bulletRedComponent;
        private BulletVong bulletVongComponent;
        private DestroyBullet3 destroyBullet3Component;
        private bool usePhysicsInterpolation;
        private TripleChildState[] tripleChildren;
        private bool released;
        private bool hasLifetime;
        private float releaseAtTime;

        public int Generation { get; private set; }
        public Rigidbody Body => body;
        public Collider ShellCollider => shellCollider;
        public NavMeshAgent NavAgent => navAgent;
        public float DefaultAgentSpeed => defaultAgentSpeed;

        public bool IsAlive(int expectedGeneration) =>
            this != null && gameObject.activeInHierarchy && Generation == expectedGeneration;

        public void Initialize(GameObject sourcePrefab)
        {
            prefab = sourcePrefab;
            TreadShredShellVisuals.ApplyToShell(gameObject);
            body = GetComponent<Rigidbody>();
            shellCollider = GetComponent<Collider>();
            trails = GetComponentsInChildren<TrailRenderer>(true);
            navAgent = GetComponent<NavMeshAgent>();
            if (navAgent != null)
            {
                defaultAgentSpeed = navAgent.speed;
                defaultNavAgentEnabled = navAgent.enabled;
            }
            hasEnemyBullet = GetComponent<EnemyBullet>() != null;
            bulletComponent = GetComponent<Bullet>();
            bulletFindComponent = GetComponent<BulletFind>();
            bulletRedComponent = GetComponent<BulletRed>();
            bulletVongComponent = GetComponent<BulletVong>();
            destroyBullet3Component = GetComponent<DestroyBullet3>();

            if (body != null)
            {
                defaultConstraints = body.constraints;
                defaultUseGravity = body.useGravity;
                usePhysicsInterpolation = navAgent == null && bulletFindComponent == null && bulletVongComponent == null && !body.isKinematic;
                body.interpolation = usePhysicsInterpolation
                    ? RigidbodyInterpolation.Interpolate
                    : RigidbodyInterpolation.None;
                if (usePhysicsInterpolation)
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            var childBullets = GetComponentsInChildren<Bullet3>(true);
            if (childBullets.Length > 0 && GetComponent<Bullet3>() == null)
            {
                tripleChildren = new TripleChildState[childBullets.Length];
                for (var i = 0; i < childBullets.Length; i++)
                {
                    var state = new TripleChildState(childBullets[i]);
                    if (state.Body != null && !state.Body.isKinematic)
                    {
                        state.Body.interpolation = RigidbodyInterpolation.Interpolate;
                        state.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    }
                    tripleChildren[i] = state;
                    var marker = state.Go.AddComponent<PooledTripleChild>();
                    marker.Initialize(this, state.Body, state.Trails);
                }
            }

            ShellLookup[gameObject] = this;
            Generation = 1;
            released = false;
            hasLifetime = false;
            enabled = false;

            if (destroyBullet3Component != null)
            {
                destroyBullet3Component.managedByPool = true;
                SetLifetime(DestroyBullet3.DefaultLifetime);
            }
        }

        public void PrepareForReuse(Vector3 position, Quaternion rotation)
        {
            Generation++;
            released = false;
            hasLifetime = false;
            enabled = false;

            if (body != null && usePhysicsInterpolation)
                body.interpolation = RigidbodyInterpolation.None;

            transform.SetPositionAndRotation(position, rotation);

            if (bulletComponent != null)
                bulletComponent.ResetForPool();
            if (bulletFindComponent != null)
                bulletFindComponent.ResetForPool();
            if (bulletRedComponent != null)
                bulletRedComponent.ResetForPool();

            if (tripleChildren != null)
            {
                for (var i = 0; i < tripleChildren.Length; i++)
                {
                    var child = tripleChildren[i];
                    if (child.Go == null)
                        continue;
                    if (child.Body != null)
                        child.Body.interpolation = RigidbodyInterpolation.None;
                    child.Transform.localPosition = child.LocalPosition;
                    child.Transform.localRotation = child.LocalRotation;
                    child.Transform.localScale = child.LocalScale;
                    ClearTrails(child.Trails);
                    child.Go.SetActive(true);
                }
            }

            gameObject.SetActive(true);

            if (body != null)
            {
                body.constraints = defaultConstraints;
                body.useGravity = defaultUseGravity;
                if (usePhysicsInterpolation)
                {
                    body.position = position;
                    body.rotation = rotation;
                    body.interpolation = RigidbodyInterpolation.Interpolate;
                }
                ZeroBody(body);
            }

            if (navAgent != null)
            {
                navAgent.speed = defaultAgentSpeed;
                navAgent.enabled = defaultNavAgentEnabled;
                if (navAgent.enabled && navAgent.isOnNavMesh)
                    navAgent.Warp(position);
            }

            ClearTrails(trails);

            if (tripleChildren != null)
            {
                for (var i = 0; i < tripleChildren.Length; i++)
                {
                    var child = tripleChildren[i];
                    if (child.Body != null && !child.Body.isKinematic)
                    {
                        child.Body.position = child.Transform.position;
                        child.Body.rotation = child.Transform.rotation;
                        child.Body.interpolation = RigidbodyInterpolation.Interpolate;
                    }
                    if (child.Bullet != null)
                        child.Bullet.Launch();
                }
            }

            if (destroyBullet3Component != null)
                SetLifetime(DestroyBullet3.DefaultLifetime);

            if (hasEnemyBullet && MusicManager.instance != null)
                MusicManager.instance.GunTank();
        }

        public void NotifyLaunched()
        {
            if (bulletComponent != null)
            {
                bulletComponent.OrientToVelocity();
                if (body != null && usePhysicsInterpolation)
                    body.rotation = transform.rotation;
            }
        }

        public void SetLifetime(float seconds)
        {
            hasLifetime = true;
            releaseAtTime = Time.time + seconds;
            enabled = true;
        }

        public void OnTripleChildReleased()
        {
            if (released || tripleChildren == null)
                return;
            for (var i = 0; i < tripleChildren.Length; i++)
            {
                if (tripleChildren[i].Go != null && tripleChildren[i].Go.activeSelf)
                    return;
            }
            Release();
        }

        public void Release()
        {
            if (released)
                return;
            released = true;
            hasLifetime = false;
            enabled = false;
            Generation++;

            if (navAgent != null)
            {
                if (navAgent.enabled && navAgent.isOnNavMesh)
                    navAgent.ResetPath();
                navAgent.enabled = false;
            }

            ZeroBody(body);
            ClearTrails(trails);

            if (tripleChildren != null)
            {
                for (var i = 0; i < tripleChildren.Length; i++)
                {
                    var child = tripleChildren[i];
                    if (child.Go == null)
                        continue;
                    ZeroBody(child.Body);
                    ClearTrails(child.Trails);
                    child.Go.SetActive(false);
                }
            }

            ReleaseShell(prefab, this);
        }

        private void Update()
        {
            if (hasLifetime && Time.time >= releaseAtTime)
                Release();
        }

        private void OnDestroy()
        {
            ShellLookup.Remove(gameObject);
        }
    }
}
