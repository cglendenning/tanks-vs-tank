using System.Collections.Generic;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.UI;

public sealed class TreadShredFireHint : MonoBehaviour
{
    private static readonly string[] EnemyTags = { "targetMask", "emnemyred", "emnemyorange", "emnemyblack" };
    private const float RescanInterval = 0.5f;

    private readonly struct EnemyEntry
    {
        public readonly Transform Transform;
        public readonly BoxCollider Collider;

        public EnemyEntry(Transform transform, BoxCollider collider)
        {
            Transform = transform;
            Collider = collider;
        }
    }

    private readonly List<EnemyEntry> enemies = new List<EnemyEntry>();
    private RectTransform root;
    private Text label;
    private Transform player;
    private Camera cachedCamera;
    private float nextRescanTime;

    public static TreadShredFireHint Show(Font font, Transform player)
    {
        var root = TreadShredUi.CreateOverlay("TreadShredFireHint", -2, receivesTaps: false);
        var hint = root.gameObject.AddComponent<TreadShredFireHint>();
        hint.root = root;
        hint.player = player;
        hint.cachedCamera = Camera.main;
        hint.label = TreadShredUi.CreateText(FirstMinute.FireHint, root, Vector2.zero, new Vector2(520f, 56f), 34, font);
        hint.label.color = TreadShredUi.TitleColor;
        hint.label.gameObject.SetActive(false);
        hint.RefreshEnemies();
        return hint;
    }

    private void RefreshEnemies()
    {
        enemies.Clear();
        for (var t = 0; t < EnemyTags.Length; t++)
        {
            var found = GameObject.FindGameObjectsWithTag(EnemyTags[t]);
            for (var i = 0; i < found.Length; i++)
            {
                var enemy = found[i];
                var body = enemy.GetComponent<BoxCollider>();
                if (body != null)
                    enemies.Add(new EnemyEntry(enemy.transform, body));
            }
        }
        nextRescanTime = Time.unscaledTime + RescanInterval;
    }

    private void LateUpdate()
    {
        if (ManagerScore.instance == null || ManagerScore.instance.CurCountbullet > 0)
        {
            Destroy(gameObject);
            return;
        }
        if (enemies.Count == 0 && Time.unscaledTime >= nextRescanTime)
            RefreshEnemies();
        var target = NearestEnemy();
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
            cachedCamera = Camera.main;
        var screen = target != null && cachedCamera != null ? cachedCamera.WorldToScreenPoint(target.position) : Vector3.back;
        if (screen.z <= 0f)
        {
            if (label.gameObject.activeSelf)
                label.gameObject.SetActive(false);
            return;
        }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var local);
        label.rectTransform.anchoredPosition = local + new Vector2(0f, 90f);
        if (!label.gameObject.activeSelf)
            label.gameObject.SetActive(true);
    }

    private Transform NearestEnemy()
    {
        Transform nearest = null;
        var best = float.MaxValue;
        var hasPlayer = player != null;
        var playerPosition = hasPlayer ? player.position : Vector3.zero;
        for (var i = enemies.Count - 1; i >= 0; i--)
        {
            var entry = enemies[i];
            if (entry.Transform == null || entry.Collider == null)
            {
                enemies.RemoveAt(i);
                continue;
            }
            if (!entry.Collider.enabled)
                continue;
            var distance = hasPlayer ? (entry.Transform.position - playerPosition).sqrMagnitude : 0f;
            if (distance < best)
            {
                best = distance;
                nearest = entry.Transform;
            }
        }
        return nearest;
    }
}
