using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Island decoration shop and placement on the Construction / default building site.
// Available only outside waves, purchased with Gems, and displayed in a bottom 1/3 horizontal drawer.
public partial class BuildingSystem
{
    [Serializable]
    public class DecorationItem
    {
        public string id;
        public string displayName;
        [Min(0)] public int gemCost = 10;
        public Sprite sprite;

        [Header("Optional fine-tuning")]
        public Vector2 placementOffset;
        [Min(0.1f)] public float placementScale = 1f;

        [HideInInspector] public bool owned;
    }

    private sealed class DecorationCardView
    {
        public bool isNoDecoration;
        public DecorationItem item;
        public Image previewImage;
        public LayoutElement size;
        public Button actionButton;
        public Image actionButtonImage;
        public TMP_Text actionButtonText;
        public Image gemIcon;
    }

    private const string DecorationSlotId = "Construction";
    private const string DecorationTexturesFolder = "Assets/Textures/Buildings/Decorations";

    // In 2048x2048 @ 100 PPU space, Default_building_site_nobg's diamond is ~15.76u wide
    // with its bottom tip ~7.13u below center. Slightly larger values ensure the white pad is covered.
    private const float DecorationTargetWidthUnits = 16.80f;
    private const float DecorationTargetBottomUnitsBelowCenter = 7.35f;

    [Header("Decorations - Gems (TUNING)")]
    public DecorationItem[] decorations =
    {
        new DecorationItem { id = "decor1", displayName = "Surfboards", gemCost = 10, placementScale = 1f },
        new DecorationItem { id = "decor2", displayName = "Sand Castle", gemCost = 15, placementScale = 1f },
        new DecorationItem { id = "decor3", displayName = "Tiki Totem", gemCost = 20, placementScale = 1f },
        new DecorationItem { id = "decor4", displayName = "Coconut Statue", gemCost = 25, placementScale = 1f },
        new DecorationItem { id = "decor5", displayName = "Tropical Urn", gemCost = 30, placementScale = 1f }
    };

    [SerializeField, HideInInspector] private string placedDecorationId;

    private BuildingSlot decorationSlot;
    private UnityAction decorationSlotListener;
    private Sprite defaultDecorationSiteSprite;
    private Vector3 defaultDecorationLocalPos;
    private Vector3 defaultDecorationLocalScale = Vector3.one;
    private bool hasDefaultDecorationTransform;

    private GameObject decorationOverlay;
    private RectTransform decorationContent;
    private ScrollRect decorationScrollRect;
    private HorizontalLayoutGroup decorationCardLayout;
    private float decorationViewportWidth;
    private readonly List<DecorationCardView> decorationCards = new List<DecorationCardView>();

    private void BindDecorationSlot(BuildingSlot slot)
    {
        if (slot == null || slot.buildingId != DecorationSlotId)
            return;

        if (decorationSlot != null && decorationSlotListener != null)
        {
            decorationSlot.onBuiltClicked.RemoveListener(decorationSlotListener);
            decorationSlot.onSiteClicked.RemoveListener(decorationSlotListener);
        }

        decorationSlot = slot;
        defaultDecorationSiteSprite = slot.siteSprite != null ? slot.siteSprite : slot.builtSprite;
        defaultDecorationLocalPos = slot.transform.localPosition;
        defaultDecorationLocalScale = slot.transform.localScale;
        hasDefaultDecorationTransform = true;

        decorationSlotListener = OpenDecorations;
        slot.onBuiltClicked.AddListener(decorationSlotListener);
        slot.onSiteClicked.AddListener(decorationSlotListener);
    }

    private void EnsureDecorationsInitialized()
    {
        if (decorations == null || decorations.Length == 0)
        {
            decorations = new[]
            {
                new DecorationItem { id = "decor1", displayName = "Surfboards", gemCost = 10, placementScale = 1f },
                new DecorationItem { id = "decor2", displayName = "Sand Castle", gemCost = 15, placementScale = 1f },
                new DecorationItem { id = "decor3", displayName = "Tiki Totem", gemCost = 20, placementScale = 1f },
                new DecorationItem { id = "decor4", displayName = "Coconut Statue", gemCost = 25, placementScale = 1f },
                new DecorationItem { id = "decor5", displayName = "Tropical Urn", gemCost = 30, placementScale = 1f }
            };
        }

        foreach (var item in decorations)
        {
            if (item != null && item.placementScale <= 0.001f)
                item.placementScale = 1f;
        }

#if UNITY_EDITOR
        LoadDecorationSpritesInEditor();
#endif
    }

#if UNITY_EDITOR
    [ContextMenu("Load Decoration Sprites")]
    private void LoadDecorationSpritesInEditor()
    {
        if (decorations == null)
            return;

        foreach (var item in decorations)
        {
            if (item == null || item.sprite != null || string.IsNullOrEmpty(item.id))
                continue;

            string assetPath = $"{DecorationTexturesFolder}/{item.id}.png";
            foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (asset is Sprite loadedSprite)
                {
                    item.sprite = loadedSprite;
                    break;
                }
            }
        }
    }
#endif

    public DecorationItem FindDecoration(string id)
    {
        if (decorations == null || string.IsNullOrEmpty(id))
            return null;

        foreach (var item in decorations)
        {
            if (item != null && item.id == id)
                return item;
        }

        return null;
    }

    public bool IsDecorationPlaced(string id) =>
        !string.IsNullOrEmpty(id) && placedDecorationId == id;

    public bool CanBuyDecoration(DecorationItem item)
    {
        if (waveActive || item == null || item.owned)
            return false;

        return gems >= item.gemCost;
    }

    public bool CanPlaceDecoration(DecorationItem item)
    {
        if (waveActive || item == null || !item.owned || item.sprite == null)
            return false;

        return !IsDecorationPlaced(item.id);
    }

    public bool TryBuyDecoration(DecorationItem item)
    {
        if (!CanBuyDecoration(item))
            return false;

        if (!SpendCurrencies(0, 0, 0, item.gemCost))
            return false;

        item.owned = true;

        OnChanged?.Invoke();
        RefreshHud();
        RefreshDecorationsUI();
        return true;
    }

    public bool TryPlaceDecoration(DecorationItem item)
    {
        if (!CanPlaceDecoration(item))
            return false;

        placedDecorationId = item.id;
        SyncDecorationArt();

        OnChanged?.Invoke();
        RefreshDecorationsUI();
        return true;
    }

    public bool TryClearDecoration()
    {
        if (waveActive || string.IsNullOrEmpty(placedDecorationId))
            return false;

        placedDecorationId = string.Empty;
        SyncDecorationArt();

        OnChanged?.Invoke();
        RefreshDecorationsUI();
        return true;
    }

    private void SyncDecorationArt()
    {
        if (decorationSlot == null)
            return;

        if (!hasDefaultDecorationTransform)
        {
            defaultDecorationLocalPos = decorationSlot.transform.localPosition;
            defaultDecorationLocalScale = decorationSlot.transform.localScale;
            hasDefaultDecorationTransform = true;
        }

        var placed = FindDecoration(placedDecorationId);
        if (placed != null && placed.owned && placed.sprite != null)
        {
            decorationSlot.builtSprite = placed.sprite;
            decorationSlot.siteSprite = placed.sprite;
            decorationSlot.SetBuilt(true);
            ApplyDecorationTransform(placed);
        }
        else if (defaultDecorationSiteSprite != null)
        {
            decorationSlot.transform.localPosition = defaultDecorationLocalPos;
            decorationSlot.transform.localScale = defaultDecorationLocalScale;
            decorationSlot.builtSprite = defaultDecorationSiteSprite;
            decorationSlot.siteSprite = defaultDecorationSiteSprite;
            decorationSlot.SetBuilt(true);
        }
    }

    private void ApplyDecorationTransform(DecorationItem item)
    {
        if (decorationSlot == null || item == null || item.sprite == null)
            return;

        Sprite sprite = item.sprite;
        float ppu = sprite.pixelsPerUnit > 0f ? sprite.pixelsPerUnit : 100f;
        float spriteWidthUnits = sprite.rect.width / ppu;
        float spriteHeightUnits = sprite.rect.height / ppu;

        float scaleMultiplier = spriteWidthUnits > 0.001f
            ? (DecorationTargetWidthUnits / spriteWidthUnits) * Mathf.Max(0.1f, item.placementScale)
            : 1f;

        Vector3 targetScale = new Vector3(
            defaultDecorationLocalScale.x * scaleMultiplier,
            defaultDecorationLocalScale.y * scaleMultiplier,
            defaultDecorationLocalScale.z
        );

        // Align the bottom tip of the decoration's sand diamond to the white pad's bottom edge.
        float targetBottomOffset = DecorationTargetBottomUnitsBelowCenter * defaultDecorationLocalScale.y;
        float pivotFromBottomUnits = sprite.pivot.y / ppu;
        float currentBottomOffset = pivotFromBottomUnits * targetScale.y;
        float pivotOffsetFromCenterX = ((sprite.rect.width * 0.5f) - sprite.pivot.x) / ppu * targetScale.x;

        decorationSlot.transform.localScale = targetScale;
        decorationSlot.transform.localPosition = new Vector3(
            defaultDecorationLocalPos.x + pivotOffsetFromCenterX + item.placementOffset.x,
            defaultDecorationLocalPos.y - targetBottomOffset + currentBottomOffset + item.placementOffset.y,
            defaultDecorationLocalPos.z
        );
    }

    public void OpenDecorations()
    {
        if (waveActive)
            return;

        EnsureDecorationsInitialized();
        CloseBuildingDetailOnly();

        if (decorationOverlay == null)
            BuildDecorationUI();

        decorationOverlay.SetActive(true);
        RefreshDecorationsUI();

        Canvas.ForceUpdateCanvases();
        ResizeDecorationCards();
        LayoutRebuilder.ForceRebuildLayoutImmediate(decorationContent);
        decorationScrollRect.StopMovement();
        decorationScrollRect.horizontalNormalizedPosition = 0f;
    }

    public void CloseDecorations()
    {
        if (decorationOverlay != null)
            decorationOverlay.SetActive(false);
    }

    private void CloseBuildingDetailOnly()
    {
        selected = null;
        if (overlay != null)
            overlay.SetActive(false);
    }

    private void UpdateDecorations()
    {
        if (decorationOverlay == null || !decorationOverlay.activeSelf)
            return;

        if (waveActive)
        {
            CloseDecorations();
            return;
        }

        ResizeDecorationCards();
        RefreshDecorationsUI();
    }

    // Island Decorations uses the shared landscape palette and respects the device safe area.
    private void BuildDecorationUI()
    {
        decorationOverlay = LandscapePanel.Modal("Island Decorations", 95, out var safe);

        var backdrop = decorationOverlay.transform.Find("Backdrop").GetComponent<Image>();
        backdrop.color = new Color(.02f, .20f, .22f, .18f);
        var dismiss = backdrop.gameObject.AddComponent<Button>();
        dismiss.transition = Selectable.Transition.None;
        dismiss.targetGraphic = backdrop;
        dismiss.onClick.AddListener(CloseDecorations);

        var drawer = LandscapePanel.Tile("Drawer", safe, LandscapePanel.Sand, .008f, 0, .992f, .35f,
            true, 28, true);
        LandscapePanel.DropShadow(drawer);
        var font = heading != null ? heading.font : null;
        var title = LandscapePanel.Copy("ISLAND DECORATIONS", drawer.transform, font, 34, .021f, .79f, .85f, .979f,
            true, TextAlignmentOptions.Left);
        title.color = LandscapePanel.Lagoon;

        var close = LandscapePanel.Action("Close", drawer.transform, font, LandscapePanel.Red, CloseDecorations, out _);
        LandscapePanel.Place((RectTransform)close.transform, .875f, .806f, .982f, .96f);

        var scrollArea = LandscapePanel.Block("Decoration scroll", drawer.transform, Color.clear);
        LandscapePanel.Place(scrollArea.rectTransform, .018f, .022f, .982f, .795f);
        decorationScrollRect = scrollArea.gameObject.AddComponent<ScrollRect>();

        var viewport = LandscapePanel.Container("Viewport", scrollArea.transform, 0, 0, 1, 1);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.offsetMin = new Vector2(0, 15);
        decorationContent = LandscapePanel.Container("Cards", viewport, 0, 0, 0, 1);
        decorationContent.pivot = new Vector2(0, .5f);

        decorationCardLayout = decorationContent.gameObject.AddComponent<HorizontalLayoutGroup>();
        decorationCardLayout.padding = new RectOffset(4, 4, 4, 6);
        decorationCardLayout.spacing = 18f;
        decorationCardLayout.childControlWidth = true;
        decorationCardLayout.childControlHeight = true;
        decorationCardLayout.childForceExpandWidth = false;
        decorationCardLayout.childForceExpandHeight = true;
        var contentSize = decorationContent.gameObject.AddComponent<ContentSizeFitter>();
        contentSize.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        decorationScrollRect.viewport = viewport;
        decorationScrollRect.content = decorationContent;
        decorationScrollRect.horizontal = true;
        decorationScrollRect.vertical = false;
        decorationScrollRect.movementType = ScrollRect.MovementType.Clamped;
        decorationScrollRect.scrollSensitivity = 42f;
        decorationScrollRect.horizontalScrollbar = CreateHorizontalScrollbar(scrollArea.rectTransform);
        decorationScrollRect.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        RebuildDecorationCards();
    }

    private static Scrollbar CreateHorizontalScrollbar(RectTransform parent)
    {
        var track = LandscapePanel.Tile("Decoration scrollbar", parent, LandscapePanel.Parchment, 0, 0, 1, 0,
            radius: 8, raycast: true);
        track.rectTransform.offsetMax = new Vector2(0, 12);
        var slide = LandscapePanel.Container("Sliding area", track.transform, 0, .12f, 1, .88f);
        var thumb = LandscapePanel.Tile("Thumb", slide, LandscapePanel.Lagoon, 0, 0, 1, 1, radius: 7, raycast: true);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.LeftToRight;
        scrollbar.handleRect = thumb.rectTransform;
        scrollbar.targetGraphic = thumb;
        return scrollbar;
    }

    private void ResizeDecorationCards()
    {
        float width = decorationScrollRect.viewport.rect.width;
        if (width <= 0f || Mathf.Approximately(width, decorationViewportWidth)) return;
        decorationViewportWidth = width;

        const int visibleCards = 6;
        float gaps = (visibleCards - 1) * decorationCardLayout.spacing + decorationCardLayout.padding.horizontal;
        float cardWidth = Mathf.Max(255f, (width - gaps) / visibleCards);
        foreach (var card in decorationCards)
        {
            card.size.minWidth = cardWidth;
            card.size.preferredWidth = cardWidth;
        }
    }

    private void RebuildDecorationCards()
    {
        if (decorationContent == null)
            return;

        foreach (var cardView in decorationCards)
        {
            if (cardView != null && cardView.actionButton != null)
                Destroy(cardView.actionButton.transform.parent.gameObject);
        }
        decorationCards.Clear();

        // First card: "No Decoration" to revert back to default_build_site.
        CreateDecorationCard("NoDecoration", "No Decoration", defaultDecorationSiteSprite, null, true);

        if (decorations != null)
        {
            foreach (var item in decorations)
            {
                if (item == null)
                    continue;

                string label = string.IsNullOrEmpty(item.displayName) ? item.id : item.displayName;
                CreateDecorationCard(item.id, label, item.sprite, item, false);
            }
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(decorationContent);
    }

    private void CreateDecorationCard(
        string key,
        string displayName,
        Sprite previewSprite,
        DecorationItem item,
        bool isNoDecoration)
    {
        var card = LandscapePanel.Tile($"Card {key}", decorationContent, LandscapePanel.Cream, 0, 0, 1, 1,
            true, 18);
        LandscapePanel.DropShadow(card);
        var size = card.gameObject.AddComponent<LayoutElement>();
        size.minWidth = size.preferredWidth = 255f;

        var font = heading != null ? heading.font : null;
        LandscapePanel.Copy(displayName, card.transform, font, 30, .06f, .795f, .94f, .973f,
            true, TextAlignmentOptions.Left);
        var preview = ResortArtwork.Picture("Preview", card.transform, previewSprite, .08f, .285f, .92f, .795f);

        Action onClick = isNoDecoration ? () => TryClearDecoration() : () => OnDecorationCardClicked(item);
        var action = LandscapePanel.Action("", card.transform, font, LandscapePanel.Lagoon, onClick, out var caption);
        LandscapePanel.Place((RectTransform)action.transform, .06f, .055f, .94f, .266f);
        var colors = action.colors;
        colors.disabledColor = Color.white;
        action.colors = colors;
        var gemIcon = ResortArtwork.Picture("Gems", action.transform, ResortArtwork.UI?.gems,
            .31f, .16f, .465f, .84f);
        gemIcon.enabled = false;

        decorationCards.Add(new DecorationCardView
        {
            isNoDecoration = isNoDecoration,
            item = item,
            previewImage = preview,
            size = size,
            actionButton = action,
            actionButtonImage = action.image,
            actionButtonText = caption,
            gemIcon = gemIcon
        });
    }

    private void OnDecorationCardClicked(DecorationItem item)
    {
        if (item == null || waveActive)
            return;

        if (!item.owned)
            TryBuyDecoration(item);
        else
            TryPlaceDecoration(item);
    }

    private void RefreshDecorationsUI()
    {
        if (decorationOverlay == null || !decorationOverlay.activeSelf) return;

        foreach (var card in decorationCards)
        {
            var item = card.item;
            Sprite preview = card.isNoDecoration ? defaultDecorationSiteSprite : item.sprite;
            if (card.previewImage.sprite != preview)
            {
                card.previewImage.sprite = preview;
                card.previewImage.enabled = preview != null;
            }

            bool equipped = card.isNoDecoration ? string.IsNullOrEmpty(placedDecorationId) : IsDecorationPlaced(item.id);
            bool buying = !card.isNoDecoration && !item.owned;
            bool canAct = card.isNoDecoration ? !equipped && !waveActive
                : buying ? CanBuyDecoration(item)
                : CanPlaceDecoration(item);
            bool showGem = buying && card.gemIcon.sprite != null;
            if (card.gemIcon.enabled != showGem)
            {
                card.gemIcon.enabled = showGem;
                LandscapePanel.Place(card.actionButtonText.rectTransform, showGem ? .47f : .03f, .02f, .97f, .98f);
                card.actionButtonText.alignment = showGem ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            }

            card.actionButton.interactable = canAct;
            if (equipped)
            {
                card.actionButtonImage.color = new Color32(45, 130, 80, 255);
                card.actionButtonText.text = "Equipped";
                card.actionButtonText.color = Color.white;
            }
            else
            {
                card.actionButtonImage.color = canAct ? LandscapePanel.Lagoon : LandscapePanel.Parchment;
                card.actionButtonText.text = buying ? (showGem ? item.gemCost.ToString() : $"{item.gemCost} Gems") : "Place";
                card.actionButtonText.color = canAct ? Color.white : LandscapePanel.Ink;
            }
        }
    }

    private void CaptureDecorationProgress(out string[] ownedIds, out string placedId)
    {
        var owned = new List<string>();
        if (decorations != null)
        {
            foreach (var item in decorations)
            {
                if (item != null && item.owned && !string.IsNullOrEmpty(item.id))
                    owned.Add(item.id);
            }
        }

        ownedIds = owned.ToArray();
        placedId = placedDecorationId ?? string.Empty;
    }

    private void ApplyDecorationProgress(string[] ownedIds, string placedId)
    {
        EnsureDecorationsInitialized();

        if (decorations != null)
        {
            foreach (var item in decorations)
            {
                if (item != null)
                    item.owned = false;
            }
        }

        if (ownedIds != null)
        {
            foreach (var id in ownedIds)
            {
                var item = FindDecoration(id);
                if (item != null)
                    item.owned = true;
            }
        }

        var placedItem = FindDecoration(placedId);
        placedDecorationId = placedItem != null && placedItem.owned ? placedItem.id : string.Empty;

        SyncDecorationArt();
        RefreshDecorationsUI();
    }

    private void CleanupDecorations()
    {
        if (decorationSlot != null && decorationSlotListener != null)
        {
            decorationSlot.onBuiltClicked.RemoveListener(decorationSlotListener);
            decorationSlot.onSiteClicked.RemoveListener(decorationSlotListener);
        }

        if (decorationOverlay != null)
            Destroy(decorationOverlay);
    }
}
