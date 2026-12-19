using UnityEngine;

public class EnemyRed : MonoBehaviour
{
    private const int HitScale = 10;

    public int countdie;
    public GameObject ExTank;

    private bool completed = true;

    void Start()
    {
        var baseHits = CompareTag("emnemyred") ? 5 : 4;
        countdie = Mathf.RoundToInt(baseHits * HitScale * TreadShredProgress.Ensure().TierModifiers.EnemyHealth);
        TreadShredTankLook.Apply(gameObject);
    }

    public void DeadPlayer(int index)
    {
        countdie -= Mathf.Max(1, Mathf.RoundToInt(index * HitScale * TreadShredProgress.Ensure().DamageMultiplier));
        if (countdie < 1 && completed && ManagerScore.instance.ClaimKill(gameObject))
        {
            ManagerScore.instance.Rung();
            MusicManager.instance.ExplosionTank();
            completed = false;
            TreadShredImpact.Kill(transform.position, gameObject, ExTank);
            ManagerScore.instance.CurDieEmnemy += 1;
            ManagerScore.instance.EnemyKilled();
            gameObject.layer = 0;
            transform.GetChild(0).gameObject.SetActive(false);
            transform.GetChild(1).gameObject.SetActive(false);
            GetComponent<BoxCollider>().enabled = false;
            GetComponent<BulletEnemy>().enabled = false;
            Destroy(gameObject, 3f);
            Instantiate(ExTank, transform.position, Quaternion.Euler(-90f, 0f, 0f));
        }
    }
}
