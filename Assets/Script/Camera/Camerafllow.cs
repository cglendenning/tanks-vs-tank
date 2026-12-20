using UnityEngine;

public class Camerafllow : MonoBehaviour
{
    private const string CameraModeKey = "Camera";
    private const float MinimumFarClipPlane = 380f;
    private const float LegacyPitchDegrees = 73f;
    private const float ArenaCenterOffsetX = 0.1f;
    private const float ArenaCenterOffsetZ = 1.38f;
    private const float BasePitchDegrees = 47.5f;
    private const float PitchDepthTiltDegrees = 1.5f;
    private const float OrbitDistance = 37f;
    private const float ArenaHalfSpanX = 22f;
    private const float ArenaHalfSpanZ = 14f;
    private const float FollowOffsetX = 2.5f;
    private const float FollowOffsetZ = 2f;
    private const float MaxPositionYawDegrees = 8f;
    private const float MaxVelocityYawLeadDegrees = 1.5f;
    private const float MaxTotalYawDegrees = 9.5f;
    private const float LateralSpeedReference = 12f;
    private const float FocusSmoothRate = 3.2f;
    private const float PitchSmoothRate = 2.2f;
    private const float YawSmoothRate = 2.6f;
    private const float VelocitySmoothRate = 4f;

    public Transform target;
    public float zdistance;
    public float ydistance;

    public float speed;
    public float speedrotate;

    private bool isFixedCamera;
    private bool initialized;
    private bool hasLastTargetPosition;
    private Vector3 arenaCenter;
    private Vector3 currentFocus;
    private Vector3 basePosition;
    private Vector3 lastTargetPosition;
    private float currentPitch;
    private float currentYaw;
    private float smoothedLateralVelocity;

    private void Start()
    {
        if (target == null)
        {
            var playerObject = GameObject.Find("Player");
            if (playerObject != null)
                target = playerObject.transform;
        }

        isFixedCamera = Mathf.Approximately(PlayerPrefs.GetFloat(CameraModeKey), 1f);
        EnsureFarClipPlane();
        arenaCenter = DeriveArenaCenter(transform.position);

        if (target != null)
        {
            lastTargetPosition = target.position;
            hasLastTargetPosition = true;
        }

        ComputeDesiredRig(out currentFocus, out currentPitch, out currentYaw);
        ComputeCameraPose(currentFocus, currentPitch, currentYaw, out basePosition, out var rotation);
        transform.position = basePosition;
        transform.rotation = rotation;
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

        ComputeCameraPose(currentFocus, currentPitch, currentYaw, out basePosition, out var rotation);
        transform.position = basePosition + externalOffset;
        transform.rotation = rotation;
    }

    private void EnsureFarClipPlane()
    {
        var viewCamera = GetComponent<Camera>();
        if (viewCamera == null)
            viewCamera = Camera.main;
        if (viewCamera != null)
            viewCamera.farClipPlane = Mathf.Max(viewCamera.farClipPlane, MinimumFarClipPlane);
    }

    private static Vector3 DeriveArenaCenter(Vector3 initialCameraPosition)
    {
        var legacyLookZ = initialCameraPosition.z + initialCameraPosition.y / Mathf.Tan(LegacyPitchDegrees * Mathf.Deg2Rad);
        return new Vector3(
            initialCameraPosition.x + ArenaCenterOffsetX,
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
        if (isFixedCamera || target == null)
        {
            desiredFocus = arenaCenter;
            desiredPitch = BasePitchDegrees;
            desiredYaw = 0f;
            return;
        }

        var targetPosition = target.position;
        var normalizedX = Mathf.Clamp((targetPosition.x - arenaCenter.x) / ArenaHalfSpanX, -1f, 1f);
        var normalizedZ = Mathf.Clamp((targetPosition.z - arenaCenter.z) / ArenaHalfSpanZ, -1f, 1f);

        desiredFocus = new Vector3(
            arenaCenter.x + normalizedX * FollowOffsetX,
            0f,
            arenaCenter.z + normalizedZ * FollowOffsetZ);
        desiredPitch = BasePitchDegrees - normalizedZ * PitchDepthTiltDegrees;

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
        out Vector3 position,
        out Quaternion rotation)
    {
        rotation = Quaternion.Euler(pitchDegrees, yawDegrees, 0f);
        var forward = rotation * Vector3.forward;
        position = focus - forward * OrbitDistance;
    }

    private static float SmoothFactor(float rate, float dt)
    {
        return 1f - Mathf.Exp(-rate * dt);
    }
}
