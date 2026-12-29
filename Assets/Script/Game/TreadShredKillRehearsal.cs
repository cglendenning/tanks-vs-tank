using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class TreadShredKillRehearsal
{
    private const int OverlappingWrecks = 2;

    private static readonly (float FlashIntensity, float BlastAdvance)[] Moments =
    {
        (16f, 0.05f),
        (5f, 0.2f),
        (1.5f, 0.55f),
        (0.3f, 1.2f)
    };

    public static void Run(Camera camera)
    {
        if (camera == null)
            return;
        var player = PlayerMoverment.instance;
        var rehearsed = new HashSet<Material>();
        foreach (var enemy in Object.FindObjectsByType<BulletEnemy>(FindObjectsSortMode.None))
        {
            var parts = TreadShredTankLook.ModelParts(enemy.gameObject);
            if (parts.Count == 0 || !rehearsed.Add(parts[0].sharedMaterial))
                continue;
            for (var wrecks = 1; wrecks <= OverlappingWrecks; wrecks++)
            {
                Rehearse(enemy.gameObject, wrecks, camera, Vector3.zero);
                if (player != null)
                    Rehearse(enemy.gameObject, wrecks, camera, player.transform.position - enemy.transform.position);
            }
        }
    }

    private static void Rehearse(GameObject tank, int wrecks, Camera camera, Vector3 offset)
    {
        try
        {
            for (var i = 0; i < wrecks; i++)
                TreadShredWreck.Spawn(tank, null);
            TreadShredWreck.MoveWreckage(offset);
            TreadShredExplosions.PlayMuzzleBlast(tank.transform.position, tank.transform.forward);
            TreadShredExplosions.PlayImpactSparks(tank.transform.position, Vector3.up);
            TreadShredExplosions.MoveActive(offset);
            foreach (var (flashIntensity, blastAdvance) in Moments)
            {
                TreadShredWreck.SetFlashIntensity(flashIntensity);
                TreadShredExplosions.AdvanceActive(blastAdvance);
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                    camera.Render();
            }
        }
        finally
        {
            TreadShredWreck.ClearWreckage();
            TreadShredExplosions.ReleaseActive();
        }
    }
}
