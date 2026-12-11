using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// [PT3-349, PT3-351, PT3-356, PT3-359] Rozloženie a farby panelov pre landscape.
internal static class LandscapePanel
{
    internal static readonly Color Ink = new Color32(17, 47, 52, 255);
    internal static readonly Color Lagoon = new Color32(26, 113, 118, 255);
    internal static readonly Color Sand = new Color32(252, 248, 233, 255);
    internal static readonly Color Cream = new Color32(255, 252, 244, 255);
    internal static readonly Color Parchment = new Color32(242, 228, 199, 255);
    internal static readonly Color Line = new Color32(224, 208, 178, 255);
    internal static readonly Color Red = new Color32(195, 59, 38, 255);
    internal static readonly Color Gold = new Color32(255, 184, 66, 255);
    internal static readonly Color Orange = new Color32(225, 123, 32, 255);
    internal static readonly Color Green = new Color32(53, 185, 111, 255);
    private static Sprite rounded, edged;

    internal static void Place(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal static RectTransform Container(string name, Transform parent, float l, float b, float r, float t)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Place(rect, l, b, r, t);
        return rect;
    }

    internal static void Box(RectTransform rect, float ax, float ay, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(ax, ay);
        rect.pivot = new Vector2(ax, ay);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    internal static GameObject Modal(string name, int order, out RectTransform safe)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.SetActive(false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        var backdrop = Block("Backdrop", root.transform, new Color(0.02f, 0.25f, 0.27f, 0.36f));
        Place(backdrop.rectTransform, 0, 0, 1, 1);
        safe = new GameObject("Safe Area", typeof(RectTransform), typeof(SafeAreaFitter)).GetComponent<RectTransform>();
        safe.SetParent(root.transform, false);
        Place(safe, 0, 0, 1, 1);
        return root;
    }

    internal static Image Block(string name, Transform parent, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        return image;
    }

    internal static void Round(Image image, Color color, bool border = false, float radius = 20f)
    {
        if (image == null) return;
        if (rounded == null) rounded = CreateRounded(false);
        if (border && edged == null) edged = CreateRounded(true);
        image.sprite = border ? edged : rounded;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 20f / radius;
        image.color = color;
    }

    internal static Image Tile(string name, Transform parent, Color color, float l, float b, float r, float t,
        bool border = false, float radius = 20f, bool raycast = false)
    {
        var image = Block(name, parent, color);
        Round(image, color, border, radius);
        Place(image.rectTransform, l, b, r, t);
        image.raycastTarget = raycast;
        return image;
    }

    internal static void DropShadow(Graphic target)
    {
        var shadow = target.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.10f, 0.20f, 0.16f, 0.23f);
        shadow.effectDistance = new Vector2(0, -5);
    }

    private static Sprite CreateRounded(bool border)
    {
        const int size = 64;
        const float radius = 20;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Rounded UI surface" };
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(0, Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius));
            float dy = Mathf.Max(0, Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius));
            float distance = Mathf.Min(Mathf.Min(x + 0.5f, size - x - 0.5f), Mathf.Min(y + 0.5f, size - y - 0.5f));
            if (dx > 0 && dy > 0) distance = radius - Mathf.Sqrt(dx * dx + dy * dy);
            byte shade = border ? (byte)Mathf.Lerp(222, 255, Mathf.Clamp01((distance - 2f) / 1.5f)) : (byte)255;
            pixels[y * size + x] = new Color32(shade, (byte)(shade - (255 - shade) * 0.12f),
                (byte)(shade - (255 - shade) * 0.35f), (byte)(Mathf.Clamp01(distance + 0.5f) * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100, 0,
            SpriteMeshType.FullRect, new Vector4(23, 23, 23, 23));
    }

    internal static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, float size)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        label.transform.SetParent(parent, false);
        if (font != null) label.font = font;
        label.fontSize = size;
        label.color = Ink;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    internal static TMP_Text Copy(string value, Transform parent, TMP_FontAsset font, float size,
        float l, float b, float r, float t, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var label = Label(value, parent, font, size);
        label.text = value;
        LayoutLabel(label, size, l, b, r, t, bold, alignment);
        return label;
    }

    internal static void LayoutLabel(TMP_Text label, float size, float l, float b, float r, float t,
        bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        if (label == null) return;
        Place(label.rectTransform, l, b, r, t);
        label.color = Ink;
        label.alignment = alignment;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * 0.74f;
        label.fontSizeMax = size;
        label.fontSize = size;
        label.margin = Vector4.zero;
        label.raycastTarget = false;
    }

    internal static TMP_Text Title(string caption, Transform parent, TMP_FontAsset font, float size,
        float l, float b, float r, float t)
    {
        var chip = Tile(caption + " title", parent, Lagoon, l, b, r, t, true, 26);
        var text = Copy(caption, chip.transform, font, size, 0.04f, 0, 0.96f, 1, true);
        text.color = Color.white;
        return text;
    }

    internal static Image Bar(Transform parent, float l, float b, float r, float t, Color fill)
    {
        var track = Tile("Progress track", parent, Parchment, l, b, r, t, radius: 11);
        return Tile("Progress", track.transform, fill, 0, 0, 0, 1, radius: 11);
    }

    internal static void Progress(Image fill, float amount)
    {
        if (fill == null) return;
        amount = Mathf.Clamp01(amount);
        fill.enabled = amount > 0;
        Place(fill.rectTransform, 0, 0, amount, 1);
    }

    internal static Button Action(string caption, Transform parent, TMP_FontAsset font, Color color, Action handler, out TMP_Text label)
    {
        var image = Block(caption, parent, color);
        Round(image, color, true, 18);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        if (handler != null) button.onClick.AddListener(() => handler());
        label = Label("Label", image.transform, font, 33);
        label.text = caption;
        LayoutLabel(label, 33, 0.03f, 0.02f, 0.97f, 0.98f, true);
        label.color = color == Gold || color == Sand || color == Cream ? Ink : Color.white;
        return button;
    }

    internal static void Reskin(Button button, Color color)
    {
        if (button == null) return;
        var old = button.targetGraphic;
        var image = old as Image;
        if (image == null || (image.gameObject != button.gameObject && !image.gameObject.activeSelf))
        {
            image = Tile("Button surface", button.transform, color, 0, 0, 1, 1, true, 16, true);
            image.transform.SetAsFirstSibling();
            if (old != null) old.enabled = false;
        }
        Round(image, color, true, 16);
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
    }

    internal static void UseHudButton(Button button, Texture2D texture, bool large, bool right, string caption, Sprite icon = null)
    {
        if (button == null) return;
        foreach (Transform child in button.transform) child.gameObject.SetActive(false);
        Reskin(button, Sand);
        var x = right ? 1f : 0f;
        float size = large ? 148 : 82;
        Box((RectTransform)button.transform, x, 0, right ? -27 : 27, large ? 28 : 197, size, size);
        if (texture != null) ResortArtwork.Picture(caption, button.transform, texture, 0.10f, 0.12f, 0.90f, 0.88f);
        else if (icon != null) ResortArtwork.Picture(caption, button.transform, icon, 0.19f, caption.Length > 0 ? 0.32f : 0.19f, 0.81f, 0.83f);
        if (caption.Length > 0 && texture == null)
            Copy(caption, button.transform, null, icon == null && !large ? 42 : 24, 0.04f, 0, 0.96f, icon == null ? 1 : 0.35f, true);
        DropShadow(button.targetGraphic);
    }
}
