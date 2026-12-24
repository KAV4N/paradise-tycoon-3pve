using System.Collections.Generic;
using UnityEngine;

public partial class BuildingSystem
{
    [SerializeField] private Texture2D workerPortrait;
    public Texture2D WorkerPortrait => workerPortrait;

    private readonly Dictionary<Building, SpriteRenderer> workerMarkers = new();
    private Sprite workerMarkerSprite;

    // [PT3-349, PT3-352] Zmenené: Zdieľané prepočítanie vizuálneho stavu mapy po zmene modelu.
    private void RefreshBuildingIndicators()
    {
        foreach (var b in buildings)
        {
            if (b == null) continue;
            RefreshLockedBuildingArt(b);
            RefreshWorkerMarker(b);
        }
        Refresh();
    }

    private void RefreshWorkerMarker(Building b)
    {
        var art = b.slot != null ? b.slot.art : null;
        bool visible = b.unlocked && !b.IsSpa && art != null && art.sprite != null && workerPortrait != null;
        if (!workerMarkers.TryGetValue(b, out var marker))
        {
            if (!visible) return;
            if (workerMarkerSprite == null)
            {
                var rect = new Rect(0, 0, workerPortrait.width, workerPortrait.height);
                workerMarkerSprite = Sprite.Create(workerPortrait, rect, new Vector2(0.5f, 0.5f),
                    Mathf.Max(workerPortrait.width, workerPortrait.height), 0, SpriteMeshType.FullRect);
            }

            marker = new GameObject("Worker occupancy").AddComponent<SpriteRenderer>();
            marker.transform.SetParent(transform, false);
            marker.sprite = workerMarkerSprite;
            workerMarkers.Add(b, marker);
        }

        marker.enabled = visible;
        if (!visible) return;

        Bounds bounds = art.bounds;
        float size = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.y) * 0.34f, 0.6f, 2.2f);
        marker.transform.position = new Vector3(bounds.center.x, bounds.max.y + size * 0.22f, bounds.center.z);
        marker.transform.localScale = Vector3.one * size;
        marker.sortingLayerID = art.sortingLayerID;
        marker.sortingOrder = art.sortingOrder + 2;
        marker.color = GetWorkerCount(b) > 0 ? Color.white : new Color32(68, 79, 84, 175);
    }

    private void ReleaseBuildingIndicators()
    {
        if (workerMarkerSprite != null) Destroy(workerMarkerSprite);
        if (lockedBuildingMaterial != null) Destroy(lockedBuildingMaterial);
    }
}
