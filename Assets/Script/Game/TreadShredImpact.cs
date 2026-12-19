using System.Collections;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

[DefaultExecutionOrder(1000)]
public sealed class TreadShredImpact : MonoBehaviour
{
    private const float ShakeAmplitude = 0.35f;
    private const int DebrisPieces = 10;
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private static TreadShredImpact instance;
    private static Mesh debrisMesh;
    private static Material debrisMaterial;
    private static MaterialPropertyBlock debrisPropertyBlock;

    private float shakeUntil;
    private float shakeDuration;
    private Vector3 appliedOffset;
    private Camera cachedCamera;
    private Transform shakenCamera;
    private RectTransform calloutOverlay;
    private Text callout;
    private Text clearCallout;
    private Coroutine calloutRoutine;
    private Coroutine clearRoutine;
    private bool frozen;
    private readonly WaitForSecondsRealtime freezeWait = new WaitForSecondsRealtime(ImpactRules.KillFreezeFrame);

    private static TreadShredImpact Ensure()
    {
        if (instance == null)
            instance = new GameObject("Tread Shred Impact").AddComponent<TreadShredImpact>();
        return instance;
    }

    public static void HitTaken()
    {
        Ensure().Shake(ImpactRules.ShakeOnHitTaken);
        if (ManagerScore.instance != null)
            ManagerScore.instance.Rung(HapticPulse.Hit);
    }

    public static void Kill(Vector3 position, GameObject tank = null, GameObject explosion = null)
    {
        var impact = Ensure();
        impact.Shake(ImpactRules.ShakeOnKill);
        if (tank != null)
            TreadShredWreck.Spawn(tank, explosion);
        else
            impact.SpawnDebris(position);
        if (!missionOver)
            impact.ShowCallout(ScoreRules.KillCallout(ScoreRules.KillValue(TreadShredProgress.Ensure().SelectedTier)));
        if (!impact.frozen)
            impact.StartCoroutine(impact.FreezeFrame());
    }

    private void Shake(float duration)
    {
        shakeDuration = duration;
        shakeUntil = Time.unscaledTime + duration;
    }

    private Transform ActiveCameraTransform()
    {
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
            cachedCamera = Camera.main;
        return cachedCamera != null ? cachedCamera.transform : null;
    }

    private void LateUpdate()
    {
        var shaking = Time.unscaledTime < shakeUntil;
        if (!shaking && appliedOffset == Vector3.zero)
            return;

        var camera = ActiveCameraTransform();
        if (shakenCamera != null && shakenCamera == camera)
            shakenCamera.position -= appliedOffset;
        appliedOffset = Vector3.zero;
        shakenCamera = camera;
        if (camera == null || !shaking)
            return;

        var strength = ShakeAmplitude * (shakeUntil - Time.unscaledTime) / shakeDuration;
        appliedOffset = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * strength;
        camera.position += appliedOffset;
    }

    private IEnumerator FreezeFrame()
    {
        frozen = true;
        var previous = Time.timeScale;
        Time.timeScale = 0f;
        freezeWait.Reset();
        yield return freezeWait;
        if (Time.timeScale == 0f)
            Time.timeScale = previous;
        frozen = false;
    }

    private static Mesh DebrisMesh()
    {
        if (debrisMesh != null)
            return debrisMesh;
        const float h = 0.5f;
        debrisMesh = new Mesh
        {
            name = "DebrisCube",
            vertices = new[]
            {
                new Vector3(-h, -h,  h), new Vector3( h, -h,  h), new Vector3( h,  h,  h), new Vector3(-h,  h,  h),
                new Vector3( h, -h, -h), new Vector3(-h, -h, -h), new Vector3(-h,  h, -h), new Vector3( h,  h, -h),
                new Vector3(-h,  h,  h), new Vector3( h,  h,  h), new Vector3( h,  h, -h), new Vector3(-h,  h, -h),
                new Vector3(-h, -h, -h), new Vector3( h, -h, -h), new Vector3( h, -h,  h), new Vector3(-h, -h,  h),
                new Vector3(-h, -h, -h), new Vector3(-h, -h,  h), new Vector3(-h,  h,  h), new Vector3(-h,  h, -h),
                new Vector3( h, -h,  h), new Vector3( h, -h, -h), new Vector3( h,  h, -h), new Vector3( h,  h,  h)
            },
            normals = new[]
            {
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
                Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                Vector3.down, Vector3.down, Vector3.down, Vector3.down,
                Vector3.left, Vector3.left, Vector3.left, Vector3.left,
                Vector3.right, Vector3.right, Vector3.right, Vector3.right
            },
            triangles = new[]
            {
                 0,  1,  2,  0,  2,  3,
                 4,  5,  6,  4,  6,  7,
                 8,  9, 10,  8, 10, 11,
                12, 13, 14, 12, 14, 15,
                16, 17, 18, 16, 18, 19,
                20, 21, 22, 20, 22, 23
            }
        };
        debrisMesh.RecalculateBounds();
        return debrisMesh;
    }

    private static Material DebrisMaterial()
    {
        if (debrisMaterial != null)
            return debrisMaterial;
        var shader = Shader.Find("TreadShred/SparkUnlit") ?? Shader.Find("Standard");
        debrisMaterial = new Material(shader) { color = Color.white, enableInstancing = true };
        return debrisMaterial;
    }

    private void SpawnDebris(Vector3 position)
    {
        var mesh = DebrisMesh();
        var material = DebrisMaterial();
        if (debrisPropertyBlock == null)
            debrisPropertyBlock = new MaterialPropertyBlock();
        var dark = new Color(0.08f, 0.08f, 0.08f);
        var hot = new Color(1f, 0.36f, 0.08f);
        for (var i = 0; i < DebrisPieces; i++)
        {
            var piece = new GameObject("DebrisPiece");
            piece.transform.position = position + Random.insideUnitSphere * 0.4f + Vector3.up * 0.5f;
            piece.transform.localScale = Vector3.one * Random.Range(0.12f, 0.3f);
            piece.transform.rotation = Random.rotation;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            debrisPropertyBlock.Clear();
            debrisPropertyBlock.SetColor(ColorId, Color.Lerp(dark, hot, Random.value * 0.4f));
            renderer.SetPropertyBlock(debrisPropertyBlock);
            var body = piece.AddComponent<Rigidbody>();
            body.AddExplosionForce(9f, position, 3f, 1.5f, ForceMode.Impulse);
            body.AddTorque(Random.insideUnitSphere * 8f, ForceMode.Impulse);
            Destroy(piece, 2.5f);
        }
    }

    private static bool missionOver;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ResetEachMission()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => missionOver = false;
    }

    public static void MissionOver()
    {
        missionOver = true;
        var impact = Ensure();
        HideLine(impact.callout);
        HideLine(impact.clearCallout);
        if (impact.calloutRoutine != null)
            impact.StopCoroutine(impact.calloutRoutine);
        if (impact.clearRoutine != null)
            impact.StopCoroutine(impact.clearRoutine);
    }

    private static void HideLine(Text line)
    {
        if (line != null)
            line.color = new Color(line.color.r, line.color.g, line.color.b, 0f);
    }

    public static void MissionClear(int points)
    {
        var impact = Ensure();
        impact.clearCallout = impact.CalloutLine(impact.clearCallout, 190f, 64);
        if (impact.clearRoutine != null)
            impact.StopCoroutine(impact.clearRoutine);
        impact.clearRoutine = impact.StartCoroutine(impact.FadeCallout(impact.clearCallout, ScoreRules.ClearCallout(points)));
    }

    private void ShowCallout(string message)
    {
        callout = CalloutLine(callout, 300f, 84);
        if (calloutRoutine != null)
            StopCoroutine(calloutRoutine);
        calloutRoutine = StartCoroutine(FadeCallout(callout, message));
    }

    private Text CalloutLine(Text existing, float y, int size)
    {
        if (existing != null)
            return existing;
        if (calloutOverlay == null)
            calloutOverlay = TreadShredUi.CreateOverlay("Impact Callout", 90, receivesTaps: false, parent: transform);
        var line = TreadShredUi.CreateText(string.Empty, calloutOverlay, new Vector2(0f, y), new Vector2(1500f, 110f), size,
            TreadShredUi.FindFont(GameObject.Find("Canvas")));
        var outline = line.gameObject.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(4f, -4f);
        return line;
    }

    private IEnumerator FadeCallout(Text line, string message)
    {
        line.text = message;
        var elapsed = 0f;
        while (elapsed < ImpactRules.KillCallout)
        {
            var color = TreadShredUi.TitleColor;
            color.a = 1f - elapsed / ImpactRules.KillCallout;
            line.color = color;
            line.transform.localScale = Vector3.one * (1.15f - 0.15f * Mathf.Min(1f, elapsed * 6f));
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        line.color = Color.clear;
    }
}
