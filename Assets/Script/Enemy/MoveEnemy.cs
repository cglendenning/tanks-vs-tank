using UnityEngine;

public class MoveEnemy : MonoBehaviour
{
    public enum DirectionRandom
    {
        tren,
        duoi,
        trai,
        phai,
        trenphai,
        trentrai,
        duoiphai,
        duoitrai,
        idel,
        tuantra
    }

    private const float RepathInterval = 0.2f;

    public DirectionRandom Dir = DirectionRandom.idel;
    public float speedvelocity;
    public int indexdir;
    public int ratetruyduoi;

    private Rigidbody rb;
    private UnityEngine.AI.NavMeshAgent agent;
    private GameObject player;
    private Transform body;
    private float nextRepathTime;

    void Start()
    {
        TreadShredTankLook.Apply(gameObject);
        rb = GetComponent<Rigidbody>();
        if (rb != null)
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        body = transform.childCount > 1 ? transform.GetChild(1) : null;
        indexdir = 9;
        InvokeRepeating(nameof(RandomDir), 1f, 3f);
        player = PlayerMoverment.instance != null
            ? PlayerMoverment.instance.gameObject
            : GameObject.FindGameObjectWithTag("player");
        agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
        agent.enabled = false;
        var speed = TreadShredProgress.Ensure().TierModifiers.EnemySpeed;
        speedvelocity *= speed;
        agent.speed *= speed;
    }

    void FixedUpdate()
    {
        var current = rb.linearVelocity;
        switch (Dir)
        {
            case DirectionRandom.tren:
                rb.linearVelocity = new Vector3(current.x, current.y, speedvelocity);
                break;
            case DirectionRandom.duoi:
                rb.linearVelocity = new Vector3(current.x, current.y, -speedvelocity);
                break;
            case DirectionRandom.trai:
                rb.linearVelocity = new Vector3(-speedvelocity, current.y, current.z);
                break;
            case DirectionRandom.phai:
                rb.linearVelocity = new Vector3(speedvelocity, current.y, current.z);
                break;
            case DirectionRandom.trenphai:
                rb.linearVelocity = new Vector3(speedvelocity, current.y, speedvelocity);
                break;
            case DirectionRandom.trentrai:
                rb.linearVelocity = new Vector3(-speedvelocity, current.y, speedvelocity);
                break;
            case DirectionRandom.duoiphai:
                rb.linearVelocity = new Vector3(speedvelocity, current.y, -speedvelocity);
                break;
            case DirectionRandom.duoitrai:
                rb.linearVelocity = new Vector3(-speedvelocity, current.y, -speedvelocity);
                break;
            case DirectionRandom.idel:
                if (current.sqrMagnitude > 0.0001f)
                    rb.linearVelocity = Vector3.zero;
                break;
            case DirectionRandom.tuantra:
                if (player != null && Time.time >= nextRepathTime)
                {
                    nextRepathTime = Time.time + RepathInterval;
                    agent.SetDestination(player.transform.position);
                }
                if (body != null)
                    body.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                break;
        }
    }

    void RandomDir()
    {
        rb.linearVelocity = Vector3.zero;
        agent.enabled = false;
        if (rb != null)
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        indexdir = Random.Range(0, ratetruyduoi);
        ApplyDirectionIndex(indexdir);
    }

    void Battuong()
    {
        var reversed = indexdir switch
        {
            0 => 1,
            1 => 0,
            2 => 3,
            3 => 2,
            4 => 8,
            5 => 8,
            6 => 5,
            8 => 4,
            9 => 9,
            _ => -1
        };
        ApplyDirectionIndex(reversed);
    }

    private void ApplyDirectionIndex(int index)
    {
        switch (index)
        {
            case 0:
                SetHeading(DirectionRandom.tren, 0f);
                break;
            case 1:
                SetHeading(DirectionRandom.duoi, 180f);
                break;
            case 2:
                SetHeading(DirectionRandom.trai, -90f);
                break;
            case 3:
                SetHeading(DirectionRandom.phai, 90f);
                break;
            case 4:
                SetHeading(DirectionRandom.trenphai, 45f);
                break;
            case 5:
                SetHeading(DirectionRandom.trentrai, -45f);
                break;
            case 6:
                SetHeading(DirectionRandom.duoiphai, 145f);
                break;
            case 8:
                SetHeading(DirectionRandom.duoitrai, -145f);
                break;
            case 9:
                Dir = DirectionRandom.idel;
                break;
            default:
                if (rb != null)
                    rb.interpolation = RigidbodyInterpolation.None;
                agent.enabled = true;
                nextRepathTime = 0f;
                Dir = DirectionRandom.tuantra;
                break;
        }
    }

    private void SetHeading(DirectionRandom direction, float yaw)
    {
        Dir = direction;
        if (body != null)
            body.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    void OnCollisionEnter(Collision coll)
    {
        Battuong();
    }
}
