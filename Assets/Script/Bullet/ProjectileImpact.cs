using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ProjectileImpact
{
    private const int MaxPooledEffectsPerPrefab = 24;
    private const int MaxPooledArcShellsPerPrefab = 16;

    private static readonly Dictionary<GameObject, Stack<PooledExplosionEffect>> EffectPools =
        new Dictionary<GameObject, Stack<PooledExplosionEffect>>();
    private static readonly Dictionary<GameObject, Stack<PooledArcShell>> ArcShellPools =
        new Dictionary<GameObject, Stack<PooledArcShell>>();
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

    internal static PooledArcShell AcquireArcShell(GameObject prefab, Vector3 position, out int generation)
    {
        EnsureSceneHook();
        if (ArcShellPools.TryGetValue(prefab, out var pool))
        {
            while (pool.Count > 0)
            {
                var pooled = pool.Pop();
                if (pooled == null)
                    continue;
                pooled.transform.SetPositionAndRotation(position, Quaternion.identity);
                pooled.PrepareForLaunch();
                pooled.gameObject.SetActive(true);
                generation = pooled.Generation;
                return pooled;
            }
        }

        var shell = Object.Instantiate(prefab, position, Quaternion.identity);
        var component = shell.AddComponent<PooledArcShell>();
        component.Initialize(prefab, shell.GetComponentsInChildren<TrailRenderer>(true));
        shell.SetActive(true);
        generation = component.Generation;
        return component;
    }

    internal static void ReleaseOrDestroyShell(GameObject shell)
    {
        if (shell == null)
            return;
        var pooled = shell.GetComponent<PooledArcShell>();
        if (pooled != null)
        {
            pooled.Release();
            return;
        }
        Object.Destroy(shell);
    }

    public static void Burst(GameObject shell, GameObject bulletExplosion)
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
        if (shell.TryGetComponent<Rigidbody>(out var body) && body.linearVelocity.sqrMagnitude > 0.01f)
            return -body.linearVelocity.normalized;
        var back = -shell.transform.forward;
        return back.sqrMagnitude > 0.001f ? back.normalized : Vector3.up;
    }

    public static bool TryDamageEnemy(GameObject shell, Collider other, GameObject bulletExplosion, bool includeRed = true)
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

    public static void CompleteKill(GameObject shell, GameObject target, GameObject tankExplosion, GameObject bulletExplosion)
    {
        PlayerPrefs.SetFloat("CountKill", PlayerPrefs.GetFloat("CountKill") + 1f);
        ManagerScore.instance.EnemyKilled();
        ManagerScore.instance.Rung();
        MusicManager.instance.ExplosionTank();
        Object.Destroy(target);
        Burst(shell, bulletExplosion);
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

    private static void ReleaseArcShell(GameObject prefab, PooledArcShell shell)
    {
        if (shell == null)
            return;
        if (prefab == null)
        {
            Object.Destroy(shell.gameObject);
            return;
        }
        if (!ArcShellPools.TryGetValue(prefab, out var pool))
        {
            pool = new Stack<PooledArcShell>();
            ArcShellPools[prefab] = pool;
        }
        if (pool.Count >= MaxPooledArcShellsPerPrefab)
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
        ArcShellPools.Clear();
        EnemyCache.Clear();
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

    internal sealed class PooledArcShell : MonoBehaviour
    {
        private GameObject prefab;
        private TrailRenderer[] trails;
        private bool released;

        public int Generation { get; private set; }

        public bool IsAlive(int expectedGeneration) =>
            this != null && gameObject.activeInHierarchy && Generation == expectedGeneration;

        public void Initialize(GameObject sourcePrefab, TrailRenderer[] shellTrails)
        {
            prefab = sourcePrefab;
            trails = shellTrails;
            Generation = 1;
            released = false;
        }

        public void PrepareForLaunch()
        {
            Generation++;
            released = false;
            ClearTrails();
        }

        public void Release()
        {
            if (released)
                return;
            released = true;
            Generation++;
            ClearTrails();
            ReleaseArcShell(prefab, this);
        }

        private void ClearTrails()
        {
            if (trails == null)
                return;
            for (var i = 0; i < trails.Length; i++)
            {
                if (trails[i] != null)
                    trails[i].Clear();
            }
        }
    }
}
