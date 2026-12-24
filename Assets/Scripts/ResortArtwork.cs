using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResortArtwork : ScriptableObject
{
    [SerializeField] internal Texture2D coins, energy, reputation, materials, resortValue, gems;
    [SerializeField] internal Texture2D worker, tourist, butler, captain;
    [SerializeField] internal Texture2D settings, checklist, satisfaction;

    private static ResortArtwork current;
    private static readonly Dictionary<Texture2D, Sprite> sprites = new();
    internal static ResortArtwork UI => current != null ? current : current = Resources.Load<ResortArtwork>("ResortArtwork");

    internal static Sprite Illustration(BuildingSystem.Building building, int level = 0)
    {
        if (building == null) return null;
        int index = (level > 0 ? level : building.level) - 1;
        if (building.levelSprites != null && index >= 0 && index < building.levelSprites.Length && building.levelSprites[index] != null)
            return building.levelSprites[index];
        return building.slot != null && building.slot.art != null ? building.slot.art.sprite : null;
    }

    internal static Image Picture(string name, Transform parent, Texture2D texture, float l, float b, float r, float t) =>
        Picture(name, parent, SpriteFor(texture), l, b, r, t);

    internal static Image Picture(string name, Transform parent, Sprite sprite, float l, float b, float r, float t)
    {
        var image = LandscapePanel.Block(name, parent, Color.white);
        image.sprite = sprite;
        image.preserveAspect = true;
        image.enabled = sprite != null;
        image.raycastTarget = false;
        LandscapePanel.Place(image.rectTransform, l, b, r, t);
        return image;
    }

    private static Sprite SpriteFor(Texture2D texture)
    {
        if (texture == null) return null;
        if (sprites.TryGetValue(texture, out var sprite) && sprite != null) return sprite;
        sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * 0.5f,
            100, 0, SpriteMeshType.FullRect);
        sprites[texture] = sprite;
        return sprite;
    }

    internal static Sprite UtilityIcon(bool checklist)
    {
        return SpriteFor(checklist ? UI?.checklist : UI?.settings);
    }
}
