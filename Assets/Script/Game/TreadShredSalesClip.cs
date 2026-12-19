using System.Collections.Generic;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed class TreadShredSalesClip : MonoBehaviour
{
    private const int ThumbnailMaxWidth = 320;
    private const int ThumbnailMinWidth = 160;
    private const float ThumbnailThresholdWidth = 400f;

    private static readonly List<TreadShredSalesClip> activeClips = new List<TreadShredSalesClip>();
    private static readonly List<Transform> modalRoots = new List<Transform>();
    private static readonly Dictionary<VideoClip, int> clipRefCounts = new Dictionary<VideoClip, int>();

    private RenderTexture frame;
    private VideoPlayer videoPlayer;
    private VideoClip loadedClip;
    private bool pausedByModal;

    public static RawImage Create(RectTransform parent, Vector2 position, Vector2 size, SaleItem item, Font font,
        UnityAction onTap)
    {
        var rect = TreadShredUi.CreateRect("SalesClip " + item, parent, position, size,
            typeof(RectTransform), typeof(RawImage), typeof(Outline));
        var image = rect.GetComponent<RawImage>();
        image.color = Color.black;
        var outline = rect.GetComponent<Outline>();
        outline.effectColor = TreadShredUi.AccentColor;
        outline.effectDistance = new Vector2(3f, -3f);
        rect.gameObject.AddComponent<TreadShredSalesClip>().Play(item, image, size);

        if (onTap != null)
        {
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onTap);
            var bandHeight = Mathf.Round(size.y * 0.2f);
            var band = TreadShredUi.CreateRect("Caption", rect, new Vector2(0f, (bandHeight - size.y) / 2f),
                new Vector2(size.x, bandHeight), typeof(RectTransform), typeof(Image));
            band.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            band.GetComponent<Image>().raycastTarget = false;
            var caption = TreadShredUi.CreateText(SalesPitches.ClipCaption, band, Vector2.zero,
                new Vector2(size.x - 12f, bandHeight), Mathf.RoundToInt(bandHeight * 0.55f), font);
            caption.color = TreadShredUi.TitleColor;
            caption.raycastTarget = false;
        }
        return image;
    }

    public static void Configure(VideoPlayer player, VideoClip video, RenderTexture target)
    {
        player.playOnAwake = false;
        player.source = VideoSource.VideoClip;
        player.clip = video;
        player.isLooping = true;
        player.audioOutputMode = VideoAudioOutputMode.None;
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = target;
        player.skipOnDrop = true;
    }

    public static void PushModalRoot(Transform root)
    {
        if (root == null)
            return;
        modalRoots.Remove(root);
        modalRoots.Add(root);
        SyncPlaybackState();
    }

    public static void PopModalRoot(Transform root)
    {
        modalRoots.Remove(root);
        SyncPlaybackState();
    }

    private static void SyncPlaybackState()
    {
        for (var i = modalRoots.Count - 1; i >= 0; i--)
        {
            if (modalRoots[i] == null)
                modalRoots.RemoveAt(i);
        }
        var topModal = modalRoots.Count > 0 ? modalRoots[modalRoots.Count - 1] : null;
        for (var i = activeClips.Count - 1; i >= 0; i--)
        {
            var clip = activeClips[i];
            if (clip == null)
            {
                activeClips.RemoveAt(i);
                continue;
            }
            if (clip.videoPlayer == null)
                continue;
            var shouldPause = topModal != null && !clip.transform.IsChildOf(topModal);
            if (shouldPause)
            {
                if (!clip.pausedByModal)
                {
                    clip.pausedByModal = true;
                    clip.videoPlayer.Pause();
                }
            }
            else if (clip.pausedByModal)
            {
                clip.pausedByModal = false;
                if (clip.gameObject.activeInHierarchy)
                    clip.videoPlayer.Play();
            }
        }
    }

    private static void TargetDimensions(VideoClip video, Vector2 displaySize, out int width, out int height)
    {
        var sourceWidth = Mathf.Max(2, (int)video.width);
        var sourceHeight = Mathf.Max(2, (int)video.height);
        if (displaySize.x > ThumbnailThresholdWidth)
        {
            width = sourceWidth;
            height = sourceHeight;
            return;
        }
        var maxWidth = Mathf.Min(ThumbnailMaxWidth, sourceWidth);
        width = Mathf.Clamp(Mathf.CeilToInt(displaySize.x), Mathf.Min(ThumbnailMinWidth, maxWidth), maxWidth);
        width = (width + 1) & ~1;
        height = Mathf.Clamp(Mathf.RoundToInt(width * (float)sourceHeight / sourceWidth), 2, sourceHeight);
        height = (height + 1) & ~1;
    }

    private void Play(SaleItem item, RawImage image, Vector2 displaySize)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            return;
        var video = Resources.Load<VideoClip>(SalesPitches.ClipResource(item));
        if (video == null)
        {
            Debug.LogError("[SalesClip] Missing clip Resources/" + SalesPitches.ClipResource(item));
            return;
        }
        loadedClip = video;
        clipRefCounts.TryGetValue(video, out var count);
        clipRefCounts[video] = count + 1;

        TargetDimensions(video, displaySize, out var rtWidth, out var rtHeight);
        frame = new RenderTexture(rtWidth, rtHeight, 0);
        frame.Create();
        image.texture = frame;
        videoPlayer = gameObject.AddComponent<VideoPlayer>();
        Configure(videoPlayer, video, frame);
        videoPlayer.prepareCompleted += _ =>
        {
            if (image != null)
                image.color = Color.white;
        };
        videoPlayer.errorReceived += (_, message) => Debug.LogError("[SalesClip] " + item + ": " + message);
        activeClips.Add(this);
        var topModal = modalRoots.Count > 0 ? modalRoots[modalRoots.Count - 1] : null;
        if (topModal != null && !transform.IsChildOf(topModal))
            pausedByModal = true;
        else
            videoPlayer.Play();
    }

    private void OnDestroy()
    {
        activeClips.Remove(this);
        if (videoPlayer != null)
        {
            videoPlayer.Stop();
            videoPlayer.targetTexture = null;
            videoPlayer.clip = null;
        }
        if (frame != null)
        {
            frame.Release();
            Destroy(frame);
            frame = null;
        }
        if (loadedClip != null)
        {
            if (clipRefCounts.TryGetValue(loadedClip, out var count))
            {
                if (count <= 1)
                {
                    clipRefCounts.Remove(loadedClip);
                    Resources.UnloadAsset(loadedClip);
                }
                else
                {
                    clipRefCounts[loadedClip] = count - 1;
                }
            }
            loadedClip = null;
        }
    }
}
