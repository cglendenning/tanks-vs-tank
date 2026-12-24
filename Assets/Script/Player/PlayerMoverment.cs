using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PlayerMoverment : MonoBehaviour
{
    private const float RecoilDuration = 0.16f;
    private const float TurretRecoilDistance = 0.22f;
    private const float BodyRecoilDistance = 0.08f;

    public static PlayerMoverment instance;

    private Vector3 _movment;
    public float Speed;

    Rigidbody _playerRigidbody;
    private Transform turret;
    private Transform body;
    private Vector3 turretRestLocalPosition;
    private Vector3 bodyRestLocalPosition;
    private bool restPositionsCached;
    private Vector3 recoilDirectionLocal;
    private float recoilRemaining;
    private BoxCollider playerBoxCollider;
    private Collider playerCollider;
    private ThrowSimulation throwSimulation;

    [SerializeField] private bool enforceArenaBounds = true;
    [SerializeField] private float arenaBoundaryInset = 0.05f;
    private bool arenaBoundsCached;
    private Bounds arenaBounds;

    public Joystick joystick;

    Camera viewCamera;

    public GameObject Bullet;
    public Transform pointbullet;
    public GameObject Bullet3;
    public GameObject BulletFind;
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

    private PlayerType missionType;
    public TreadShred.Progression.Weapon MissionWeapon => (TreadShred.Progression.Weapon)(int)missionType;
    public TreadShred.Progression.Weapon WeaponInHand => (TreadShred.Progression.Weapon)(int)typeplayer;

    public void Rent(TreadShred.Progression.Weapon weapon)
    {
        typeplayer = (PlayerType)(int)weapon;
        TreadShredWeaponToggle.Refresh();
    }

    public void SelectWeapon(TreadShred.Progression.Weapon weapon)
    {
        if (weapon == TreadShred.Progression.Weapon.Cannon || weapon == MissionWeapon
            || TreadShredProgress.Ensure().Progression.RentalLeft(weapon) > 0)
            typeplayer = (PlayerType)(int)weapon;
    }

    void Start()
    {
        instance = this;
        TreadShredTankLook.Apply(gameObject);
        _playerRigidbody = GetComponent<Rigidbody>();
        turret = transform.childCount > 0 ? transform.GetChild(0) : null;
        body = transform.childCount > 1 ? transform.GetChild(1) : null;
        CacheRestPositions();
        playerBoxCollider = GetComponent<BoxCollider>();
        playerCollider = GetComponent<Collider>();
        throwSimulation = GetComponent<ThrowSimulation>();
        if (_playerRigidbody != null)
        {
            _playerRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _playerRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        }
        CacheArenaBounds();
        viewCamera = Camera.main;
        isMobilePlatform = Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;
        canbullet = true;
        var progress = TreadShredProgress.Ensure();
        var loadout = TreadShredBoosts.Current.ConsumeForMission(progress.ArmorHits);
        countdie = loadout.ArmorHits;
        missionArmorHits = loadout.ArmorHits;
        var firstPlay = TreadShredFirstMinute.BeginMission(TreadShredProgress.CurrentMission());
        TreadShredAskFreeStart.BeginMission();
        overdriveActive = loadout.RoundsPerTap > 1 || firstPlay;
        var hudFont = TreadShredUi.FindFont(GameObject.Find("Canvas"));
        if (overdriveActive)
            TreadShredOverdriveBadge.Show(hudFont);
        TreadShredOverdriveBadge.ShowUpgrades(hudFont, TreadShred.Progression.ProgressionLabels.ActiveUpgrades(progress.Progression.Level));
        extraArmor = TreadShredExtraArmor.Attach(Heart, hudFont);
        ShowExtraArmor();
        if (firstPlay)
        {
            var font = hudFont;
            TreadShredFireHint.Show(font, transform);
            TreadShredFirstMinuteCues.Show(font, joystick);
        }
        Speed *= progress.SpeedMultiplier;
        TreadShredGround.Apply(TreadShredProgress.CurrentMission());
        missionType = typeplayer;
        var nativeWeapon = MissionWeapon;
        progress.Progression.WeaponUsed(nativeWeapon);
        typeplayer = (PlayerType)(int)progress.Progression.StartingWeapon(nativeWeapon);
        TreadShredWeaponToggle.Attach(this, MissionWeapon, hudFont);
        TreadShredMissionLabel.Show(hudFont);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
        BulletEnemy.ClearCachedPlayer(gameObject);
    }

    private void CacheRestPositions()
    {
        if (restPositionsCached)
            return;
        if (turret == null && transform.childCount > 0)
            turret = transform.GetChild(0);
        if (body == null && transform.childCount > 1)
            body = transform.GetChild(1);
        if (turret != null)
            turretRestLocalPosition = turret.localPosition;
        if (body != null)
            bodyRestLocalPosition = body.localPosition;
        restPositionsCached = true;
    }

    private void TriggerRecoil(Vector3 fireForward)
    {
        CacheRestPositions();
        var backWorld = new Vector3(-fireForward.x, 0f, -fireForward.z);
        if (backWorld.sqrMagnitude < 0.0001f)
            return;
        recoilDirectionLocal = transform.InverseTransformVector(backWorld.normalized);
        recoilDirectionLocal.y = 0f;
        recoilRemaining = RecoilDuration;
        ApplyRecoilOffset(1f);
    }

    private void UpdateRecoil()
    {
        if (recoilRemaining <= 0f)
            return;
        recoilRemaining -= Time.deltaTime;
        if (recoilRemaining <= 0f)
        {
            recoilRemaining = 0f;
            ApplyRecoilOffset(0f);
            return;
        }
        var ratio = recoilRemaining / RecoilDuration;
        ApplyRecoilOffset(ratio * ratio);
    }

    private void ApplyRecoilOffset(float factor)
    {
        if (turret != null)
            turret.localPosition = turretRestLocalPosition + recoilDirectionLocal * (TurretRecoilDistance * factor);
        if (body != null)
            body.localPosition = bodyRestLocalPosition + recoilDirectionLocal * (BodyRecoilDistance * factor);
    }

    public bool isstop;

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

    public float timercountup;
    public int countbullet = 0;
    bool canbullet;
    private bool overdriveActive;
    private bool isMobilePlatform;
    private int missionArmorHits;
    public Vector3 Velocity { get; private set; }
    private Vector3 lastPosition;
    private bool moved;

    void Update()
    {
        UpdateRecoil();
        var now = transform.position;
        if (moved && Time.deltaTime > 0f)
            Velocity = (now - lastPosition) / Time.deltaTime;
        lastPosition = now;
        moved = true;

        if (canbullet == false)
        {
            timercountup += Time.deltaTime;
            if (timercountup > (isMobilePlatform ? 0.5f : 1f))
            {
                timercountup = 0f;
                canbullet = true;
            }
        }

        if (isMobilePlatform)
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
                    }
                }
            }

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
            ManagerScore.instance.CurCountbullet++;
            if (checkUiAfterGate && EventSystem.current.IsPointerOverGameObject())
                return;

            var cam = viewCamera != null ? viewCamera : Camera.main;
            Ray ray = cam.ScreenPointToRay(screenPosition);
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (groundPlane.Raycast(ray, out var rayDistance))
                FireAt(ray.GetPoint(rayDistance));
        }
        else
        {
            canbullet = false;
            countbullet = 0;
        }
    }

    bool countTimeButtonUp;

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
            var skin = Mathf.Max(Physics.defaultContactOffset * 2f, 0.01f);
            var travel = Mathf.Max(0f, wallHit.distance - skin);
            var safeMovement = direction * Mathf.Min(distance, travel);
            var remainingMovement = _movment - safeMovement;
            _movment = safeMovement + Vector3.ProjectOnPlane(remainingMovement, wallHit.normal);
        }

        var nextPosition = _playerRigidbody.position + _movment;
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

    public void FireAt(Vector3 target)
    {
        CacheRestPositions();
        ApplyRecoilOffset(0f);
        var aimTurret = turret != null ? turret : transform.GetChild(0);
        aimTurret.LookAt(new Vector3(target.x, aimTurret.position.y, target.z));
        if (pointbullet != null)
            TreadShredExplosions.PlayMuzzleBlast(pointbullet.position, aimTurret.forward);
        MusicManager.instance.GunTank();
        SpawnRound(target, Vector3.zero);
        FireOverdrive(target);
        TriggerRecoil(aimTurret.forward);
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
                var velocity = (target - pointbullet.position).normalized * 15f;
                var pooled = ProjectileImpact.AcquireShell(Bullet, origin, pointbullet.rotation);
                if (pooled != null)
                {
                    if (pooled.Body != null)
                        pooled.Body.linearVelocity = velocity;
                    pooled.NotifyLaunched();
                }
                break;
            }
            case PlayerType.banvong:
                (throwSimulation != null ? throwSimulation : GetComponent<ThrowSimulation>()).CallFromPlayer(target);
                break;
            case PlayerType.bandan3:
                ProjectileImpact.AcquireShell(Bullet3, origin, pointbullet.rotation);
                break;
            case PlayerType.bandanduoi:
            {
                var velocity = (target - pointbullet.position).normalized * 10f;
                var pooled = ProjectileImpact.AcquireShell(BulletFind, origin, pointbullet.rotation);
                if (pooled != null)
                {
                    if (pooled.Body != null)
                        pooled.Body.linearVelocity = velocity;
                    pooled.NotifyLaunched();
                }
                break;
            }
        }
    }

    public int countdie = 3;
    private bool dyingSequenceRunning;
    private bool deathExplosionPlayed;

    public void DeadPlayer(int index)
    {
        if (dyingSequenceRunning)
            return;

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
            dyingSequenceRunning = true;
            StopCoroutine(shieldFade);
            shieldFade = null;
            SetShields(0.15f);
            // D-020: offer a revive before the tank is lost.
            if (Application.isBatchMode)
            {
                if (!TreadShredRevivePanel.TryOffer(this))
                    Die();
            }
            else
            {
                StartCoroutine(DramaticDeathThenOfferRevive());
            }
        }
    }

    private void SetTankVisualsVisible(bool visible)
    {
        for (var i = 0; i < 3 && i < transform.childCount; i++)
            transform.GetChild(i).gameObject.SetActive(visible);
    }

    private System.Collections.IEnumerator DramaticDeathThenOfferRevive()
    {
        deathExplosionPlayed = true;
        var box = playerBoxCollider != null ? playerBoxCollider : GetComponent<BoxCollider>();
        if (box != null)
            box.enabled = false;
        var body = GetComponent<Rigidbody>();
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        SetTankVisualsVisible(false);

        if (MusicManager.instance != null)
            MusicManager.instance.ExplosionTank();
        if (ManagerScore.instance != null)
            ManagerScore.instance.Rung(TreadShred.Progression.HapticPulse.Kill);
        TreadShredExplosions.PlayTankExplosion(transform.position, 3.2f);

        Time.timeScale = 0.35f;
        yield return new WaitForSecondsRealtime(0.28f);
        Time.timeScale = 0.7f;
        yield return new WaitForSecondsRealtime(0.32f);
        Time.timeScale = 1f;
        yield return new WaitForSecondsRealtime(0.85f);

        if (!TreadShredRevivePanel.TryOffer(this))
            Die();
    }

    private Coroutine shieldFade;
    private Text extraArmor;

    private void ShowExtraArmor()
    {
        if (extraArmor != null)
            extraArmor.text = TreadShred.Progression.ProgressionLabels.ExtraArmor(countdie, Heart.Count);
    }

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

    public void Revive()
    {
        countdie = missionArmorHits;
        ShowExtraArmor();
        dyingSequenceRunning = false;
        deathExplosionPlayed = false;
        var box = playerBoxCollider != null ? playerBoxCollider : GetComponent<BoxCollider>();
        if (box != null)
            box.enabled = true;
        SetTankVisualsVisible(true);
        var cleared = TreadShredEnemyShells.Clear();
        if (cleared > 0)
            Debug.Log("[Revive] cleared " + cleared + " enemy shells in flight");
        if (shieldFade != null)
            StopCoroutine(shieldFade);
        shieldFade = null;
        SetShields(1f);
    }

    public void Die()
    {
        if (!deathExplosionPlayed)
        {
            MusicManager.instance.ExplosionTank();
            ManagerScore.instance.Rung();
            TreadShredExplosions.PlayTankExplosion(transform.position, 3.2f);
        }
        ManagerScore.instance.CaculaterScore(false);
        ManagerScore.instance.Failure();

        var box = playerBoxCollider != null ? playerBoxCollider : GetComponent<BoxCollider>();
        if (box != null)
            box.enabled = false;
        SetTankVisualsVisible(false);
        Destroy(gameObject, 4f);
    }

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
            var waitUntil = Time.realtimeSinceStartup + 0.05f;
            while (Time.realtimeSinceStartup < waitUntil)
                yield return null;
            shield.localScale += (step < 5 ? 0.1f : -0.1f) * new Vector3(1f, 1f, 0f);
        }
        ShowShield(Heart[line[losing]], false);
    }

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
