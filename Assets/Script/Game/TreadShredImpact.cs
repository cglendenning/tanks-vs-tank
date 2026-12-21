using TreadShred.Progression;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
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
    private static Material debrisMaterial;
    private static MaterialPropertyBlock debrisPropertyBlock;
    private static Texture2D vignetteTexture;
    private static bool quitHookRegistered;
    private static bool sceneHookRegistered;
    private static bool missionOver;

    private struct CalloutFade
    {
        public Text Line;
        public float Elapsed;
        public int StartFrame;
        public bool Active;
    }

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
    private CalloutFade killCalloutFade;
    private CalloutFade clearCalloutFade;
    private bool frozen;
    private float freezeRemaining;
    private float preFreezeTimeScale;
    private int freezeStartFrame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Application.quitting -= DisposeSharedAssets;
        sceneHookRegistered = false;
        quitHookRegistered = false;
        instance = null;
        debrisMaterial = null;
        debrisPropertyBlock = null;
        vignetteTexture = null;
        missionOver = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ResetEachMission()
    {
        if (sceneHookRegistered)
            return;
        sceneHookRegistered = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        missionOver = false;
    }

    public static void Prewarm()
    {
        VignetteTexture();
        TreadShredPrimitives.UnitCube();
        DebrisMaterial();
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
            impact.StartFreezeFrame();
    }

    private void StartFreezeFrame()
    {
        frozen = true;
        preFreezeTimeScale = Time.timeScale;
        freezeRemaining = ImpactRules.KillFreezeFrame;
        freezeStartFrame = Time.frameCount;
        Time.timeScale = 0f;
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

    private static void RegisterQuitHook()
    {
        if (quitHookRegistered)
            return;
        quitHookRegistered = true;
        Application.quitting += DisposeSharedAssets;
    }

    private static Texture2D VignetteTexture()
    {
        if (vignetteTexture != null)
            return vignetteTexture;
        RegisterQuitHook();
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

    private static void DisposeSharedAssets()
    {
        if (vignetteTexture != null)
        {
            Destroy(vignetteTexture);
            vignetteTexture = null;
        }
        if (debrisMaterial != null)
        {
            Destroy(debrisMaterial);
            debrisMaterial = null;
        }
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
        if (!shaking && appliedOffset == Vector3.zero && !vignetteActive && !frozen && !killCalloutFade.Active && !clearCalloutFade.Active)
            return;

        var unscaledDt = Time.unscaledDeltaTime;

        if (frozen && Time.frameCount > freezeStartFrame)
        {
            freezeRemaining -= unscaledDt;
            if (freezeRemaining <= 0f)
            {
                frozen = false;
                freezeRemaining = 0f;
                if (Time.timeScale == 0f)
                    Time.timeScale = preFreezeTimeScale;
            }
        }

        if (killCalloutFade.Active)
            TickCallout(ref killCalloutFade, unscaledDt);
        if (clearCalloutFade.Active)
            TickCallout(ref clearCalloutFade, unscaledDt);

        if (vignetteActive)
        {
            vignetteRemaining -= unscaledDt;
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

    private void OnDestroy()
    {
        if (frozen)
        {
            frozen = false;
            if (Time.timeScale == 0f)
                Time.timeScale = preFreezeTimeScale;
        }
        if (instance == this)
            instance = null;
    }

    private static Material DebrisMaterial()
    {
        if (debrisMaterial != null)
            return debrisMaterial;
        RegisterQuitHook();
        var shader = TreadShredShaders.Load("TreadShred/SparkUnlit", "Shaders/TreadShredSparkUnlit", "Standard");
        debrisMaterial = new Material(shader) { color = Color.white, enableInstancing = true };
        return debrisMaterial;
    }

    private void SpawnDebris(Vector3 position)
    {
        var mesh = TreadShredPrimitives.UnitCube();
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

    public static void MissionOver()
    {
        missionOver = true;
        var impact = Ensure();
        impact.killCalloutFade.Active = false;
        impact.clearCalloutFade.Active = false;
        HideLine(impact.callout);
        HideLine(impact.clearCallout);
        impact.vignetteActive = false;
        impact.vignetteRemaining = 0f;
        if (impact.vignetteImage != null)
        {
            impact.vignetteImage.color = Color.clear;
            impact.vignetteImage.enabled = false;
        }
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
        StartCallout(ref impact.clearCalloutFade, impact.clearCallout, ScoreRules.ClearCallout(points));
    }

    private void ShowCallout(string message)
    {
        callout = CalloutLine(callout, 300f, 84);
        StartCallout(ref killCalloutFade, callout, message);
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

    private static void StartCallout(ref CalloutFade fade, Text line, string message)
    {
        fade.Line = line;
        fade.Elapsed = 0f;
        fade.StartFrame = Time.frameCount;
        fade.Active = true;
        line.text = message;
        line.color = TreadShredUi.TitleColor;
        line.transform.localScale = Vector3.one * 1.15f;
    }

    private static void TickCallout(ref CalloutFade fade, float unscaledDt)
    {
        if (fade.Line == null)
        {
            fade.Active = false;
            return;
        }
        if (Time.frameCount == fade.StartFrame)
            return;
        fade.Elapsed += unscaledDt;
        if (fade.Elapsed >= ImpactRules.KillCallout)
        {
            fade.Active = false;
            fade.Line.color = Color.clear;
            return;
        }
        var color = TreadShredUi.TitleColor;
        color.a = 1f - fade.Elapsed / ImpactRules.KillCallout;
        fade.Line.color = color;
        fade.Line.transform.localScale = Vector3.one * (1.15f - 0.15f * Mathf.Min(1f, fade.Elapsed * 6f));
    }
}
