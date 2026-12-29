using System.Collections.Generic;
using TreadShred.Progression;
using UnityEngine;

public static class TreadShredGround
{
    public const string FloorPath = "Manager/PlaneGround";

    private static readonly Dictionary<Material, Material> FloorMaterials = new Dictionary<Material, Material>();
    private static Texture2D loadedTexture;

    private static Renderer floorRenderer;

    public static float FloorHeight(float fallback)
    {
        if (floorRenderer == null)
        {
            var floor = GameObject.Find(FloorPath);
            floorRenderer = floor != null ? floor.GetComponent<Renderer>() : null;
        }
        return floorRenderer != null ? floorRenderer.bounds.max.y : fallback;
    }

    public static int Apply(int mission)
    {
        var floor = GameObject.Find(FloorPath);
        var renderer = floor != null ? floor.GetComponent<Renderer>() : null;
        if (renderer == null)
        {
            Debug.LogError("[Ground] " + FloorPath + " not found; the mission keeps its scene floor.");
            return 0;
        }

        var ground = GroundRules.GroundFor(mission);
        var texture = Resources.Load<Texture2D>(GroundRules.ResourcePath(ground));
        if (texture == null)
        {
            Debug.LogError("[Ground] Missing " + GroundRules.ResourcePath(ground) + "; the mission keeps its scene floor.");
            return 0;
        }

        var previous = loadedTexture;
        var material = FloorMaterial(renderer.sharedMaterial);
        material.mainTexture = texture;
        material.mainTextureScale = new Vector2(GroundRules.TilingX, GroundRules.TilingY);
        renderer.sharedMaterial = material;
        loadedTexture = texture;
        if (previous != null && previous != texture)
            Resources.UnloadAsset(previous);
        return ground;
    }

    private static Material FloorMaterial(Material source)
    {
        if (source == null)
            return new Material(Shader.Find("Standard")) { enableInstancing = true };
        if (FloorMaterials.TryGetValue(source, out var cached) && cached != null)
            return cached;
        var created = new Material(source) { enableInstancing = true };
        FloorMaterials[source] = created;
        FloorMaterials[created] = created;
        return created;
    }
}
