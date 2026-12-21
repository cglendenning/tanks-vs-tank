using System.Collections;
using UnityEngine;

public class FOV : MonoBehaviour
{
    private static readonly WaitForSeconds ScanWait = new WaitForSeconds(0.2f);
    private static readonly WaitForSeconds SlowWait = new WaitForSeconds(0.1f);

    public float viewRadius;
    [Range(0, 360)]
    public float viewAngel;

    public LayerMask targetMask;
    public LayerMask obstacleMask;

    private readonly Collider[] overlapBuffer = new Collider[32];
    private BulletFind bulletFind;
    private Rigidbody rb;
    private bool choosed = true;
    private bool isspeed = true;

    void Awake()
    {
        bulletFind = GetComponent<BulletFind>();
        rb = GetComponent<Rigidbody>();
    }

    void OnEnable()
    {
        isspeed = true;
        choosed = CompareTag("findemnemy");
        StartCoroutine(FindTargetWithDelay());
    }

    IEnumerator FindTargetWithDelay()
    {
        while (choosed || isspeed)
        {
            yield return ScanWait;
            FindVisibalTarget();
            if (!choosed && !isspeed)
                yield break;
        }
    }

    void FindVisibalTarget()
    {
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
                    if (isspeed)
                        StartCoroutine(SpeedSlow());

                    if (choosed)
                    {
                        choosed = false;
                        if (bulletFind != null)
                            bulletFind.Target = target.gameObject;
                    }
                }
            }
        }
    }

    IEnumerator SpeedSlow()
    {
        isspeed = false;
        for (int i = 0; i < 10; i++)
        {
            yield return SlowWait;
            if (rb != null)
                rb.linearVelocity *= 0.7f;
        }
    }
}
