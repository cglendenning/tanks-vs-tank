using UnityEngine;
using System.Collections;

public class ThrowSimulation : MonoBehaviour
{
    private static readonly Quaternion ExplosionRotation = Quaternion.Euler(-90f, 0f, 0f);

    public Transform Target;
    public float firingAngle = 45.0f;
    public float gravity = 9.8f;
    public Transform Projectile;
    public Transform myTransform;
    public float timecount;
    public float timedelay;
    public GameObject PrefabExplosionBullet;
    public GameObject Bullet;

    private BoxCollider selfCollider;
    private BoxCollider targetCollider;

    void Start()
    {
        selfCollider = GetComponent<BoxCollider>();
        if (Target != null)
            targetCollider = Target.GetComponent<BoxCollider>();
    }

    void Update()
    {
        if (CompareTag("player") || Target == null)
            return;

        if (selfCollider == null)
            selfCollider = GetComponent<BoxCollider>();
        if (targetCollider == null)
            targetCollider = Target.GetComponent<BoxCollider>();

        if (selfCollider != null && selfCollider.enabled && targetCollider != null && targetCollider.enabled)
        {
            timecount += Time.deltaTime;
            if (timecount > timedelay)
            {
                timecount = 0f;
                StartCoroutine(SimulateProjectile2());
            }
        }
    }

    public void CallFromPlayer(Vector3 target)
    {
        Target.position = target;
        StartCoroutine(SimulateProjectile2());
    }

    IEnumerator SimulateProjectile2()
    {
        var shell = Instantiate(Bullet, transform.position, Quaternion.identity);
        shell.SetActive(true);
        shell.transform.position = myTransform.position;

        var targetDistance = Vector3.Distance(shell.transform.position, Target.position);
        var projectileVelocity = targetDistance / (Mathf.Sin(2f * firingAngle * Mathf.Deg2Rad) / gravity);
        var vx = Mathf.Sqrt(projectileVelocity) * Mathf.Cos(firingAngle * Mathf.Deg2Rad);
        var vy = Mathf.Sqrt(projectileVelocity) * Mathf.Sin(firingAngle * Mathf.Deg2Rad);
        var flightDuration = targetDistance / vx;

        shell.transform.rotation = Quaternion.LookRotation(Target.position - shell.transform.position);

        var elapsed = 0f;
        while (elapsed < flightDuration && shell != null)
        {
            shell.transform.Translate(0f, (vy - gravity * elapsed) * Time.deltaTime, vx * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (shell == null)
            yield break;

        var explosionPosition = shell.transform.position + new Vector3(0f, 2f, 0f);
        Destroy(shell);
        if (MusicManager.instance != null)
            MusicManager.instance.ExplosionTank();
        if (PrefabExplosionBullet != null)
            Instantiate(PrefabExplosionBullet, explosionPosition, ExplosionRotation);
    }
}
