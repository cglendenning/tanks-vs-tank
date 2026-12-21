using UnityEngine;

public class BulletRed : MonoBehaviour
{
    private bool hitPlayer;

    internal void ResetForPool()
    {
        hitPlayer = false;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.tag == "player" && !hitPlayer)
        {
            hitPlayer = true;
            PlayerMoverment.instance.DeadPlayer(1);
        }
    }
}
