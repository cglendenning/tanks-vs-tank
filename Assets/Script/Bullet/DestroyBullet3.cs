using UnityEngine;

public class DestroyBullet3 : MonoBehaviour
{
    internal const float DefaultLifetime = 5f;
    internal bool managedByPool;

    void Start()
    {
        if (!managedByPool)
            Destroy(gameObject, DefaultLifetime);
    }
}
