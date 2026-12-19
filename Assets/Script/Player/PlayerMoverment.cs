using UnityEngine;
using System.Collections;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using UnityEngine.UI;

public class PlayerMoverment : MonoBehaviour {

    public static PlayerMoverment instance;

    private Vector3 _movment;
    public float Speed;

    Rigidbody _playerRigidbody;
    private Transform turret;
    private Transform body;
    private BoxCollider playerBoxCollider;
    private Collider playerCollider;
    private ThrowSimulation throwSimulation;

    [SerializeField] private bool enforceArenaBounds = true;
    [SerializeField] private float arenaBoundaryInset = 0.05f;
    private bool arenaBoundsCached;
    private Bounds arenaBounds;

    public Joystick joystick;

    Camera viewCamera;

    //Bắn đạn Player
    public GameObject Bullet;
    public Transform pointbullet;
    // Bullet Ban 3
    public GameObject Bullet3;
    // Ban dan duoi
    public GameObject BulletFind;
    //Vụ nổ đầu pháo
    public GameObject Ex;
    //Vụ Nổ Player
    public GameObject ExTank;
    public List<GameObject> Heart = new List<GameObject>();
    public GameObject StyteBullet;
    public enum PlayerType
    {
        banthang,
        banvong,
        bandan3,
        bandanduoi
    }
    public PlayerType typeplayer;

    // D-038: the mission's own weapon; the HUD toggle switches typeplayer between it and the cannon.
    private PlayerType missionType;
    public TreadShred.Progression.Weapon MissionWeapon => (TreadShred.Progression.Weapon)(int)missionType;
    public TreadShred.Progression.Weapon WeaponInHand => (TreadShred.Progression.Weapon)(int)typeplayer;

    /// <summary>D-043-AC-04: a rented weapon goes in hand at once.</summary>
    public void Rent(TreadShred.Progression.Weapon weapon)
    {
        typeplayer = (PlayerType)(int)weapon;
        TreadShredWeaponToggle.Refresh();
    }

    /// <summary>D-038-AC-03: the drawer's tap; the cannon, the mission's own weapon or a rented one can be in hand.</summary>
    public void SelectWeapon(TreadShred.Progression.Weapon weapon)
    {
        if (weapon == TreadShred.Progression.Weapon.Cannon || weapon == MissionWeapon
            || TreadShredProgress.Ensure().Progression.RentalLeft(weapon) > 0)
            typeplayer = (PlayerType)(int)weapon;
    }
	// Use this for initialization
	void Start () {
        instance = this;
        TreadShredTankLook.Apply(gameObject);
        _playerRigidbody = GetComponent<Rigidbody>();
        turret = transform.childCount > 0 ? transform.GetChild(0) : null;
        body = transform.childCount > 1 ? transform.GetChild(1) : null;
        playerBoxCollider = GetComponent<BoxCollider>();
        playerCollider = GetComponent<Collider>();
        throwSimulation = GetComponent<ThrowSimulation>();
        if (_playerRigidbody != null)
        {
            // Movement uses Rigidbody.MovePosition. Continuous detection plus a
            // sweep in Move() prevents the tank from tunneling through the
            // thin fortification colliders at high joystick input or corners.
            _playerRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _playerRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        }
        CacheArenaBounds();
        viewCamera = Camera.main;
        canbullet = true;
        // Armor and speed upgrades (D-017); Armored Redeploy adds one hit (D-009).
        var progress = TreadShredProgress.Ensure();
        var loadout = TreadShredBoosts.Current.ConsumeForMission(progress.ArmorHits);
        countdie = loadout.ArmorHits;
        missionArmorHits = loadout.ArmorHits;
        // D-035-AC-03: a first-time player's first play of mission 1 has Overdrive free for that mission and a fire hint.
        var firstPlay = TreadShredFirstMinute.BeginMission(TreadShredProgress.CurrentMission());
        // D-050-AC-02: whether this mission's revive, result screen and NEXT MISSION ask nothing.
        TreadShredAskFreeStart.BeginMission();
        overdriveActive = loadout.RoundsPerTap > 1 || firstPlay;
        if (overdriveActive)
            TreadShredOverdriveBadge.Show(TreadShredUi.FindFont(GameObject.Find("Canvas")));
        // D-017-AC-10: the upgraded tracks under the Overdrive tag, and armor beyond the three shields as +N beside them.
        var hudFont = TreadShredUi.FindFont(GameObject.Find("Canvas"));
        TreadShredOverdriveBadge.ShowUpgrades(hudFont, TreadShred.Progression.ProgressionLabels.ActiveUpgrades(progress.Progression.Level));
        extraArmor = TreadShredExtraArmor.Attach(Heart, hudFont);
        ShowExtraArmor();
        if (firstPlay)
        {
            var font = TreadShredUi.FindFont(GameObject.Find("Canvas"));
            TreadShredFireHint.Show(font, transform);
            TreadShredFirstMinuteCues.Show(font, joystick);
        }
        Speed *= progress.SpeedMultiplier;
        // D-039: the mission's ground. D-038-AC-01: the old unlabeled weapon icon never shows; a special weapon gets the
        // named toggle instead.
        TreadShredGround.Apply(TreadShredProgress.CurrentMission());
        missionType = typeplayer;
        // D-043: playing a special weapon's map makes it rentable on every later mission; the mission starts on its own
        // weapon, or on a cannon-only mission on a running rental's. D-038: the weapon button and drawer.
        var nativeWeapon = MissionWeapon;
        progress.Progression.WeaponUsed(nativeWeapon);
        typeplayer = (PlayerType)(int)progress.Progression.StartingWeapon(nativeWeapon);
        TreadShredWeaponToggle.Attach(this, MissionWeapon, TreadShredUi.FindFont(GameObject.Find("Canvas")));
        TreadShredMissionLabel.Show(TreadShredUi.FindFont(GameObject.Find("Canvas")));
	}
  
    Vector2 destiny;
    Vector3 dirbullet;
    public bool isstop;
	// Update is called once per frame
    private void FixedUpdate()
    {
        float hjoystick = joystick.Horizontal();
        float vjoystick = joystick.Vertical();
        if (isstop == false)
        {
            Move(hjoystick, vjoystick);
            joystick.RotateTarget(body != null ? body : transform.GetChild(1));
        }
        

      
      
	}

    float raydistane;
    //Thời gian hạn chết bắn đạn
 
  public  float timercountup;
    //Hạn chế số lượng đạn là 3
  public int countbullet = 0;
    bool canbullet;
    private bool overdriveActive;
    // Full armor for this mission, including an Armored Redeploy hit (D-009, D-020).
    private int missionArmorHits;
    //Biến kiểm tra dùng trên điện thoại khi không có touch nào trên object
    bool isnotoverobject;
    // D-046-AC-03: the tank's motion, for Elite enemies that lead their shots.
    public Vector3 Velocity { get; private set; }
    private Vector3 lastPosition;
    private bool moved;

    void Update()
    {
        var now = transform.position;
        if (moved && Time.deltaTime > 0f)
            Velocity = (now - lastPosition) / Time.deltaTime;
        lastPosition = now;
        moved = true;

        var isMobile = Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;
        if (canbullet == false)
        {
            timercountup += Time.deltaTime;
            if (timercountup > (isMobile ? 0.5f : 1f))
            {
                timercountup = 0f;
                canbullet = true;
            }
        }

        if (isMobile)
        {
            int nbTouches = Input.touchCount;
            if (nbTouches > 0)
            {
                for (int i = 0; i < Mathf.Min(2, nbTouches); i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began)
                    {
                        if (EventSystem.current.IsPointerOverGameObject(touch.fingerId) == false)
                            TryFireFromScreen(touch.position, checkUiAfterGate: false);
                        isnotoverobject = false;
                    }
                }
            }
            else
            {
                isnotoverobject = false;
            }

            if (isnotoverobject == false)
                countTimeButtonUp = true;
        }
        else
        {
            if (Input.GetMouseButtonDown(0))
                TryFireFromScreen(Input.mousePosition, checkUiAfterGate: true);
            if (Input.GetMouseButtonUp(0))
                countTimeButtonUp = true;
        }

        if (countTimeButtonUp && canbullet)
        {
            timercountup += Time.deltaTime;
            if (timercountup > 0.3f)
            {
                timercountup = 0f;
                canbullet = true;
                countbullet = 0;
            }
        }
    }

    private void TryFireFromScreen(Vector3 screenPosition, bool checkUiAfterGate)
    {
        var box = playerBoxCollider != null ? playerBoxCollider : GetComponent<BoxCollider>();
        if (box == null || !box.enabled)
            return;

        if (countbullet < 3 && canbullet)
        {
            countTimeButtonUp = false;
            timercountup = 0f;
            countbullet++;
            isnotoverobject = true;
            ManagerScore.instance.CurCountbullet++;
            if (checkUiAfterGate && EventSystem.current.IsPointerOverGameObject())
                return;

            var cam = viewCamera != null ? viewCamera : Camera.main;
            Ray ray = cam.ScreenPointToRay(screenPosition);
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (groundPlane.Raycast(ray, out raydistane))
                FireAt(ray.GetPoint(raydistane));
        }
        else
        {
            canbullet = false;
            countbullet = 0;
        }
    }

    bool countTimeButtonUp;
    float nextshot;
    
    public void Move(float h, float v)
    {
        _movment.Set(h, 0, v);
        _movment = _movment.normalized * Speed * Time.deltaTime;
        if (_playerRigidbody == null || _movment.sqrMagnitude <= 0.000001f)
            return;

        var direction = _movment.normalized;
        var distance = _movment.magnitude;
        if (_playerRigidbody.SweepTest(direction, out RaycastHit wallHit, distance + Physics.defaultContactOffset,
            QueryTriggerInteraction.Ignore))
        {
            // Stop just short of the wall and preserve the component of input
            // that runs along it. This keeps the tank responsive without
            // allowing a single frame to cross the arena boundary.
            var skin = Mathf.Max(Physics.defaultContactOffset * 2f, 0.01f);
            var travel = Mathf.Max(0f, wallHit.distance - skin);
            var safeMovement = direction * Mathf.Min(distance, travel);
            var remainingMovement = _movment - safeMovement;
            _movment = safeMovement + Vector3.ProjectOnPlane(remainingMovement, wallHit.normal);
        }

        var nextPosition = transform.position + _movment;
        if (arenaBoundsCached)
        {
            var col = playerCollider != null ? playerCollider : GetComponent<Collider>();
            var halfWidth = col != null ? col.bounds.extents.x : 0f;
            var halfDepth = col != null ? col.bounds.extents.z : 0f;
            var inset = Mathf.Max(0f, arenaBoundaryInset);
            nextPosition.x = Mathf.Clamp(nextPosition.x,
                arenaBounds.min.x + halfWidth + inset,
                arenaBounds.max.x - halfWidth - inset);
            nextPosition.z = Mathf.Clamp(nextPosition.z,
                arenaBounds.min.z + halfDepth + inset,
                arenaBounds.max.z - halfDepth - inset);
        }

        _playerRigidbody.MovePosition(nextPosition);
    }

    private void CacheArenaBounds()
    {
        if (!enforceArenaBounds)
            return;

        var wallObjects = GameObject.FindGameObjectsWithTag("thanh");
        var foundCollider = false;
        foreach (var wallObject in wallObjects)
        {
            var colliders = wallObject.GetComponentsInChildren<Collider>(true);
            foreach (var wallCollider in colliders)
            {
                if (wallCollider == null || wallCollider.isTrigger)
                    continue;

                if (!foundCollider)
                {
                    arenaBounds = wallCollider.bounds;
                    foundCollider = true;
                }
                else
                {
                    arenaBounds.Encapsulate(wallCollider.bounds);
                }
            }
        }

        arenaBoundsCached = foundCollider;
    }


    // Fires the current weapon at a ground point. Used by touch, mouse, and store capture mode.
    public void FireAt(Vector3 target)
    {
        var aimTurret = turret != null ? turret : transform.GetChild(0);
        aimTurret.LookAt(new Vector3(target.x, aimTurret.position.y, target.z));
        var muzzle = Instantiate(Ex, pointbullet.position, Quaternion.Euler(-90f, 0f, 0f));
        muzzle.transform.SetParent(transform);
        MusicManager.instance.GunTank();
        SpawnRound(target, Vector3.zero);
        FireOverdrive(target);
    }

    private void FireOverdrive(Vector3 target)
    {
        if (!overdriveActive || pointbullet == null)
            return;

        SpawnRound(target + transform.right * 0.72f, transform.right * 0.42f);
    }

    private void SpawnRound(Vector3 target, Vector3 spawnOffset)
    {
        var origin = pointbullet.position + spawnOffset;
        switch (typeplayer)
        {
            case PlayerType.banthang:
            {
                var projectile = Instantiate(Bullet, origin, pointbullet.rotation);
                projectile.GetComponent<Rigidbody>().linearVelocity = (target - pointbullet.position).normalized * 15f;
                break;
            }
            case PlayerType.banvong:
                (throwSimulation != null ? throwSimulation : GetComponent<ThrowSimulation>()).CallFromPlayer(target);
                break;
            case PlayerType.bandan3:
                Instantiate(Bullet3, origin, pointbullet.rotation);
                break;
            case PlayerType.bandanduoi:
            {
                var projectile = Instantiate(BulletFind, origin, pointbullet.rotation);
                projectile.GetComponent<Rigidbody>().linearVelocity = (target - pointbullet.position).normalized * 10f;
                break;
            }
        }
    }

   public int countdie = 3;
  
   public void DeadPlayer(int index)
    {
        if (countdie >= 1)
        {
            ManagerScore.instance.CurHeath++;
        }

        countdie -= index;
        ShowExtraArmor();
        TreadShredImpact.HitTaken();
        if (shieldFade != null)
            StopCoroutine(shieldFade);
        shieldFade = StartCoroutine(DelayHeath());

        if (countdie < 1 && countdie > -1)
        {
            // D-017-AC-09: destroyed means no shields left on the HUD, at once (the revive panel pauses the game).
            StopCoroutine(shieldFade);
            shieldFade = null;
            SetShields(0.15f);
            // D-020: offer a revive before the tank is lost.
            if (!TreadShredRevivePanel.TryOffer(this))
                Die();
        }
    }

    // The shield fade under way, stopped by a revive so it can never dim a shield the revive restored.
    private Coroutine shieldFade;

    // D-017-AC-10: armor beyond the drawn shields, as +N beside them.
    private Text extraArmor;

    private void ShowExtraArmor()
    {
        if (extraArmor != null)
            extraArmor.text = TreadShred.Progression.ProgressionLabels.ExtraArmor(countdie, Heart.Count);
    }

    // Lit shields on the HUD (-1 before the first hit), and the shields in the order they go out.
    private int shieldsShown = -1;
    private int[] shieldLine;

    private void SetShields(float alpha)
    {
        foreach (var heart in Heart)
            ShowShield(heart, alpha, Vector3.one);
        shieldsShown = alpha > 0.5f ? Heart.Count : 0;
    }

    private static void ShowShield(GameObject heart, bool lit) =>
        ShowShield(heart, lit ? 1f : TreadShred.Progression.ShieldRules.DimAlpha, Vector3.one);

    private static void ShowShield(GameObject heart, float alpha, Vector3 scale)
    {
        if (heart == null)
            return;
        heart.transform.localScale = scale;
        var image = heart.GetComponent<Image>();
        if (image == null)
            return;
        var color = image.color;
        color.a = alpha;
        image.color = color;
    }

    // D-020: restore the tank in place at full armor after a paid revive, with the enemy shells still in flight cleared
    // so fire aimed at the destroyed tank never hits the revived one (D-020-AC-07).
    public void Revive()
    {
        var cleared = TreadShredEnemyShells.Clear();
        if (cleared > 0)
            Debug.Log("[Revive] cleared " + cleared + " enemy shells in flight");
        countdie = missionArmorHits;
        ShowExtraArmor();
        if (shieldFade != null)
            StopCoroutine(shieldFade);
        shieldFade = null;
        SetShields(1f);
    }

    public void Die()
    {
        {
            MusicManager.instance.ExplosionTank();
            ManagerScore.instance.Rung();
            Instantiate(ExTank, pointbullet.position, Quaternion.Euler(-90, 0, 0));
            ManagerScore.instance.CaculaterScore(false);
            ManagerScore.instance.Failure();
         
            var box = playerBoxCollider != null ? playerBoxCollider : GetComponent<BoxCollider>();
            if (box != null)
                box.enabled = false;
            transform.GetChild(0).gameObject.transform.GetChild(0).GetComponent<MeshRenderer>().enabled = false;
            transform.GetChild(1).gameObject.GetComponent<MeshRenderer>().enabled = false;
            transform.GetChild(2).gameObject.GetComponent<MeshRenderer>().enabled = false;

            transform.GetChild(0).gameObject.SetActive(false);
            transform.GetChild(1).gameObject.SetActive(false);
            transform.GetChild(2).gameObject.SetActive(false);
            Destroy(gameObject, 4f);
        }
    }

   // D-017-AC-09: every shield shows the hits left at once, so a hit landing during another's pulse can never leave a
   // middle shield out alone; only the shield this hit took pulses (in real time, so a pause cannot freeze it) and dims.
   IEnumerator DelayHeath()
   {
       var line = ShieldLine();
       var lit = TreadShred.Progression.ShieldRules.Lit(countdie, line.Length);
       var before = shieldsShown < 0 ? line.Length : shieldsShown;
       shieldsShown = lit;
       var losing = lit < before ? line.Length - lit - 1 : -1;
       for (var place = 0; place < line.Length; place++)
           ShowShield(Heart[line[place]], place == losing || TreadShred.Progression.ShieldRules.IsLit(place, countdie, line.Length));
       if (losing < 0 || Heart[line[losing]] == null)
           yield break;
       var shield = Heart[line[losing]].transform;
       for (var step = 0; step < 10; step++)
       {
           yield return new WaitForSecondsRealtime(0.05f);
           shield.localScale += (step < 5 ? 0.1f : -0.1f) * new Vector3(1f, 1f, 0f);
       }
       ShowShield(Heart[line[losing]], false);
   }

   // D-017-AC-09: the shields in the order they go out, from the one beside +N (the leftmost), whatever order the
   // scene lists them in.
   private int[] ShieldLine()
   {
       if (shieldLine == null || shieldLine.Length != Heart.Count)
       {
           shieldLine = new int[Heart.Count];
           for (var i = 0; i < shieldLine.Length; i++)
               shieldLine[i] = i;
           System.Array.Sort(shieldLine, (a, b) => ShieldX(a).CompareTo(ShieldX(b)));
       }
       return shieldLine;
   }

   private float ShieldX(int index) => Heart[index] != null ? Heart[index].transform.position.x : 0f;


}
