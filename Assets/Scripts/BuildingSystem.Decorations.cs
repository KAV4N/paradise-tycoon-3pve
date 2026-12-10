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
        public TMP_Text titleText;
        public Button actionButton;
        public Image actionButtonImage;
        public TMP_Text actionButtonText;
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
        new DecorationItem { id = "decor1", displayName = "Decor 1", gemCost = 10, placementScale = 1f },
        new DecorationItem { id = "decor2", displayName = "Decor 2", gemCost = 15, placementScale = 1f },
        new DecorationItem { id = "decor3", displayName = "Decor 3", gemCost = 20, placementScale = 1f },
        new DecorationItem { id = "decor4", displayName = "Decor 4", gemCost = 25, placementScale = 1f },
        new DecorationItem { id = "decor5", displayName = "Decor 5", gemCost = 30, placementScale = 1f }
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
                new DecorationItem { id = "decor1", displayName = "Decor 1", gemCost = 10, placementScale = 1f },
                new DecorationItem { id = "decor2", displayName = "Decor 2", gemCost = 15, placementScale = 1f },
                new DecorationItem { id = "decor3", displayName = "Decor 3", gemCost = 20, placementScale = 1f },
                new DecorationItem { id = "decor4", displayName = "Decor 4", gemCost = 25, placementScale = 1f },
                new DecorationItem { id = "decor5", displayName = "Decor 5", gemCost = 30, placementScale = 1f }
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

        if (decorationScrollRect != null)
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

        RefreshDecorationsUI();
    }

    private void BuildDecorationUI()
    {
        if (decorationOverlay != null)
            return;

        decorationOverlay = new GameObject(
            "Decoration Shop Drawer",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster)
        );

        var canvas = decorationOverlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 95;

        var scaler = decorationOverlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;

        // Tapping anywhere above the bottom 1/3 drawer dismisses it.
        var backdropGo = ImageObject("Backdrop", decorationOverlay.transform, new Color(0f, 0f, 0f, 0.25f));
        Anchor(backdropGo.transform, 0f, 0.34f, 1f, 1f);
        var backdropBtn = backdropGo.AddComponent<Button>();
        backdropBtn.transition = Selectable.Transition.None;
        backdropBtn.targetGraphic = backdropGo.GetComponent<Image>();
        backdropBtn.onClick.AddListener(CloseDecorations);

        // Bottom 1/3 full-width drawer.
        var drawerGo = ImageObject("DrawerPanel", decorationOverlay.transform, new Color(0.055f, 0.14f, 0.18f, 0.97f));
        Anchor(drawerGo.transform, 0f, 0f, 1f, 0.34f);

        var topLine = ImageObject("TopAccent", drawerGo.transform, new Color(0.45f, 0.72f, 0.80f, 0.85f));
        Anchor(topLine.transform, 0f, 0.985f, 1f, 1f);

        // Header bar (title and close button only; Gems are already shown on the main HUD).
        var titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleGo.transform.SetParent(drawerGo.transform, false);
        Anchor(titleGo.transform, 0.02f, 0.82f, 0.85f, 0.97f);
        var titleTmp = titleGo.GetComponent<TextMeshProUGUI>();
        titleTmp.text = "ISLAND DECORATIONS";
        titleTmp.fontSize = 22f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.color = Color.white;
        titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
        titleTmp.raycastTarget = false;

        var closeGo = ImageObject("CloseButton", drawerGo.transform, new Color(0.75f, 0.25f, 0.22f, 1f));
        Anchor(closeGo.transform, 0.89f, 0.83f, 0.985f, 0.96f);
        var closeBtn = closeGo.AddComponent<Button>();
        closeBtn.targetGraphic = closeGo.GetComponent<Image>();
        closeBtn.onClick.AddListener(CloseDecorations);
        var closeTxtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        closeTxtGo.transform.SetParent(closeGo.transform, false);
        Anchor(closeTxtGo.transform, 0f, 0f, 1f, 1f);
        var closeTmp = closeTxtGo.GetComponent<TextMeshProUGUI>();
        closeTmp.text = "Close";
        closeTmp.fontSize = 18f;
        closeTmp.fontStyle = FontStyles.Bold;
        closeTmp.color = Color.white;
        closeTmp.alignment = TextAlignmentOptions.Center;
        closeTmp.raycastTarget = false;

        // Horizontal scroll view.
        var scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        scrollGo.transform.SetParent(drawerGo.transform, false);
        Anchor(scrollGo.transform, 0.01f, 0.02f, 0.99f, 0.81f);
        var scrollBg = scrollGo.GetComponent<Image>();
        scrollBg.color = new Color(0f, 0f, 0f, 0f);
        scrollBg.raycastTarget = true;

        var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewportGo.transform.SetParent(scrollGo.transform, false);
        var viewportRt = viewportGo.GetComponent<RectTransform>();
        viewportRt.anchorMin = Vector2.zero;
        viewportRt.anchorMax = Vector2.one;
        viewportRt.offsetMin = new Vector2(0f, 14f);
        viewportRt.offsetMax = Vector2.zero;

        var contentGo = new GameObject(
            "Content",
            typeof(RectTransform),
            typeof(HorizontalLayoutGroup),
            typeof(ContentSizeFitter)
        );
        contentGo.transform.SetParent(viewportRt, false);
        decorationContent = contentGo.GetComponent<RectTransform>();
        decorationContent.anchorMin = new Vector2(0f, 0f);
        decorationContent.anchorMax = new Vector2(0f, 1f);
        decorationContent.pivot = new Vector2(0f, 0.5f);
        decorationContent.anchoredPosition = Vector2.zero;
        decorationContent.sizeDelta = Vector2.zero;

        var hlg = contentGo.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(12, 12, 4, 4);
        hlg.spacing = 14f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        var fitter = contentGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        var scrollbar = CreateHorizontalScrollbar(scrollGo.GetComponent<RectTransform>());

        decorationScrollRect = scrollGo.GetComponent<ScrollRect>();
        decorationScrollRect.viewport = viewportRt;
        decorationScrollRect.content = decorationContent;
        decorationScrollRect.horizontal = true;
        decorationScrollRect.vertical = false;
        decorationScrollRect.movementType = ScrollRect.MovementType.Elastic;
        decorationScrollRect.scrollSensitivity = 30f;
        decorationScrollRect.horizontalScrollbar = scrollbar;
        decorationScrollRect.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

        RebuildDecorationCards();
        decorationOverlay.SetActive(false);
    }

    private static Scrollbar CreateHorizontalScrollbar(RectTransform parent)
    {
        var sbGo = new GameObject("Scrollbar Horizontal", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        var sbRt = sbGo.GetComponent<RectTransform>();
        sbRt.SetParent(parent, false);
        sbRt.anchorMin = new Vector2(0f, 0f);
        sbRt.anchorMax = new Vector2(1f, 0f);
        sbRt.pivot = new Vector2(0.5f, 0f);
        sbRt.anchoredPosition = Vector2.zero;
        sbRt.sizeDelta = new Vector2(0f, 10f);

        sbGo.GetComponent<Image>().color = new Color(0.05f, 0.10f, 0.14f, 0.65f);

        var slidingGo = new GameObject("Sliding Area", typeof(RectTransform));
        var slidingRt = slidingGo.GetComponent<RectTransform>();
        slidingRt.SetParent(sbRt, false);
        slidingRt.anchorMin = Vector2.zero;
        slidingRt.anchorMax = Vector2.one;
        slidingRt.offsetMin = Vector2.zero;
        slidingRt.offsetMax = Vector2.zero;

        var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        var handleRt = handleGo.GetComponent<RectTransform>();
        handleRt.SetParent(slidingRt, false);
        handleRt.offsetMin = Vector2.zero;
        handleRt.offsetMax = Vector2.zero;

        var handleImg = handleGo.GetComponent<Image>();
        handleImg.color = new Color(0.45f, 0.72f, 0.80f, 0.90f);

        var scrollbar = sbGo.GetComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.LeftToRight;
        scrollbar.handleRect = handleRt;
        scrollbar.targetGraphic = handleImg;
        return scrollbar;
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
        var cardGo = ImageObject($"Card_{key}", decorationContent, new Color(0.10f, 0.22f, 0.28f, 1f));
        var le = cardGo.AddComponent<LayoutElement>();
        le.minWidth = 185f;
        le.preferredWidth = 185f;

        var previewGo = new GameObject("Preview", typeof(RectTransform), typeof(Image));
        previewGo.transform.SetParent(cardGo.transform, false);
        Anchor(previewGo.transform, 0.08f, 0.34f, 0.92f, 0.94f);
        var previewImg = previewGo.GetComponent<Image>();
        previewImg.sprite = previewSprite;
        previewImg.preserveAspect = true;
        previewImg.raycastTarget = false;
        previewImg.color = previewSprite != null ? Color.white : new Color(1f, 1f, 1f, 0.15f);

        var nameGo = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
        nameGo.transform.SetParent(cardGo.transform, false);
        Anchor(nameGo.transform, 0.06f, 0.80f, 0.94f, 0.96f);
        var nameTmp = nameGo.GetComponent<TextMeshProUGUI>();
        nameTmp.text = displayName;
        nameTmp.fontSize = 15f;
        nameTmp.fontStyle = FontStyles.Bold;
        nameTmp.color = new Color(0.92f, 0.97f, 1f, 0.95f);
        nameTmp.alignment = TextAlignmentOptions.TopLeft;
        nameTmp.raycastTarget = false;

        var btnGo = ImageObject("ActionButton", cardGo.transform, new Color(0.85f, 0.34f, 0.08f, 1f));
        Anchor(btnGo.transform, 0.06f, 0.05f, 0.94f, 0.31f);
        var btn = btnGo.AddComponent<Button>();
        var btnImg = btnGo.GetComponent<Image>();
        btn.targetGraphic = btnImg;

        var btnTxtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        btnTxtGo.transform.SetParent(btnGo.transform, false);
        Anchor(btnTxtGo.transform, 0.05f, 0.05f, 0.95f, 0.95f);
        var btnTmp = btnTxtGo.GetComponent<TextMeshProUGUI>();
        btnTmp.fontSize = 16f;
        btnTmp.fontStyle = FontStyles.Bold;
        btnTmp.color = Color.white;
        btnTmp.alignment = TextAlignmentOptions.Center;
        btnTmp.raycastTarget = false;

        if (isNoDecoration)
        {
            btn.onClick.AddListener(() => TryClearDecoration());
        }
        else
        {
            var captured = item;
            btn.onClick.AddListener(() => OnDecorationCardClicked(captured));
        }

        decorationCards.Add(new DecorationCardView
        {
            isNoDecoration = isNoDecoration,
            item = item,
            previewImage = previewImg,
            titleText = nameTmp,
            actionButton = btn,
            actionButtonImage = btnImg,
            actionButtonText = btnTmp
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
        if (decorationOverlay == null || !decorationOverlay.activeSelf)
            return;

        foreach (var cardView in decorationCards)
        {
            if (cardView == null)
                continue;

            bool interactable;
            string caption;
            Color btnColor;

            if (cardView.isNoDecoration)
            {
                if (cardView.previewImage != null && cardView.previewImage.sprite != defaultDecorationSiteSprite)
                {
                    cardView.previewImage.sprite = defaultDecorationSiteSprite;
                    cardView.previewImage.color = defaultDecorationSiteSprite != null
                        ? Color.white
                        : new Color(1f, 1f, 1f, 0.15f);
                }

                bool isDefaultActive = string.IsNullOrEmpty(placedDecorationId);
                if (isDefaultActive)
                {
                    interactable = false;
                    caption = "Placed";
                    btnColor = new Color(0.32f, 0.35f, 0.38f, 0.75f);
                }
                else
                {
                    interactable = !waveActive;
                    caption = "Place";
                    btnColor = interactable
                        ? new Color(0.12f, 0.52f, 0.35f, 1f)
                        : new Color(0.32f, 0.35f, 0.38f, 0.75f);
                }
            }
            else
            {
                var item = cardView.item;
                if (item == null)
                    continue;

                if (cardView.previewImage != null && cardView.previewImage.sprite != item.sprite)
                {
                    cardView.previewImage.sprite = item.sprite;
                    cardView.previewImage.color = item.sprite != null ? Color.white : new Color(1f, 1f, 1f, 0.15f);
                }

                bool placed = IsDecorationPlaced(item.id);
                if (!item.owned)
                {
                    interactable = CanBuyDecoration(item);
                    caption = $"Buy - {item.gemCost} Gems";
                    btnColor = interactable
                        ? new Color(0.85f, 0.34f, 0.08f, 1f)
                        : new Color(0.32f, 0.35f, 0.38f, 0.75f);
                }
                else if (placed)
                {
                    interactable = false;
                    caption = "Placed";
                    btnColor = new Color(0.32f, 0.35f, 0.38f, 0.75f);
                }
                else
                {
                    interactable = CanPlaceDecoration(item);
                    caption = "Place";
                    btnColor = interactable
                        ? new Color(0.12f, 0.52f, 0.35f, 1f)
                        : new Color(0.32f, 0.35f, 0.38f, 0.75f);
                }
            }

            if (cardView.actionButton != null)
                cardView.actionButton.interactable = interactable;

            if (cardView.actionButtonImage != null)
                cardView.actionButtonImage.color = btnColor;

            if (cardView.actionButtonText != null)
            {
                cardView.actionButtonText.text = caption;
                cardView.actionButtonText.color = interactable
                    ? Color.white
                    : new Color(0.80f, 0.82f, 0.84f, 0.85f);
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
