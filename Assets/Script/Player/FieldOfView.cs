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

    void Start()
    {
        viewRadius *= TreadShred.Progression.TierCombat.For(TreadShredProgress.Ensure().SelectedTier).SightRange;
        StartCoroutine(FindTargetWithDelay());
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
        for (int i = 0; i < count; i++)
        {
            var target = overlapBuffer[i].transform;
            var offset = target.position - transform.position;
            var distance = offset.magnitude;
            var dirToTarget = distance > 0.0001f ? offset / distance : transform.forward;
            if (Vector3.Angle(transform.forward, dirToTarget) < halfAngle)
            {
                if (!Physics.Raycast(transform.position, dirToTarget, distance, obstacleMask))
                {
                    var gun = target.GetComponent<BulletEnemy>();
                    if (gun != null)
                        gun.BulletPlayer();
                    visibelTarget.Add(target);
                }
            }
        }
    }
}
