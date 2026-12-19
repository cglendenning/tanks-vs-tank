using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class FieldOfView : MonoBehaviour
{
    private static readonly WaitForSeconds ScanWait = new WaitForSeconds(0.2f);

    public float viewRadius;
    [Range(0, 360)]
    public float viewAngel;

    public LayerMask targetMask;
    public LayerMask obstacleMask;

    public List<Transform> visibelTarget = new List<Transform>();

    private readonly Collider[] overlapBuffer = new Collider[32];
    private readonly Dictionary<Collider, BulletEnemy> enemyCache = new Dictionary<Collider, BulletEnemy>();

    void Start()
    {
        viewRadius *= TreadShred.Progression.TierCombat.For(TreadShredProgress.Ensure().SelectedTier).SightRange;
        StartCoroutine(FindTargetWithDelay());
    }

    private void OnDestroy()
    {
        enemyCache.Clear();
    }

    IEnumerator FindTargetWithDelay()
    {
        while (true)
        {
            yield return ScanWait;
            FindVisibalTarget();
        }
    }

    void FindVisibalTarget()
    {
        visibelTarget.Clear();

        var count = Physics.OverlapSphereNonAlloc(transform.position, viewRadius, overlapBuffer, targetMask);
        var halfAngle = viewAngel * 0.5f;
        var origin = transform.position;
        var forward = transform.forward;
        for (int i = 0; i < count; i++)
        {
            var collider = overlapBuffer[i];
            if (collider == null)
                continue;
            var target = collider.transform;
            var offset = target.position - origin;
            var distance = offset.magnitude;
            var dirToTarget = distance > 0.0001f ? offset / distance : forward;
            if (Vector3.Angle(forward, dirToTarget) < halfAngle)
            {
                if (!Physics.Raycast(origin, dirToTarget, distance, obstacleMask))
                {
                    if (!enemyCache.TryGetValue(collider, out var gun))
                    {
                        gun = target.GetComponent<BulletEnemy>();
                        enemyCache[collider] = gun;
                    }
                    if (gun != null)
                        gun.BulletPlayer();
                    visibelTarget.Add(target);
                }
            }
        }
    }
}
