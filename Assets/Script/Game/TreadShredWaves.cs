using System.Collections.Generic;
using TreadShred.Progression;
using UnityEngine;

public sealed class TreadShredWaves : MonoBehaviour
{
    private const float PollInterval = 0.15f;

    private readonly struct WaveTemplate
    {
        public readonly GameObject Prefab;
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly Vector3 BoundsCenter;
        public readonly Vector3 BoundsHalf;

        public WaveTemplate(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 boundsCenter, Vector3 boundsHalf)
        {
            Prefab = prefab;
            Position = position;
            Rotation = rotation;
            BoundsCenter = boundsCenter;
            BoundsHalf = boundsHalf;
        }
    }

    private static TreadShredWaves current;
    private static readonly Collider[] overlapBuffer = new Collider[128];

    private readonly List<WaveTemplate> templates = new List<WaveTemplate>();
    private readonly List<WaveTemplate> waiting = new List<WaveTemplate>();
    private GameObject holder;
    private int wavesLeft;
    private int destroyedThisWave;
    private float nextPollTime;

    public static void Begin(ManagerScore score)
    {
        var combat = TierCombat.For(TreadShredProgress.Ensure().SelectedTier);
        if (combat.Waves < 2)
            return;
        current = score.gameObject.AddComponent<TreadShredWaves>();
        current.wavesLeft = combat.Waves - 1;
        current.holder = new GameObject("TreadShredWaveTemplates");
        current.holder.SetActive(false);
        foreach (var enemy in FindObjectsByType<BulletEnemy>(FindObjectsSortMode.InstanceID))
        {
            if (enemy.GetComponent<EnemyRed>() == null && !enemy.CompareTag("targetMask"))
                continue;
            var position = enemy.transform.position;
            var rotation = enemy.transform.rotation;
            var template = Instantiate(enemy.gameObject, position, rotation, current.holder.transform);
            template.name = enemy.gameObject.name;
            var center = position;
            var half = Vector3.one * 1.5f;
            var box = template.GetComponent<BoxCollider>();
            if (box != null)
            {
                center = template.transform.TransformPoint(box.center);
                half = Vector3.Scale(box.size, template.transform.lossyScale) * 0.6f;
            }
            current.templates.Add(new WaveTemplate(template, position, rotation, center, half));
        }
        Debug.Log("[Waves] " + current.templates.Count + " enemies, " + combat.Waves + " waves");
        if (current.templates.Count != score.CountEmnemy)
            Debug.LogWarning("[Waves] the map counts " + score.CountEmnemy + " enemies but has " + current.templates.Count);
    }

    public static int WavesLeft => current != null ? current.wavesLeft : 0;

    public static void EnemyDestroyed()
    {
        if (current == null)
            return;
        current.destroyedThisWave++;
        if (!TierCombat.NextWaveDue(current.destroyedThisWave, current.templates.Count, current.wavesLeft))
            return;
        current.wavesLeft--;
        current.destroyedThisWave = 0;
        current.waiting.AddRange(current.templates);
        ManagerScore.instance.ReinforcementsArrived(current.templates.Count);
        current.SpawnWhereClear();
        current.nextPollTime = Time.time + PollInterval;
        Debug.Log("[Waves] reinforcements: " + current.templates.Count + " enemies, " + current.wavesLeft + " waves left");
    }

    private void Update()
    {
        if (waiting.Count == 0 || Time.time < nextPollTime)
            return;
        nextPollTime = Time.time + PollInterval;
        SpawnWhereClear();
    }

    private void SpawnWhereClear()
    {
        for (var i = waiting.Count - 1; i >= 0; i--)
        {
            var entry = waiting[i];
            if (Occupied(entry))
                continue;
            var enemy = Instantiate(entry.Prefab, entry.Position, entry.Rotation);
            enemy.name = entry.Prefab.name;
            waiting.RemoveAt(i);
        }
    }

    private static bool Occupied(WaveTemplate entry)
    {
        var count = Physics.OverlapBoxNonAlloc(entry.BoundsCenter, entry.BoundsHalf, overlapBuffer, entry.Rotation);
        var occupied = false;
        for (var i = 0; i < count; i++)
        {
            var hit = overlapBuffer[i];
            overlapBuffer[i] = null;
            if (!occupied && IsOccupant(hit))
                occupied = true;
        }
        if (occupied || count < overlapBuffer.Length)
            return occupied;
        var hits = Physics.OverlapBox(entry.BoundsCenter, entry.BoundsHalf, entry.Rotation);
        for (var i = 0; i < hits.Length; i++)
        {
            if (IsOccupant(hits[i]))
                return true;
        }
        return false;
    }

    private static bool IsOccupant(Collider hit)
    {
        if (hit == null || hit.CompareTag("thanh"))
            return false;
        if (hit.GetComponentInParent<PlayerMoverment>() != null)
            return true;
        var turret = hit.GetComponentInParent<BulletEnemy>();
        return turret != null && turret.enabled;
    }

    private void OnDestroy()
    {
        if (holder != null)
            Destroy(holder);
        if (current == this)
            current = null;
    }
}
