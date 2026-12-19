using UnityEngine;

// Shared projectile hit and kill resolution across all player and enemy shells.
// Keeps kill counting, explosion VFX, sound, and haptics in one place and avoids
// synchronous PlayerPrefs.Save() disk flushes mid-combat (ManagerScore flushes at mission end / pause).
public static class ProjectileImpact
{
    private static readonly Quaternion ExplosionRotation = Quaternion.Euler(-90f, 0f, 0f);

    public static void Burst(GameObject shell, GameObject bulletExplosion)
    {
        if (bulletExplosion != null)
            Object.Instantiate(bulletExplosion, shell.transform.position, ExplosionRotation);
        Object.Destroy(shell);
    }

    public static bool TryDamageEnemy(GameObject shell, Collider other, GameObject bulletExplosion, bool includeRed = true)
    {
        if (!other.CompareTag("emnemyorange") && !other.CompareTag("emnemyblack")
            && (!includeRed || !other.CompareTag("emnemyred")))
            return false;

        var enemy = other.GetComponent<EnemyRed>();
        if (enemy != null)
            enemy.DeadPlayer(1);
        Burst(shell, bulletExplosion);
        return true;
    }

    public static void CompleteKill(GameObject shell, GameObject target, GameObject tankExplosion, GameObject bulletExplosion)
    {
        PlayerPrefs.SetFloat("CountKill", PlayerPrefs.GetFloat("CountKill") + 1f);
        ManagerScore.instance.EnemyKilled();
        ManagerScore.instance.Rung();
        MusicManager.instance.ExplosionTank();
        Object.Destroy(target);
        if (tankExplosion != null)
            Object.Instantiate(tankExplosion, target.transform.position, ExplosionRotation);
        Burst(shell, bulletExplosion);
    }
}
