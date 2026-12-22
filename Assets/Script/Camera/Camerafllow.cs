using UnityEngine;

public class Camerafllow : MonoBehaviour
{
    public const string CameraViewKey = "CameraView";
    public const int HorizonView = 0;
    public const int AngledView = 1;
    public const int ClassicView = 2;
    public const int ViewCount = 3;

    private const string CameraModeKey = "Camera";
    private const float MinimumFarClipPlane = 440f;
    private const float TargetVerticalFov = 60f;
    private const float LegacyPitchDegrees = 73f;
    private const float ArenaCenterOffsetX = 0.1f;
    private const float ArenaCenterOffsetZ = 1.38f;
    private const float BasePitchDegrees = 20.5f;
    private const float AngledPitchDegrees = 47.5f;
    private const float PitchDepthTiltDegrees = 1.1f;
    private const float AngledPitchDepthTiltDegrees = 1.5f;
    private const float BaseOrbitDistance = 38.5f;
    private const float AngledOrbitDistance = 37f;
    private const float FocusHorizonBiasZ = 4.2f;
    private const float ReferenceAspect = 1.65f;
    private const float ArenaHalfSpanX = 22f;
    private const float ArenaHalfSpanZ = 14f;
    private const float FollowOffsetX = 2.4f;
    private const float FollowOffsetZ = 1.8f;
    private const float MaxPositionYawDegrees = 8.5f;
    private const float MaxVelocityYawLeadDegrees = 1.5f;
    private const float MaxTotalYawDegrees = 10f;
    private const float LateralSpeedReference = 12f;
    private const float FocusSmoothRate = 3.2f;
    private const float PitchSmoothRate = 2.2f;
    private const float YawSmoothRate = 2.6f;
    private const float VelocitySmoothRate = 4f;

    public Transform target;

    private static Camerafllow activeInstance;

    private Camera cachedViewCamera;
    private float defaultCameraFov;
    private Vector3 initialCameraPosition;
    private Quaternion initialCameraRotation;
    private bool isFixedCamera;
    private bool initialized;
    private bool hasLastTargetPosition;
    private int currentView;
    private Vector3 arenaCenter;
    private Vector3 currentFocus;
    private Vector3 basePosition;
    private Vector3 lastTargetPosition;
    private float currentPitch;
    private float currentYaw;
    private float smoothedLateralVelocity;

    public static int SavedView
    {
        get
        {
            var raw = PlayerPrefs.GetInt(CameraViewKey, HorizonView);
            return raw < HorizonView || raw >= ViewCount ? HorizonView : raw;
        }
    }

    public static string ViewLabel(int view)
    {
        switch (view)
        {
            case AngledView:
                return "ANGLED";
            case ClassicView:
                return "CLASSIC";
            default:
                return "HORIZON";
        }
    }

    public static void SetSavedView(int view)
    {
        var normalized = ((view % ViewCount) + ViewCount) % ViewCount;
        PlayerPrefs.SetInt(CameraViewKey, normalized);
        PlayerPrefs.Save();
        if (activeInstance != null)
            activeInstance.ApplyViewImmediate(normalized);
    }

    public static void CycleSavedView()
    {
        SetSavedView((SavedView + 1) % ViewCount);
    }

    private void OnEnable()
    {
        activeInstance = this;
    }

    private void OnDisable()
    {
        if (activeInstance == this)
            activeInstance = null;
    }

    private void Start()
    {
        if (target == null)
        {
            var playerObject = GameObject.Find("Player");
            if (playerObject != null)
                target = playerObject.transform;
        }

        initialCameraPosition = transform.position;
        initialCameraRotation = transform.rotation;
        isFixedCamera = Mathf.Approximately(PlayerPrefs.GetFloat(CameraModeKey), 1f);
        EnsureFarClipPlane();
        arenaCenter = DeriveArenaCenter(initialCameraPosition);

        if (target != null)
        {
            lastTargetPosition = target.position;
            hasLastTargetPosition = true;
        }

        ApplyViewImmediate(SavedView);
        initialized = true;
    }

    private void LateUpdate()
    {
        if (!initialized || isFixedCamera)
            return;

        var dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        var externalOffset = transform.position - basePosition;
        UpdateLateralVelocity(dt);
        ComputeDesiredRig(out var desiredFocus, out var desiredPitch, out var desiredYaw);

        currentFocus = Vector3.Lerp(currentFocus, desiredFocus, SmoothFactor(FocusSmoothRate, dt));
        currentPitch = Mathf.Lerp(currentPitch, desiredPitch, SmoothFactor(PitchSmoothRate, dt));
        currentYaw = Mathf.Lerp(currentYaw, desiredYaw, SmoothFactor(YawSmoothRate, dt));

        ComputeCameraPose(currentFocus, currentPitch, currentYaw, ResolveOrbitDistance(), out basePosition, out var rotation);
        transform.position = basePosition + externalOffset;
        transform.rotation = rotation;
    }

    private void ApplyViewImmediate(int view)
    {
        currentView = view;
        ApplyCameraFov();
        ComputeDesiredRig(out currentFocus, out currentPitch, out currentYaw);
        ComputeCameraPose(currentFocus, currentPitch, currentYaw, ResolveOrbitDistance(), out basePosition, out var rotation);
        transform.position = basePosition;
        transform.rotation = rotation;
    }

    private void EnsureFarClipPlane()
    {
        cachedViewCamera = GetComponent<Camera>();
        if (cachedViewCamera == null)
            cachedViewCamera = Camera.main;
        if (cachedViewCamera != null)
        {
            defaultCameraFov = cachedViewCamera.fieldOfView;
            cachedViewCamera.farClipPlane = Mathf.Max(cachedViewCamera.farClipPlane, MinimumFarClipPlane);
        }
    }

    private void ApplyCameraFov()
    {
        if (cachedViewCamera == null)
            return;
        cachedViewCamera.fieldOfView = currentView == HorizonView
            ? Mathf.Max(defaultCameraFov, TargetVerticalFov)
            : defaultCameraFov;
    }

    private float ResolveOrbitDistance()
    {
        if (currentView == ClassicView)
            return Vector3.Distance(initialCameraPosition, arenaCenter);
        if (currentView == AngledView)
            return AngledOrbitDistance;
        if (cachedViewCamera == null)
            return BaseOrbitDistance;
        var aspect = cachedViewCamera.aspect;
        if (aspect <= 0.1f || aspect >= ReferenceAspect)
            return BaseOrbitDistance;
        var scale = Mathf.Clamp(ReferenceAspect / aspect, 1f, 1.24f);
        return BaseOrbitDistance * scale;
    }

    private static Vector3 DeriveArenaCenter(Vector3 initialCameraPos)
    {
        var legacyLookZ = initialCameraPos.z + initialCameraPos.y / Mathf.Tan(LegacyPitchDegrees * Mathf.Deg2Rad);
        return new Vector3(
            initialCameraPos.x + ArenaCenterOffsetX,
            0f,
            legacyLookZ + ArenaCenterOffsetZ);
    }

    private void UpdateLateralVelocity(float dt)
    {
        var rawVelocity = 0f;
        if (target != null)
        {
            var currentTargetPosition = target.position;
            if (hasLastTargetPosition)
                rawVelocity = (currentTargetPosition.x - lastTargetPosition.x) / dt;
            lastTargetPosition = currentTargetPosition;
            hasLastTargetPosition = true;
        }
        else
        {
            hasLastTargetPosition = false;
        }

        smoothedLateralVelocity = Mathf.Lerp(smoothedLateralVelocity, rawVelocity, SmoothFactor(VelocitySmoothRate, dt));
    }

    private void ComputeDesiredRig(out Vector3 desiredFocus, out float desiredPitch, out float desiredYaw)
    {
        var basePitch = currentView == ClassicView
            ? LegacyPitchDegrees
            : currentView == AngledView
                ? AngledPitchDegrees
                : BasePitchDegrees;
        var horizonBias = currentView == HorizonView ? FocusHorizonBiasZ : 0f;

        if (isFixedCamera || target == null)
        {
            desiredFocus = new Vector3(arenaCenter.x, 0f, arenaCenter.z + horizonBias);
            desiredPitch = basePitch;
            desiredYaw = 0f;
            return;
        }

        var targetPosition = target.position;
        var normalizedX = Mathf.Clamp((targetPosition.x - arenaCenter.x) / ArenaHalfSpanX, -1f, 1f);
        var normalizedZ = Mathf.Clamp((targetPosition.z - arenaCenter.z) / ArenaHalfSpanZ, -1f, 1f);

        desiredFocus = new Vector3(
            arenaCenter.x + normalizedX * FollowOffsetX,
            0f,
            arenaCenter.z + horizonBias + normalizedZ * FollowOffsetZ);

        if (currentView == ClassicView)
        {
            desiredPitch = LegacyPitchDegrees;
            desiredYaw = 0f;
            return;
        }

        var depthTilt = currentView == AngledView ? AngledPitchDepthTiltDegrees : PitchDepthTiltDegrees;
        desiredPitch = basePitch - normalizedZ * depthTilt;

        var velocityNormalized = Mathf.Clamp(smoothedLateralVelocity / LateralSpeedReference, -1f, 1f);
        desiredYaw = Mathf.Clamp(
            -normalizedX * MaxPositionYawDegrees - velocityNormalized * MaxVelocityYawLeadDegrees,
            -MaxTotalYawDegrees,
            MaxTotalYawDegrees);
    }

    private static void ComputeCameraPose(
        Vector3 focus,
        float pitchDegrees,
        float yawDegrees,
        float orbitDistance,
        out Vector3 position,
        out Quaternion rotation)
    {
        rotation = Quaternion.Euler(pitchDegrees, yawDegrees, 0f);
        var forward = rotation * Vector3.forward;
        position = focus - forward * orbitDistance;
    }

    private static float SmoothFactor(float rate, float dt)
    {
        return 1f - Mathf.Exp(-rate * dt);
    }
}
