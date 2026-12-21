#if UNITY_EDITOR
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

public static class ApplyTreadShredVisualRefresh
{
    private const string TankTexturePath = "Assets/Art/ArmoredTankAtlas.png";
    private const string MissileTexturePath = "Assets/Art/BattlefieldMissileAtlas.png";
    private const string BaseIconPath = "Assets/Image/TreadShredBaseIcon.png";
    private const string AdvanceIconPath = "Assets/Image/TreadShredAdvanceIcon.png";
    private const string RedeployIconPath = "Assets/Image/TreadShredRedeployIcon.png";
    private const string LivesIconPath = "Assets/Image/TreadShredLivesIcon.png";
    private const string WallTexturePath = "Assets/Art/TreadShredFortificationWallTexture.png";
    private const string WallTorchPath = "Assets/Art/TreadShredWallTorch.png";
    private const string CanvasPath = "Assets/Prefab/Canvas.prefab";
    private const string PlayerTankMaterialPath = "Assets/Art/TreadShredPlayerTank.mat";
    private const string EnemyTankMaterialPath = "Assets/Art/TreadShredEnemyTank.mat";

    public static void Run()
    {
        var tankTexture = LoadTexture(TankTexturePath);
        var missileTexture = LoadTexture(MissileTexturePath);
        var baseIcon = TreadShredEditorUi.ImportSprite(BaseIconPath);
        var advanceIcon = TreadShredEditorUi.ImportSprite(AdvanceIconPath);
        var redeployIcon = TreadShredEditorUi.ImportSprite(RedeployIconPath);
        var livesIcon = TreadShredEditorUi.ImportSprite(LivesIconPath);
        var wallTexture = LoadTexture(WallTexturePath);
        var wallTorch = TreadShredEditorUi.ImportSprite(WallTorchPath);
        var commandFont = AssetDatabase.LoadAssetAtPath<Font>(TreadShredEditorUi.CommandFontPath);
        if (commandFont == null)
            throw new FileNotFoundException("Missing command font", TreadShredEditorUi.CommandFontPath);
        ApplyTankMaterials(tankTexture);
        ApplyMissileMaterials(missileTexture);
        ApplyGroundMaterials();
        ApplyWallMaterials(wallTexture);
        ApplyTeamTankMaterials(tankTexture);
        ApplyArenaTorches(wallTorch);
        ApplyCombatUi(baseIcon, advanceIcon, redeployIcon, livesIcon, commandFont);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[VISUAL REFRESH] Applied armored tank, missile, mission board, fortified walls, and animated torches.");
    }

    [MenuItem("Tread Shred/Apply BASE confirmation dialog")]
    public static void ApplyBaseConfirmationDialog()
    {
        var baseIcon = TreadShredEditorUi.ImportSprite(BaseIconPath);
        var redeployIcon = TreadShredEditorUi.ImportSprite(RedeployIconPath);
        var commandFont = AssetDatabase.LoadAssetAtPath<Font>(TreadShredEditorUi.CommandFontPath);
        if (commandFont == null)
            throw new FileNotFoundException("Missing command font", TreadShredEditorUi.CommandFontPath);

        var canvas = PrefabUtility.LoadPrefabContents(CanvasPath);
        try
        {
            ConfigureBaseConfirmationDialog(canvas.transform, baseIcon, redeployIcon, commandFont);
            PrefabUtility.SaveAsPrefabAsset(canvas, CanvasPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(canvas);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[TREAD SHRED] Applied BASE confirmation dialog.");
    }

    private static Texture2D LoadTexture(string path)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void ApplyTankMaterials(Texture2D texture)
    {
        foreach (var path in Directory.GetFiles("Assets/Art/Tank-enemy/Materials", "*.mat", SearchOption.AllDirectories))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path.Replace('\\', '/'));
            if (material == null)
                continue;

            SetMaterialPresentation(material, texture, 0.72f, 0.42f);
        }
    }

    private static void ApplyMissileMaterials(Texture2D texture)
    {
        string[] paths =
        {
            "Assets/Art/Bullet/Materials/Bullet 1.mat",
            "Assets/Art/Bullet/Materials/Bullet 2.mat",
            "Assets/Art/Bullet/Materials/Bullet 3.mat",
            "Assets/Art/Bullet/Materials/Bullet 4.mat",
            "Assets/Art/Bullet/Materials/Bullet 5.mat",
            "Assets/Art/Bullet/Materials/Bullet 6.mat",
            "Assets/Art/Bullet/Materials/Bullet 7.mat",
            "Assets/Art/Bullet/Materials/Bullet.mat",
            "Assets/Art/Bullet/Materials/Bullet_2.mat"
        };

        foreach (var path in paths)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
                continue;

            SetMaterialPresentation(material, texture, 0.86f, 0.5f);
        }
    }

    private static void ApplyGroundMaterials()
    {
        foreach (var path in Directory.GetFiles("Assets/Art", "Ground*.mat", SearchOption.AllDirectories))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path.Replace('\\', '/'));
            if (material == null)
                continue;

            if (material.HasProperty("_Color"))
                material.SetColor("_Color", new Color(0.76f, 0.79f, 0.82f, 1f));
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", 0.12f);
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", 0.24f);
            EditorUtility.SetDirty(material);
        }
    }

    private static void ApplyWallMaterials(Texture2D texture)
    {
        foreach (var path in Directory.GetFiles("Assets/Art/Envi1/Materials", "Wall*.mat", SearchOption.AllDirectories))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path.Replace('\\', '/'));
            if (material == null)
                continue;

            SetMaterialPresentation(material, texture, 0.72f, 0.34f);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", new Color(0.78f, 0.86f, 0.90f, 1f));
            if (material.HasProperty("_EmissionMap") && texture != null)
                material.SetTexture("_EmissionMap", texture);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(0.02f, 0.09f, 0.12f, 1f));
            }
            EditorUtility.SetDirty(material);
        }
    }

    private static void ApplyArenaTorches(Sprite torchSprite)
    {
        if (torchSprite == null)
            return;

        foreach (var path in Directory.GetFiles("Assets/Prefab/Art", "Enviroment*.prefab", SearchOption.TopDirectoryOnly))
        {
            var prefabPath = path.Replace('\\', '/');
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var renderers = root.GetComponentsInChildren<Renderer>(true)
                    .Where(renderer => renderer.GetComponent<TreadShredTorchFlicker>() == null)
                    .ToArray();
                if (renderers.Length == 0)
                    continue;

                var bounds = renderers[0].bounds;
                for (var i = 1; i < renderers.Length; i++)
                    bounds.Encapsulate(renderers[i].bounds);

                var cornerPosts = renderers
                    .Where(renderer => renderer.name == "Cot" || renderer.name.StartsWith("Cot ("))
                    .OrderBy(renderer => renderer.bounds.center.x)
                    .ThenBy(renderer => renderer.bounds.center.z)
                    .Take(4)
                    .ToArray();
                if (cornerPosts.Length < 4)
                    continue;

                var torchWidth = Mathf.Clamp(Mathf.Min(bounds.size.x, bounds.size.z) * 0.06f, 1.8f, 2.45f);
                var torchScale = torchWidth / 11.45f;

                for (var i = 0; i < cornerPosts.Length; i++)
                {
                    var childName = "TreadShredTorch_" + (i + 1);
                    var existing = root.GetComponentsInChildren<Transform>(true)
                        .FirstOrDefault(transform => transform.name == childName);
                    var torch = existing == null ? new GameObject(childName) : existing.gameObject;
                    if (existing == null)
                        torch.transform.SetParent(root.transform, false);

                    var post = cornerPosts[i];
                    var postCenter = post.bounds.center;
                    var inward = new Vector3(
                        postCenter.x < bounds.center.x ? 0.45f : -0.45f,
                        0f,
                        postCenter.z < bounds.center.z ? 0.45f : -0.45f);
                    var attachPoint = postCenter + inward;
                    attachPoint.y = post.bounds.max.y + 0.16f;
                    torch.transform.SetParent(post.transform, true);
                    torch.transform.position = attachPoint;
                    torch.transform.localScale = Vector3.one * torchScale;
                    torch.transform.rotation = Quaternion.Euler(90f, 0f, postCenter.x < bounds.center.x ? 0f : 180f);

                    var spriteRenderer = torch.GetComponent<SpriteRenderer>();
                    if (spriteRenderer == null)
                        spriteRenderer = torch.AddComponent<SpriteRenderer>();
                    spriteRenderer.sprite = torchSprite;
                    spriteRenderer.color = Color.white;
                    spriteRenderer.sortingOrder = 50;
                    spriteRenderer.flipX = postCenter.x >= bounds.center.x;
                    var flicker = torch.GetComponent<TreadShredTorchFlicker>();
                    if (flicker == null)
                        flicker = torch.AddComponent<TreadShredTorchFlicker>();
                    var torchLight = torch.GetComponent<Light>();
                    if (torchLight == null)
                        torchLight = torch.AddComponent<Light>();
                    torchLight.type = LightType.Point;
                    torchLight.color = new Color(1f, 0.30f, 0.06f, 1f);
                    torchLight.range = 4.5f;
                    torchLight.intensity = 0.72f;
                    torchLight.shadows = LightShadows.None;
                    EditorUtility.SetDirty(torch);
                    EditorUtility.SetDirty(spriteRenderer);
                    EditorUtility.SetDirty(flicker);
                    EditorUtility.SetDirty(torchLight);
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    private static void ApplyTeamTankMaterials(Texture2D tankTexture)
    {
        var playerMaterial = CreateOrLoadTeamMaterial(
            PlayerTankMaterialPath, "Tread Shred Player Armor", tankTexture,
            new Color(1.55f, 2.18f, 1.35f, 1f));
        var enemyMaterial = CreateOrLoadTeamMaterial(
            EnemyTankMaterialPath, "Tread Shred Enemy Armor", tankTexture,
            new Color(2.05f, 1.34f, 2.30f, 1f));

        ApplyTankMaterialToPrefab("Assets/Prefab/Player 1.prefab", playerMaterial);
        foreach (var path in Directory.GetFiles("Assets/Prefab/Emnemy", "*.prefab", SearchOption.AllDirectories))
            ApplyTankMaterialToPrefab(path.Replace('\\', '/'), enemyMaterial);
    }

    private static Material CreateOrLoadTeamMaterial(string path, string name, Texture2D texture, Color tint)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }

        SetMaterialPresentation(material, texture, 0.32f, 0.30f);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", tint);
        if (material.HasProperty("_EmissionMap") && texture != null)
            material.SetTexture("_EmissionMap", texture);
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            var emission = tint.r > tint.b
                ? new Color(0.10f, 0.20f, 0.06f, 1f)
                : new Color(0.18f, 0.06f, 0.22f, 1f);
            material.SetColor("_EmissionColor", emission);
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void ApplyTankMaterialToPrefab(string path, Material teamMaterial)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var meshFilter = renderer.GetComponent<MeshFilter>();
                if (meshFilter == null || meshFilter.sharedMesh == null)
                    continue;
                var meshPath = AssetDatabase.GetAssetPath(meshFilter.sharedMesh);
                if (!meshPath.Contains("Assets/Art/Tank-enemy/"))
                    continue;

                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                    materials[i] = teamMaterial;
                renderer.sharedMaterials = materials;
                EditorUtility.SetDirty(renderer);
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetMaterialPresentation(Material material, Texture2D texture, float metallic, float smoothness)
    {
        if (texture != null && material.HasProperty("_MainTex"))
            material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", Color.white);
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Glossiness"))
            material.SetFloat("_Glossiness", smoothness);
        if (material.HasProperty("_SpecularHighlights"))
            material.SetFloat("_SpecularHighlights", 1f);
        EditorUtility.SetDirty(material);
    }

    private static void ApplyCombatUi(Sprite baseIcon, Sprite advanceIcon, Sprite redeployIcon, Sprite livesIcon, Font commandFont)
    {
        var canvas = PrefabUtility.LoadPrefabContents(CanvasPath);
        try
        {
            var victoryRoot = FindByPath(canvas.transform, "PanelVictoryFailure/Victory");
            if (victoryRoot != null)
                TreadShredEditorUi.SetStretchRect(victoryRoot.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            ConfigureCommandStrip(victoryRoot);

            ConfigureCommandButton(
                FindByPath(canvas.transform, "PanelVictoryFailure/ButtonRetry"),
                redeployIcon, "REPLAY", new Vector2(0.22f, 0.20f), 152f, commandFont);
            ConfigureCommandButton(
                FindByPath(canvas.transform, "PanelVictoryFailure/ButtonMenu"),
                baseIcon, "BASE", new Vector2(0.50f, 0.20f), 152f, commandFont);
            ConfigureCommandButton(
                FindByPath(canvas.transform, "PanelVictoryFailure/Victory/ButtonNext"),
                advanceIcon, "NEXT MISSION", new Vector2(0.78f, 0.20f), 152f, commandFont);
            ConfigureBaseConfirmationDialog(canvas.transform, baseIcon, redeployIcon, commandFont);
            ConfigureIconButton(FindByPath(canvas.transform, "PanelPause/ButtonMenu (1)"), baseIcon, 96f);
            ConfigureIconButton(FindByPath(canvas.transform, "PanelPause/ButtonRetry (1)"), redeployIcon, 96f);
            ApplyLivesIndicators(canvas.transform, livesIcon);
            HideLegacyMedalBackdrop(canvas.transform);

            PrefabUtility.SaveAsPrefabAsset(canvas, CanvasPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(canvas);
        }
    }

    private static void ApplyLivesIndicators(Transform canvas, Sprite livesIcon)
    {
        foreach (var transform in canvas.GetComponentsInChildren<Transform>(true))
        {
            if (transform.name != "Heart")
                continue;

            var images = transform.GetComponentsInChildren<Image>(true);
            foreach (var image in images)
            {
                if (livesIcon == null)
                    continue;

                image.sprite = livesIcon;
                image.type = Image.Type.Simple;
                image.preserveAspect = true;
                image.color = Color.white;
                image.raycastTarget = false;
                EditorUtility.SetDirty(image);
            }
        }
    }

    private static void HideLegacyMedalBackdrop(Transform canvas)
    {
        var backdrop = FindByPath(canvas, "PanelVictoryFailure/Huanchuong/Image");
        var image = backdrop == null ? null : backdrop.GetComponent<Image>();
        if (image == null)
            return;

        image.enabled = false;
        EditorUtility.SetDirty(image);
    }

    private static void ConfigureIconButton(Transform button, Sprite sprite, float size)
    {
        if (button == null)
            return;

        var image = button.GetComponent<Image>();
        if (image != null && sprite != null)
        {
            image.sprite = sprite;
            image.preserveAspect = true;
            image.type = Image.Type.Simple;
            EditorUtility.SetDirty(image);
        }

        var rect = button.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.sizeDelta = new Vector2(size, size);
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            EditorUtility.SetDirty(rect);
        }
    }

    private static void ConfigureCommandStrip(Transform victoryRoot)
    {
        if (victoryRoot == null)
            return;

        var strip = TreadShredEditorUi.EnsureImage(victoryRoot, "CommandStrip");
        var stripRect = strip.GetComponent<RectTransform>();
        TreadShredEditorUi.SetStretchRect(stripRect, new Vector2(0.055f, 0.025f), new Vector2(0.945f, 0.35f));
        strip.transform.SetSiblingIndex(0);
        strip.color = new Color(0.015f, 0.035f, 0.055f, 0.94f);
        strip.raycastTarget = false;

        var outline = strip.GetComponent<Outline>() ?? strip.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.20f, 0.72f, 0.78f, 0.48f);
        outline.effectDistance = new Vector2(2f, -2f);
        outline.useGraphicAlpha = true;

        ConfigureStripAccent(strip.transform, "TopRule", new Vector2(0f, 0.96f), new Vector2(1f, 1f),
            new Color(0.20f, 0.78f, 0.82f, 0.85f));
        ConfigureStripAccent(strip.transform, "BottomRule", new Vector2(0f, 0f), new Vector2(1f, 0.025f),
            new Color(0.95f, 0.44f, 0.10f, 0.78f));
        ConfigureStripAccent(strip.transform, "DividerLeft", new Vector2(0.333f, 0.17f), new Vector2(0.335f, 0.83f),
            new Color(0.20f, 0.72f, 0.78f, 0.24f));
        ConfigureStripAccent(strip.transform, "DividerRight", new Vector2(0.665f, 0.17f), new Vector2(0.667f, 0.83f),
            new Color(0.20f, 0.72f, 0.78f, 0.24f));
    }

    private static void ConfigureCommandButton(Transform button, Sprite sprite, string label, Vector2 anchor, float size, Font commandFont)
    {
        if (button == null)
            return;

        ConfigureIconButton(button, sprite, size);
        var rect = button.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(size, size);
            EditorUtility.SetDirty(rect);
        }

        var legacyText = button.Find("Text");
        if (legacyText != null)
            legacyText.gameObject.SetActive(false);

        var plate = TreadShredEditorUi.EnsureImage(button, "LabelPlate");
        var plateRect = plate.GetComponent<RectTransform>();
        plateRect.anchorMin = new Vector2(0f, 0f);
        plateRect.anchorMax = new Vector2(1f, 0f);
        plateRect.pivot = new Vector2(0.5f, 1f);
        plateRect.anchoredPosition = new Vector2(0f, -4f);
        var isNextMission = label == "NEXT MISSION";
        plateRect.sizeDelta = new Vector2(isNextMission ? 54f : -10f, 38f);
        plate.color = new Color(0.01f, 0.02f, 0.03f, 0.88f);
        plate.raycastTarget = false;
        var plateOutline = plate.GetComponent<Outline>() ?? plate.gameObject.AddComponent<Outline>();
        plateOutline.effectColor = new Color(0.93f, 0.42f, 0.10f, 0.62f);
        plateOutline.effectDistance = new Vector2(1f, -1f);
        plateOutline.useGraphicAlpha = true;
        plate.transform.SetSiblingIndex(0);

        var text = EnsureText(button, "CommandLabel");
        var textRect = text.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(1f, 0f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.anchoredPosition = new Vector2(0f, -4f);
        textRect.sizeDelta = new Vector2(isNextMission ? 46f : -14f, 38f);
        text.text = label;
        text.font = commandFont;
        text.fontSize = isNextMission ? 20 : 24;
        text.fontStyle = FontStyle.Normal;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = text.fontSize;
        text.color = Color.white;
        text.raycastTarget = false;
        var textOutline = text.GetComponent<Outline>() ?? text.gameObject.AddComponent<Outline>();
        textOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
        textOutline.effectDistance = new Vector2(2f, -2f);
        textOutline.useGraphicAlpha = true;
        EditorUtility.SetDirty(text);
    }

    private static void ConfigureBaseConfirmationDialog(Transform canvas, Sprite baseIcon, Sprite redeployIcon, Font commandFont)
    {
        var panel = FindByPath(canvas, "PanelVictoryFailure");
        if (panel == null)
            return;

        var legacyDialog = panel.Find("BaseExitConfirm");
        if (legacyDialog != null)
            Object.DestroyImmediate(legacyDialog.gameObject);

        var controller = canvas.GetComponent<TreadShredBaseConfirmation>();
        if (controller == null)
            controller = canvas.gameObject.AddComponent<TreadShredBaseConfirmation>();

        var dialog = TreadShredEditorUi.EnsureImage(canvas, "BaseExitConfirm");
        var dialogRect = dialog.GetComponent<RectTransform>();
        TreadShredEditorUi.SetStretchRect(dialogRect, Vector2.zero, Vector2.one);
        dialog.transform.SetAsLastSibling();
        dialog.color = new Color(0.005f, 0.012f, 0.020f, 0.88f);
        dialog.raycastTarget = true;

        var card = TreadShredEditorUi.EnsureImage(dialog.transform, "CommandCard");
        var cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0.53f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.anchoredPosition = Vector2.zero;
        cardRect.sizeDelta = new Vector2(760f, 330f);
        cardRect.localRotation = Quaternion.identity;
        cardRect.localScale = Vector3.one;
        card.color = new Color(0.015f, 0.035f, 0.055f, 0.98f);
        card.raycastTarget = true;
        var cardOutline = card.GetComponent<Outline>() ?? card.gameObject.AddComponent<Outline>();
        cardOutline.effectColor = new Color(0.95f, 0.42f, 0.10f, 0.92f);
        cardOutline.effectDistance = new Vector2(3f, -3f);
        cardOutline.useGraphicAlpha = true;

        ConfigureStripAccent(card.transform, "CyanRule", new Vector2(0f, 0.965f), new Vector2(0.72f, 1f),
            new Color(0.20f, 0.78f, 0.85f, 0.95f));
        ConfigureStripAccent(card.transform, "OrangeRule", new Vector2(0.72f, 0.965f), new Vector2(1f, 1f),
            new Color(0.96f, 0.43f, 0.10f, 0.95f));

        var title = EnsureText(card.transform, "Title");
        ConfigureDialogText(title, "ABORT CURRENT SORTIE?", commandFont, 30,
            new Vector2(0.07f, 0.66f), new Vector2(0.93f, 0.90f), TextAnchor.MiddleCenter, Color.white);

        var body = EnsureText(card.transform, "Body");
        ConfigureDialogText(body, "CURRENT RUN PROGRESS WILL BE LOST.\nRETURN TO COMMAND BASE?", commandFont, 17,
            new Vector2(0.10f, 0.43f), new Vector2(0.90f, 0.65f), TextAnchor.MiddleCenter,
            new Color(0.72f, 0.86f, 0.88f, 1f));

        var confirm = EnsureDialogButton(card.transform, "ReturnToBase", baseIcon, "RETURN TO BASE", commandFont,
            new Vector2(0.29f, 0.25f));
        var cancel = EnsureDialogButton(card.transform, "HoldPosition", redeployIcon, "HOLD POSITION", commandFont,
            new Vector2(0.71f, 0.25f));

        controller.dialogRoot = dialog.gameObject;
        ReplaceButtonListener(FindByPath(canvas, "PanelVictoryFailure/ButtonMenu"), controller.RequestReturnToBase);
        ReplaceButtonListener(FindByPath(canvas, "PanelPause/ButtonMenu (1)"), controller.RequestReturnToBase);
        ReplaceButtonListener(confirm, controller.ConfirmReturnToBase);
        ReplaceButtonListener(cancel, controller.CancelReturnToBase);

        dialog.gameObject.SetActive(false);
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(dialog.gameObject);
    }

    private static Button EnsureDialogButton(Transform parent, string name, Sprite icon, string label, Font commandFont, Vector2 anchor)
    {
        var existing = parent.Find(name);
        GameObject buttonObject;
        if (existing != null)
        {
            buttonObject = existing.gameObject;
        }
        else
        {
            buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
        }

        var button = buttonObject.GetComponent<Button>();
        var rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(270f, 112f);
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one;

        var image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.025f, 0.06f, 0.08f, 1f);
        image.raycastTarget = true;
        var outline = buttonObject.GetComponent<Outline>() ?? buttonObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.20f, 0.72f, 0.78f, 0.82f);
        outline.effectDistance = new Vector2(2f, -2f);
        outline.useGraphicAlpha = true;

        var iconImage = TreadShredEditorUi.EnsureImage(buttonObject.transform, "Icon");
        var iconRect = iconImage.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.5f, 0.55f);
        iconRect.anchorMax = new Vector2(0.5f, 0.55f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(62f, 62f);
        iconRect.localRotation = Quaternion.identity;
        iconRect.localScale = Vector3.one;
        iconImage.sprite = icon;
        iconImage.type = Image.Type.Simple;
        iconImage.preserveAspect = true;
        iconImage.color = Color.white;
        iconImage.raycastTarget = false;

        var labelObject = EnsureText(buttonObject.transform, "Label");
        ConfigureDialogText(labelObject, label, commandFont, 15,
            new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.30f), TextAnchor.MiddleCenter, Color.white);

        EditorUtility.SetDirty(button);
        EditorUtility.SetDirty(rect);
        EditorUtility.SetDirty(image);
        return button;
    }

    private static void ConfigureDialogText(Text text, string value, Font font, int fontSize,
        Vector2 anchorMin, Vector2 anchorMax, TextAnchor alignment, Color color)
    {
        if (text == null)
            return;

        var rect = text.GetComponent<RectTransform>();
        TreadShredEditorUi.SetStretchRect(rect, anchorMin, anchorMax);
        text.text = value;
        text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Normal;
        text.alignment = alignment;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(10, fontSize - 8);
        text.resizeTextMaxSize = fontSize;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        var outline = text.GetComponent<Outline>() ?? text.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
        outline.effectDistance = new Vector2(2f, -2f);
        outline.useGraphicAlpha = true;
        EditorUtility.SetDirty(text);
    }

    private static void ReplaceButtonListener(Transform buttonTransform, UnityEngine.Events.UnityAction listener)
    {
        if (buttonTransform == null)
            return;
        ReplaceButtonListener(buttonTransform.GetComponent<Button>(), listener);
    }

    private static void ReplaceButtonListener(Button button, UnityEngine.Events.UnityAction listener)
    {
        if (button == null)
            return;

        button.onClick = new Button.ButtonClickedEvent();
        UnityEventTools.AddPersistentListener(button.onClick, listener);
        EditorUtility.SetDirty(button);
    }

    private static Text EnsureText(Transform parent, string name)
    {
        var existing = parent.Find(name);
        if (existing != null)
            return existing.GetComponent<Text>();

        var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        gameObject.transform.SetParent(parent, false);
        return gameObject.GetComponent<Text>();
    }

    private static void ConfigureStripAccent(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        var image = TreadShredEditorUi.EnsureImage(parent, name);
        var rect = image.GetComponent<RectTransform>();
        TreadShredEditorUi.SetStretchRect(rect, anchorMin, anchorMax);
        image.color = color;
        image.raycastTarget = false;
    }

    private static Transform FindByPath(Transform root, string path)
    {
        var current = root;
        foreach (var part in path.Split('/'))
        {
            current = current.Find(part);
            if (current == null)
                return null;
        }
        return current;
    }
}
#endif
