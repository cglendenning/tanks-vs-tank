using TreadShred.Progression;
using UnityEngine;

public sealed class TreadShredTargetHealth : MonoBehaviour
{
    private int health;

    public static bool Survives(GameObject target)
    {
        var progress = TreadShredProgress.Ensure();
        var hits = target.GetComponent<TreadShredTargetHealth>();
        if (hits == null)
        {
            hits = target.AddComponent<TreadShredTargetHealth>();
            hits.health = TierCombat.TargetHealth(progress.TierModifiers.EnemyHealth);
        }
        hits.health -= TierCombat.ShellDamage(progress.DamageMultiplier);
        return hits.health > 0;
    }
}
