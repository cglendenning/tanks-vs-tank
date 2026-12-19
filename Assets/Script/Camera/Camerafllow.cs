using UnityEngine;

public class Camerafllow : MonoBehaviour
{
    public Transform target;
    public float zdistance;
    public float ydistance;

    public float speed;
    public float speedrotate;

    bool isfllow;

    void Start()
    {
        target = GameObject.Find("Player").transform;
        isfllow = PlayerPrefs.GetFloat("Camera") == 1;
    }

    void LateUpdate()
    {
        if (target == null || isfllow)
            return;

        var dt = Time.deltaTime;
        var t = speed * dt;
        var pos = transform.position;
        var targetPos = target.position;

        float targetZ;
        if (targetPos.z > 14.2f && targetPos.z < 17.53f)
            targetZ = targetPos.z - 1f;
        else if (targetPos.z < 14.2f)
            targetZ = -1.1f;
        else
            targetZ = 1.2f;

        pos.z = Mathf.Clamp(Mathf.Lerp(pos.z, targetZ, t), -3.4f, 4.9f);

        float targetX;
        if (targetPos.x > -4.2f && targetPos.x < 14.6f)
        {
            targetX = targetPos.x;
        }
        else if (targetPos.x < -4.2f)
        {
            targetX = -2.2f;
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(73f, 1f, 0f), dt * speedrotate);
        }
        else
        {
            targetX = 13.5f;
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(73f, -1f, 0f), dt * speedrotate);
        }

        pos.x = Mathf.Lerp(pos.x, targetX, t);
        transform.position = pos;
    }
}
