using System.Collections;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

[DefaultExecutionOrder(1000)]
public sealed class TreadShredImpact : MonoBehaviour
{
    private const float ShakeAmplitude = 0.35f;
    private const float HitKickAmplitude = 0.28f;
    private const float KillKickAmplitude = 0.44f;
    private const float HitVignetteDuration = 0.26f;
    private const float KillVignetteDuration = 0.22f;
    private const int DebrisPieces = 10;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly Color HitVignetteColor = new Color(1f, 0.22f, 0.04f, 0.62f);
    private static readonly Color KillVignetteColor = new Color(1f, 0.52f, 0.08f, 0.36f);

    private static TreadShredImpact instance;
    private static Mesh debrisMesh;
    private static Material debrisMaterial;
    private static MaterialPropertyBlock debrisPropertyBlock;
    private static Texture2D vignetteTexture;
    private static bool quitHookRegistered;

    private float shakeUntil;
    private float shakeDuration;
    private float kickAmplitude;
    private Vector3 kickDirection;
    private Vector3 appliedOffset;
    private Camera cachedCamera;
    private Transform shakenCamera;
    private RectTransform calloutOverlay;
    private RawImage vignetteImage;
    private Color vignetteColor;
    private float vignetteDuration;
    private float vignetteRemaining;
    private bool vignetteActive;
    private Text callout;
    private Text clearCallout;
    private Coroutine calloutRoutine;
    private Coroutine clearRoutine;
    private bool frozen;
    private readonly WaitForSecondsRealtime freezeWait = new WaitForSecondsRealtime(ImpactRules.KillFreezeFrame);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        debrisMesh = null;
        debrisMaterial = null;
        debrisPropertyBlock = null;
        vignetteTexture = null;
        quitHookRegistered = false;
        missionOver = false;
    }

    private static TreadShredImpact Ensure()
    {
        if (instance == null)
            instance = new GameObject("Tread Shred Impact").AddComponent<TreadShredImpact>();
        return instance;
    }

    public static void HitTaken()
    {
        var impact = Ensure();
        var angle = Random.Range(0f, Mathf.PI * 2f);
        impact.Shake(ImpactRules.ShakeOnHitTaken, HitKickAmplitude, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)));
        impact.FlashVignette(HitVignetteColor, HitVignetteDuration);
        if (ManagerScore.instance != null)
            ManagerScore.instance.Rung(HapticPulse.Hit);
    }

    public static void Kill(Vector3 position, GameObject tank = null, GameObject explosion = null)
    {
        var impact = Ensure();
        impact.Shake(ImpactRules.ShakeOnKill, KillKickAmplitude, impact.BlastKickDirection(position));
        impact.FlashVignette(KillVignetteColor, KillVignetteDuration);
        if (tank != null)
        {
            TreadShredWreck.Spawn(tank, explosion);
        }
        else
        {
            TreadShredExplosions.PlayTankExplosion(position, 2.2f);
            impact.SpawnDebris(position);
        }
        if (!missionOver)
            impact.ShowCallout(ScoreRules.KillCallout(ScoreRules.KillValue(TreadShredProgress.Ensure().SelectedTier)));
        if (!impact.frozen)
            impact.StartCoroutine(impact.FreezeFrame());
    }

    private Vector3 BlastKickDirection(Vector3 blastPosition)
    {
        var reference = Vector3.zero;
        var hasReference = false;
        if (PlayerMoverment.instance != null)
        {
            reference = PlayerMoverment.instance.transform.position;
            hasReference = true;
        }
        else
        {
            var cam = ActiveCameraTransform();
            if (cam != null)
            {
                reference = cam.position;
                hasReference = true;
            }
        }
        if (hasReference)
        {
            var away = new Vector3(reference.x - blastPosition.x, 0f, reference.z - blastPosition.z);
            if (away.sqrMagnitude > 0.001f)
                return away.normalized;
        }
        var angle = Random.Range(0f, Mathf.PI * 2f);
        return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
    }

    private void Shake(float duration, float kick, Vector3 direction)
    {
        shakeDuration = duration;
        shakeUntil = Time.unscaledTime + duration;
        kickAmplitude = kick;
        kickDirection = direction;
    }

    private void FlashVignette(Color color, float duration)
    {
        var image = EnsureVignette();
        if (image == null)
            return;
        vignetteColor = color;
        vignetteDuration = duration;
        vignetteRemaining = duration;
        vignetteActive = true;
        image.color = color;
        image.enabled = true;
    }

    private RawImage EnsureVignette()
    {
        if (vignetteImage != null)
            return vignetteImage;
        if (calloutOverlay == null)
            calloutOverlay = TreadShredUi.CreateOverlay("Impact Callout", 90, receivesTaps: false, parent: transform);
        var go = new GameObject("Impact Vignette", typeof(RectTransform), typeof(RawImage));
        var rect = (RectTransform)go.transform;
        rect.SetParent(calloutOverlay, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        vignetteImage = go.GetComponent<RawImage>();
        vignetteImage.texture = VignetteTexture();
        vignetteImage.raycastTarget = false;
        vignetteImage.color = Color.clear;
        vignetteImage.enabled = false;
        return vignetteImage;
    }

    private static Texture2D VignetteTexture()
    {
        if (vignetteTexture != null)
            return vignetteTexture;
        if (!quitHookRegistered)
        {
            quitHookRegistered = true;
            Application.quitting += DisposeVignetteTexture;
        }
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "TreadShredImpactVignette",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[size * size];
        var half = size * 0.5f;
        for (var y = 0; y < size; y++)
        {
            var ny = (y + 0.5f - half) / half;
            for (var x = 0; x < size; x++)
            {
                var nx = (x + 0.5f - half) / half;
                var r = Mathf.Sqrt(nx * nx + ny * ny);
                var edge = Mathf.Clamp01((r - 0.56f) / 0.72f);
                var alpha = Mathf.Pow(edge, 1.85f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        vignetteTexture = tex;
        return vignetteTexture;
    }

    private static void DisposeVignetteTexture()
    {
        if (vignetteTexture == null)
            return;
        Destroy(vignetteTexture);
        vignetteTexture = null;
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
        if (!shaking && appliedOffset == Vector3.zero && !vignetteActive)
            return;

        if (vignetteActive)
        {
            vignetteRemaining -= Time.unscaledDeltaTime;
            if (vignetteRemaining <= 0f || vignetteImage == null)
            {
                vignetteActive = false;
                vignetteRemaining = 0f;
                if (vignetteImage != null)
                {
                    vignetteImage.color = Color.clear;
                    vignetteImage.enabled = false;
                }
            }
            else
            {
                var ratio = vignetteRemaining / vignetteDuration;
                var color = vignetteColor;
                color.a = vignetteColor.a * ratio * ratio;
                vignetteImage.color = color;
            }
        }

        if (!shaking && appliedOffset == Vector3.zero)
            return;

        var camera = ActiveCameraTransform();
        if (shakenCamera != null && shakenCamera == camera)
            shakenCamera.position -= appliedOffset;
        appliedOffset = Vector3.zero;
        shakenCamera = camera;
        if (camera == null || !shaking)
            return;

        var remain = Mathf.Clamp01((shakeUntil - Time.unscaledTime) / shakeDuration);
        var tremor = ShakeAmplitude * remain;
        var kick = kickAmplitude * remain * remain;
        appliedOffset = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * tremor + kickDirection * kick;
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
        impact.vignetteActive = false;
        impact.vignetteRemaining = 0f;
        if (impact.vignetteImage != null)
        {
            impact.vignetteImage.color = Color.clear;
            impact.vignetteImage.enabled = false;
        }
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
