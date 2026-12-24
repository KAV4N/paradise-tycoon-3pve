using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// S3 Worker Allocation - shows Worker distribution and moves a Worker to another building
// (free and instant, before a wave and during a wave; during a wave closing returns to S2).
//
// The UI is made by you in the scene; this script only uses the references you assign
// and creates missing mobile layout helpers (scroll, global hire, side-by-side specialists) if omitted.
// [PT3-356] Zmenené: Landscape rozloženie je súčasťou triedy WorkerAllocationUI.
public sealed partial class WorkerAllocationUI : MonoBehaviour
{
    [Header("Model")]
    [Tooltip("Leave empty to find BuildingSystem automatically.")]
    [SerializeField] private BuildingSystem buildingSystem;
    [SerializeField] private GameStateManager gameStateManager;

    [Header("Your S3 Panel")]
    [Tooltip("The Panel you created for S3. It is hidden at start and shown when S3 opens.")]
    [SerializeField] private GameObject s3Panel;
    [SerializeField] private Button openButton;             // HUD button that opens S3 outside a wave
    [SerializeField] private Button closeButton;            // closes S3
    [SerializeField] private TMP_Text titleText;            // optional
    [SerializeField] private TMP_Text summaryText;          // optional: "Workers: 3 | Worker slots: 5"
    [SerializeField] private TMP_Text hintText;             // optional: tells the player what to tap next

    [Header("Rows & Scroll")]
    [SerializeField] private RectTransform rowContainer;    // parent with a Vertical Layout Group
    [SerializeField] private WorkerAllocationRow rowPrefab; // prefab with WorkerAllocationRow on its root
    [SerializeField] private ScrollRect scrollRect;         // optional: auto-created around rowContainer if omitted

    [Header("Specialists Side-by-Side (optional - auto-created if omitted)")]
    [SerializeField] private Button butlerButton;
    [SerializeField] private TMP_Text butlerText;
    [SerializeField] private Button captainButton;
    [SerializeField] private TMP_Text captainText;

    [Header("Row colors")]
    [SerializeField] private Color normalColor = new Color(0.10f, 0.22f, 0.28f);
    [SerializeField] private Color sourceColor = new Color(0.85f, 0.34f, 0.08f);
    [SerializeField] private Color targetColor = new Color(0.12f, 0.45f, 0.30f);

    [Header("Texts")]
    [SerializeField] private string moveHint = "Moving a Worker from {0}. Tap Move here to transfer them, or Cancel to stop.";

    private static readonly Color PickWorkerColor = new Color32(45, 93, 154, 255);
    private static readonly Color MoveWorkerColor = new Color32(33, 113, 67, 255);
    private static readonly Color DisabledWorkerActionColor = new Color32(101, 122, 124, 255);

    private readonly List<WorkerAllocationRow> rows = new List<WorkerAllocationRow>();
    private RectTransform specialistContainer;
    private BuildingSystem.Building source;
    private BuildingSystem.Building requestedDestination;
    private BuildingSystem.Building lastFrom, lastTo;
    private float feedbackUntil;
    private bool moving;
    private bool layoutInitialized;

    private void Update()
    {
        if (feedbackUntil <= 0 || Time.unscaledTime < feedbackUntil) return;
        feedbackUntil = 0;
        lastFrom = lastTo = null;
        if (CanvasVisible) Rebuild();
    }

    private int PreviewPercent(BuildingSystem.Building b, int workers)
    {
        float utilization = workers <= 0 ? buildingSystem.utilizationEmpty :
            1f + (workers >= 2 ? buildingSystem.utilizationSecond : 0f) +
            (workers >= 3 ? buildingSystem.utilizationThird : 0f);
        return Mathf.RoundToInt(utilization * buildingSystem.ManagerMultiplier(b) * 100f);
    }

    private void ShowPreview(WorkerAllocationRow row, BuildingSystem.Building b, int delta)
    {
        int workers = buildingSystem.GetWorkerCount(b);
        if (row.countText != null) row.countText.text = $"Workers {workers} -> {workers + delta}";
        if (row.speedText != null) row.speedText.text = $"Service {PreviewPercent(b, workers)}% -> {PreviewPercent(b, workers + delta)}%";
    }

    private void Awake()
    {
        if (buildingSystem == null)
        {
#if UNITY_2023_1_OR_NEWER
            buildingSystem = FindAnyObjectByType<BuildingSystem>();
#else
            buildingSystem = FindObjectOfType<BuildingSystem>();
#endif
        }

        EnsureMobileLayout();
        SetCanvasVisible(false);
    }

    private void SetCanvasVisible(bool visible)
    {
        // [PT3-356] Zmenené: Karta a prekrytie Staff sa zobrazujú spolu.
        if (staffOverlay != null) staffOverlay.SetActive(visible);
        if (s3Panel != null)
            s3Panel.SetActive(visible);
    }

    private bool CanvasVisible => s3Panel != null && s3Panel.activeInHierarchy;

    private void OnDestroy()
    {
        if (staffOverlay != null) Destroy(staffOverlay);
    }

    private void OnEnable()
    {
        if (buildingSystem == null)
        {
            Debug.LogError("WorkerAllocationUI: BuildingSystem not found.", this);
            return;
        }

        buildingSystem.OnWorkerAllocationRequested += Open;
        buildingSystem.OnChanged += OnModelChanged;
        if (gameStateManager != null) gameStateManager.StateChanged += OnWaveStateChanged;

        if (openButton != null) openButton.onClick.AddListener(OpenFromButton);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
    }

    private void OnDisable()
    {
        if (buildingSystem != null)
        {
            buildingSystem.OnWorkerAllocationRequested -= Open;
            buildingSystem.OnChanged -= OnModelChanged;
        }

        if (openButton != null) openButton.onClick.RemoveListener(OpenFromButton);
        if (closeButton != null) closeButton.onClick.RemoveListener(Close);
        if (gameStateManager != null) gameStateManager.StateChanged -= OnWaveStateChanged;
    }

    private void OpenFromButton() => Open(null);

    // Called by the HUD button (null) or by a building tap during a wave (that building is preselected).
    public void Open(BuildingSystem.Building preselected)
    {
        requestedDestination = null;
        EnsureMobileLayout();
        feedbackUntil = 0;
        lastFrom = lastTo = null;
        source = preselected != null && buildingSystem.GetWorkerCount(preselected) > 0 ? preselected : null;

        SetCanvasVisible(true);
        Rebuild();
        // [PT3-352] Zmenené: Otvorenie z budovy alebo potreby zobrazí jej riadok.
        ScrollToBuilding(preselected);
    }

    public void OpenForTarget(BuildingSystem.Building target)
    {
        if (target == null || !buildingSystem.HasFreeWorkerSlot(target)) return;
        Open(null);
        requestedDestination = target;
        Rebuild();
        ScrollToBuilding(target);
    }

    public void Close()
    {
        requestedDestination = null;
        source = null;
        if (buildingSystem != null) buildingSystem.CloseBoost();
        SetCanvasVisible(false);
    }

    private void OnModelChanged()
    {
        if (CanvasVisible && !moving)
            Rebuild();
    }

    private bool CanShop => gameStateManager != null && !buildingSystem.waveActive &&
        (gameStateManager.State == GameState.AWAITING_WAVE || gameStateManager.State == GameState.UPGRADE);

    private void OnWaveStateChanged(GameState state)
    {
        if (state == GameState.WAVE_INCOMING || state == GameState.WAVE_RESOLVING || state == GameState.WAVE_COMPLETE)
            Close();
        else if (CanvasVisible) Rebuild();
    }

    private void OnRowClicked(BuildingSystem.Building b)
    {
        if (requestedDestination != null)
        {
            if (b == requestedDestination || buildingSystem.GetWorkerCount(b) <= 0) return;
            source = b;
            b = requestedDestination;
            requestedDestination = null;
        }
        feedbackUntil = 0;
        lastFrom = lastTo = null;

        if (source == null)
        {
            if (buildingSystem.GetWorkerCount(b) > 0) source = b;
        }
        else if (source == b)
        {
            source = null;
        }
        else if (!buildingSystem.CanAddWorker(b))
        {
            // Building is full (no free slot): switch selection to it so a worker can be moved from it.
            if (buildingSystem.GetWorkerCount(b) > 0) source = b;
        }
        else
        {
            var from = source;
            bool moved;
            moving = true;
            try { moved = buildingSystem.TryMoveWorker(from, b); }
            finally { moving = false; }

            if (moved)
            {
                lastFrom = from;
                lastTo = b;
                feedbackUntil = Time.unscaledTime + 2.5f;
                source = null;
            }
            else if (buildingSystem.GetWorkerCount(b) > 0)
            {
                source = b;
            }
        }

        Rebuild();
    }

    private void Rebuild()
    {
        if (buildingSystem == null || rowContainer == null || rowPrefab == null)
            return;

        EnsureMobileLayout();

        foreach (var r in rows)
            if (r != null) { r.gameObject.SetActive(false); Destroy(r.gameObject); }

        rows.Clear();

        foreach (var b in buildingSystem.buildings)
        {
            if (b == null || !b.unlocked || b.IsSpa)
                continue;

            var row = Instantiate(rowPrefab, rowContainer);
            row.gameObject.SetActive(true);
            if (staffOverlay != null) StyleLandscapeRow(row, b);
            else ApplyMobileRowLayout(row);
            rows.Add(row);
            Fill(row, b);
        }

        if (specialistsSection != null) specialistsSection.SetActive(CanShop);
        RefreshSpecialists();

        if (titleText != null)
            titleText.text = CanShop ? "HIRE & ASSIGN" : "STAFF";

        if (summaryText != null)
        {
            int totalWorkers = buildingSystem.TotalWorkers;
            int freeSlots = Mathf.Max(0, buildingSystem.TotalWorkerSlots() - totalWorkers);
            summaryText.text = $"Workers {totalWorkers} / {buildingSystem.WorkerCap()}   Free slots {freeSlots}";
        }

        if (hintText != null)
            hintText.text = lastFrom != null && lastTo != null
                ? $"Worker moved: {lastFrom.displayName} -> {lastTo.displayName}"
                : requestedDestination != null ? $"Move Worker to {requestedDestination.displayName}: select a source building."
                : source == null ? string.Empty : string.Format(moveHint, source.displayName);

        LayoutRebuilder.ForceRebuildLayoutImmediate(rowContainer);
    }

    private void Fill(WorkerAllocationRow row, BuildingSystem.Building b)
    {
        int workers = buildingSystem.GetWorkerCount(b);
        int slots = buildingSystem.WorkerSlots(b);
        int percent = Mathf.RoundToInt(buildingSystem.ServiceMultiplier(b) * 100f);

        bool isSource = source == b;
        bool canReceive = source != null && !isSource && buildingSystem.CanAddWorker(b);
        if (row.nameText != null) row.nameText.text = $"{b.displayName} · Lv {b.level}";
        if (row.countText != null) row.countText.text = $"{(workers > 0 ? "Staffed" : "Unstaffed")} {workers} / {slots}";
        if (row.speedText != null) row.speedText.text = $"Service {percent}%";

        // [PT3-356] Zmenené: Stavy obsadenia, výkonu a presunu sú viditeľné v každom riadku.
        if (row.occupancyFill != null)
        {
            row.occupancyFill.color = workers > 0 ? LandscapePanel.Green : LandscapePanel.Gold;
            float occupancy = workers > 0 && slots > 0 ? (float)workers / slots : CanShop ? 0f : 1f;
            LandscapePanel.Progress(row.occupancyFill, occupancy);
        }
        if (row.serviceProgress != null)
        {
            row.serviceProgress.color = workers > 0 ? LandscapePanel.Green : LandscapePanel.Gold;
            LandscapePanel.Progress(row.serviceProgress, percent / 100f);
        }

        var workerAction = (Label: "Empty", Color: DisabledWorkerActionColor, Enabled: false);
        if (requestedDestination != null)
        {
            if (b == requestedDestination) workerAction = ("Destination", DisabledWorkerActionColor, false);
            else if (workers > 0) workerAction = ("Move Worker", MoveWorkerColor, true);
            else workerAction = ("No Worker", DisabledWorkerActionColor, false);
        }
        else if (isSource) workerAction = ("Cancel", LandscapePanel.Red, true);
        else if (canReceive) workerAction = ("Move here", MoveWorkerColor, true);
        else if (workers > 0) workerAction = ("Pick Worker", PickWorkerColor, true);

        if (row.actionText != null) row.actionText.text = workerAction.Label;

        bool disabled = source != null && !isSource && !canReceive && workers <= 0;
        if (row.rowImage != null)
            row.rowImage.color = staffOverlay != null
                ? (disabled ? LandscapePanel.Sand : Color.white)
                : (disabled ? new Color(0.07f, 0.12f, 0.14f, 0.95f) : normalColor);
        // [PT3-356] Zmenené: Farebný obrys ostáva iba v pôvodnom rozložení bez landscape karty.
        if (staffOverlay == null && row.selectionOutline != null)
        {
            row.selectionOutline.enabled = isSource || canReceive || b == requestedDestination;
            row.selectionOutline.effectColor = isSource ? sourceColor : targetColor;
        }
        if (isSource) ShowPreview(row, b, -1);

        if (row.button != null)
        {
            row.button.interactable = workerAction.Enabled;
            if (row.button.gameObject != row.gameObject && row.button.image != null)
                row.button.image.color = workerAction.Color;
            var captured = b;
            row.button.onClick.AddListener(() => OnRowClicked(captured));
        }

        FillHiring(row, b);
    }

    private void FillHiring(WorkerAllocationRow row, BuildingSystem.Building b)
    {
        // [PT3-349, PT3-356] Zmenené: Počas vlny ponúkni v Staff samostatný panel BOOST.
        if (!CanShop && staffOverlay != null)
        {
            if (row.hireWorkerButton != null)
            {
                bool hasBoost = buildingSystem.CanOpenBoost(b);
                row.hireWorkerButton.gameObject.SetActive(hasBoost);
                row.hireWorkerButton.interactable = hasBoost;
                if (row.hireWorkerText != null) row.hireWorkerText.text = "Boost";
                if (hasBoost) row.hireWorkerButton.onClick.AddListener(() => buildingSystem.OpenBoost(b));
            }
            if (row.hireManagerButton != null) row.hireManagerButton.gameObject.SetActive(false);
            return;
        }

        bool workerAllowed = CanShop && buildingSystem.CanHireWorker(b, out _);
        bool managerAllowed = CanShop && buildingSystem.CanHireManager(b, out _);

        if (row.hireWorkerButton != null)
        {
            row.hireWorkerButton.gameObject.SetActive(true);
            row.hireWorkerButton.interactable = workerAllowed;
            row.hireWorkerButton.onClick.AddListener(() => Hire(b, false));
        }
        if (row.hireWorkerText != null)
            row.hireWorkerText.text = $"Hire Worker · {buildingSystem.NextWorkerHireCost():N0} Coins";
        if (row.workerUnavailableText != null)
            row.workerUnavailableText.gameObject.SetActive(false);

        string managerTitle = buildingSystem.ManagerTitle(b);
        if (row.hireManagerButton != null)
        {
            row.hireManagerButton.gameObject.SetActive(true);
            row.hireManagerButton.interactable = managerAllowed;
            row.hireManagerButton.onClick.AddListener(() => Hire(b, true));
        }
        if (row.hireManagerText != null)
            row.hireManagerText.text = b.hasManager
                ? $"{managerTitle} · Hired"
                : $"Hire {managerTitle} · {buildingSystem.managerHireCost:N0} Coins";
        if (row.managerUnavailableText != null)
            row.managerUnavailableText.gameObject.SetActive(false);
    }

    private void RefreshSpecialists()
    {
        RefreshSpecialistButton(SpecialistType.Butler, butlerButton, butlerText);
        RefreshSpecialistButton(SpecialistType.Captain, captainButton, captainText);
    }

    private void RefreshSpecialistButton(SpecialistType specialist, Button button, TMP_Text label)
    {
        if (button == null && label == null) return;

        string title = buildingSystem.SpecialistTitle(specialist);
        bool hired = buildingSystem.HasSpecialist(specialist);
        bool allowed = CanShop && buildingSystem.CanHireSpecialist(specialist, out _);
        int cost = buildingSystem.SpecialistHireCost(specialist);

        if (button != null)
            button.interactable = allowed;

        if (label != null)
            label.text = hired
                ? $"{title}\nHired"
                : $"Hire {title}\n{cost:N0} Coins";
    }

    private void Hire(BuildingSystem.Building b, bool manager)
    {
        if (!CanShop) { Rebuild(); return; }
        source = null;
        feedbackUntil = 0;
        lastFrom = lastTo = null;
        bool hired = manager ? buildingSystem.TryHireManager(b) : buildingSystem.TryHireWorker(b);
        if (!hired) Rebuild(); // Successful purchases refresh through OnChanged.
    }

    private void HireSpecialist(SpecialistType specialist)
    {
        if (!CanShop) { Rebuild(); return; }
        source = null;
        feedbackUntil = 0;
        lastFrom = lastTo = null;
        if (!buildingSystem.TryHireSpecialist(specialist))
            Rebuild(); // Successful purchases refresh through OnChanged.
    }

    private RectTransform externalContainer;

    private void EnsureMobileLayout()
    {
        if (layoutInitialized) return;
        layoutInitialized = true;

        EnsureScrollRect();
        ConfigureLandscapeLayout();
        if (staffOverlay != null) BuildSpecialistsFooter();
        else EnsureSpecialistButtons();
    }

    private void EnsureScrollRect()
    {
        if (rowContainer == null) return;

        if (scrollRect == null)
            scrollRect = rowContainer.GetComponentInParent<ScrollRect>();

        if (scrollRect == null)
        {
            var parent = rowContainer.parent as RectTransform;
            if (parent != null)
            {
                int siblingIndex = rowContainer.GetSiblingIndex();

                // Wrap the original rowContainer rect in a VerticalLayoutGroup container so
                // GlobalHireWorkerBar (top), ScrollView (middle, flexible), and SpecialistsRow (bottom)
                // sit cleanly outside the scrollbar without overlapping.
                var bodyGo = new GameObject("StaffLayoutBody", typeof(RectTransform), typeof(VerticalLayoutGroup));
                var bodyRt = bodyGo.GetComponent<RectTransform>();
                bodyRt.SetParent(parent, false);
                bodyRt.SetSiblingIndex(siblingIndex);
                bodyRt.anchorMin = rowContainer.anchorMin;
                bodyRt.anchorMax = rowContainer.anchorMax;
                bodyRt.pivot = rowContainer.pivot;
                bodyRt.anchoredPosition = rowContainer.anchoredPosition;
                bodyRt.sizeDelta = rowContainer.sizeDelta;
                bodyRt.offsetMin = rowContainer.offsetMin;
                bodyRt.offsetMax = rowContainer.offsetMax;

                var bodyLayout = bodyGo.GetComponent<VerticalLayoutGroup>();
                bodyLayout.childControlWidth = true;
                bodyLayout.childControlHeight = true;
                bodyLayout.childForceExpandWidth = true;
                bodyLayout.childForceExpandHeight = false;
                bodyLayout.spacing = 10f;

                externalContainer = bodyRt;

                var scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(LayoutElement));
                var scrollRt = scrollGo.GetComponent<RectTransform>();
                scrollRt.SetParent(bodyRt, false);

                var scrollLe = scrollGo.GetComponent<LayoutElement>();
                scrollLe.flexibleHeight = 1f;
                scrollLe.minHeight = 120f;

                var scrollBg = scrollGo.GetComponent<Image>();
                scrollBg.color = new Color(0f, 0f, 0f, 0f);
                scrollBg.raycastTarget = true;

                var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
                var viewportRt = viewportGo.GetComponent<RectTransform>();
                viewportRt.SetParent(scrollRt, false);
                viewportRt.anchorMin = Vector2.zero;
                viewportRt.anchorMax = Vector2.one;
                viewportRt.offsetMin = new Vector2(0f, 0f);
                viewportRt.offsetMax = new Vector2(-18f, 0f);

                rowContainer.SetParent(viewportRt, false);
                rowContainer.anchorMin = new Vector2(0f, 1f);
                rowContainer.anchorMax = new Vector2(1f, 1f);
                rowContainer.pivot = new Vector2(0.5f, 1f);
                rowContainer.anchoredPosition = Vector2.zero;
                rowContainer.sizeDelta = new Vector2(0f, rowContainer.sizeDelta.y);

                var scrollbar = CreateVerticalScrollbar(scrollRt);

                scrollRect = scrollGo.GetComponent<ScrollRect>();
                scrollRect.viewport = viewportRt;
                scrollRect.content = rowContainer;
                scrollRect.verticalScrollbar = scrollbar;
                scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            }
        }
        else
        {
            externalContainer = scrollRect.transform.parent as RectTransform;
        }

        if (scrollRect != null)
        {
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.scrollSensitivity = 30f;
        }

        var fitter = rowContainer.GetComponent<ContentSizeFitter>();
        if (fitter == null) fitter = rowContainer.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private static Scrollbar CreateVerticalScrollbar(RectTransform parent)
    {
        var sbGo = new GameObject("Scrollbar Vertical", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        var sbRt = sbGo.GetComponent<RectTransform>();
        sbRt.SetParent(parent, false);
        sbRt.anchorMin = new Vector2(1f, 0f);
        sbRt.anchorMax = new Vector2(1f, 1f);
        sbRt.pivot = new Vector2(1f, 0.5f);
        sbRt.anchoredPosition = Vector2.zero;
        sbRt.sizeDelta = new Vector2(14f, 0f);

        var trackImg = sbGo.GetComponent<Image>();
        trackImg.color = new Color(0.05f, 0.10f, 0.14f, 0.65f);

        var slidingArea = new GameObject("Sliding Area", typeof(RectTransform));
        var slidingRt = slidingArea.GetComponent<RectTransform>();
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
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handleRt;
        scrollbar.targetGraphic = handleImg;
        return scrollbar;
    }

    private void EnsureSpecialistButtons()
    {
        if (butlerButton != null && captainButton != null)
        {
            butlerButton.onClick.AddListener(() => HireSpecialist(SpecialistType.Butler));
            captainButton.onClick.AddListener(() => HireSpecialist(SpecialistType.Captain));
            return;
        }

        RectTransform parent = externalContainer != null ? externalContainer : rowContainer;
        if (parent == null) return;

        var sectionGo = new GameObject("SpecialistsSection", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        var sectionRt = sectionGo.GetComponent<RectTransform>();
        sectionRt.SetParent(parent, false);
        if (scrollRect != null && scrollRect.transform.parent == parent)
            sectionRt.SetSiblingIndex(scrollRect.transform.GetSiblingIndex() + 1);

        var sectionBg = sectionGo.GetComponent<Image>();
        sectionBg.color = new Color(0.06f, 0.14f, 0.19f, 0.95f);

        var sectionLayout = sectionGo.GetComponent<VerticalLayoutGroup>();
        sectionLayout.padding = new RectOffset(10, 10, 8, 10);
        sectionLayout.spacing = 6f;
        sectionLayout.childControlWidth = true;
        sectionLayout.childControlHeight = true;
        sectionLayout.childForceExpandWidth = true;
        sectionLayout.childForceExpandHeight = false;

        var sectionLe = sectionGo.GetComponent<LayoutElement>();
        sectionLe.minHeight = 124f;
        sectionLe.preferredHeight = 124f;
        sectionLe.flexibleHeight = 0f;

        var dividerGo = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        dividerGo.GetComponent<RectTransform>().SetParent(sectionRt, false);
        dividerGo.GetComponent<Image>().color = new Color(0.45f, 0.72f, 0.80f, 0.65f);
        var dividerLe = dividerGo.GetComponent<LayoutElement>();
        dividerLe.minHeight = 2f;
        dividerLe.preferredHeight = 2f;

        var headerGo = new GameObject("SpecialistsHeader", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        headerGo.GetComponent<RectTransform>().SetParent(sectionRt, false);
        var headerText = headerGo.GetComponent<TextMeshProUGUI>();
        headerText.text = "SPECIALISTS (VIP)";
        headerText.alignment = TextAlignmentOptions.Center;
        headerText.fontSize = 18f;
        headerText.fontStyle = FontStyles.Bold;
        headerText.color = new Color(0.85f, 0.95f, 1f, 1f);
        if (titleText != null && titleText.font != null)
            headerText.font = titleText.font;
        var headerLe = headerGo.GetComponent<LayoutElement>();
        headerLe.minHeight = 24f;
        headerLe.preferredHeight = 24f;

        var rowGo = new GameObject("SpecialistsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        specialistContainer = rowGo.GetComponent<RectTransform>();
        specialistContainer.SetParent(sectionRt, false);

        var layout = rowGo.GetComponent<HorizontalLayoutGroup>();
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;
        layout.spacing = 12f;

        var le = rowGo.GetComponent<LayoutElement>();
        le.minHeight = 72f;
        le.preferredHeight = 72f;
        le.flexibleHeight = 1f;

        Button template = rowPrefab != null ? rowPrefab.hireManagerButton : null;

        if (butlerButton == null)
            butlerButton = CreateActionButton("HireButlerButton", specialistContainer, template, out butlerText);
        if (captainButton == null)
            captainButton = CreateActionButton("HireCaptainButton", specialistContainer, template, out captainText);

        butlerButton.onClick.AddListener(() => HireSpecialist(SpecialistType.Butler));
        captainButton.onClick.AddListener(() => HireSpecialist(SpecialistType.Captain));
    }

    private Button CreateActionButton(string name, RectTransform parent, Button template, out TMP_Text label)
    {
        Button btn;
        if (template != null)
        {
            btn = Instantiate(template, parent);
            btn.name = name;
            btn.onClick.RemoveAllListeners();
            label = btn.GetComponentInChildren<TMP_Text>(true);
        }
        else
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.GetComponent<RectTransform>().SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(0.16f, 0.36f, 0.44f, 1f);
            btn = go.GetComponent<Button>();

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.SetParent(go.transform, false);
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(8f, 4f);
            txtRt.offsetMax = new Vector2(-8f, -4f);

            label = txtGo.GetComponent<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 20f;
            label.color = Color.white;
        }

        var btnLe = btn.GetComponent<LayoutElement>();
        if (btnLe == null) btnLe = btn.gameObject.AddComponent<LayoutElement>();
        btnLe.flexibleWidth = 1f;
        btn.gameObject.SetActive(true);
        return btn;
    }

    private void ApplyMobileRowLayout(WorkerAllocationRow row)
    {
        if (row == null) return;

        const float rightButtonStart = 0.71f;
        var rowHlg = row.GetComponent<HorizontalLayoutGroup>();

        if (row.button == null || row.button.gameObject == row.gameObject)
        {
            if (row.button != null)
            {
                row.button.onClick.RemoveAllListeners();
                row.button.enabled = false;
            }

            var pickGo = new GameObject("PickMoveButton", typeof(RectTransform), typeof(Image), typeof(Button));
            var pickRt = pickGo.GetComponent<RectTransform>();
            pickRt.SetParent(row.transform, false);

            var pickBtn = pickGo.GetComponent<Button>();
            pickBtn.targetGraphic = pickGo.GetComponent<Image>();

            if (row.actionText != null)
            {
                var actionRt = row.actionText.rectTransform;
                actionRt.SetParent(pickRt, false);
                actionRt.anchorMin = Vector2.zero;
                actionRt.anchorMax = Vector2.one;
                actionRt.pivot = new Vector2(0.5f, 0.5f);
                actionRt.offsetMin = new Vector2(6f, 4f);
                actionRt.offsetMax = new Vector2(-6f, -4f);
                row.actionText.alignment = TextAlignmentOptions.Center;
            }

            row.button = pickBtn;
        }

        if (rowHlg != null)
        {
            if (row.hireWorkerButton != null) row.hireWorkerButton.transform.SetAsFirstSibling();
            if (row.hireManagerButton != null)
            {
                int idx = row.hireWorkerButton != null ? row.hireWorkerButton.transform.GetSiblingIndex() + 1 : 0;
                row.hireManagerButton.transform.SetSiblingIndex(idx);
            }

            var btnRt = row.button.GetComponent<RectTransform>();
            btnRt.SetAsLastSibling();
            var le = row.button.GetComponent<LayoutElement>();
            if (le == null) le = row.button.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 150f;
            le.preferredWidth = 170f;
            le.flexibleHeight = 1f;
        }
        else
        {
            var btnRt = row.button.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(rightButtonStart, 0f);
            btnRt.anchorMax = Vector2.one;
            btnRt.pivot = new Vector2(0.5f, 0.5f);
            btnRt.offsetMin = new Vector2(6f, 6f);
            btnRt.offsetMax = new Vector2(-6f, -6f);

            PlaceButtonInSlot(row.nameText != null ? row.nameText.rectTransform : null, 0.015f, 0.280f);
            PlaceButtonInSlot(row.countText != null ? row.countText.rectTransform : null, 0.280f, 0.470f);
            PlaceButtonInSlot(row.speedText != null ? row.speedText.rectTransform : null, 0.470f, 0.690f);

            PlaceButtonInSlot(row.hireWorkerButton != null ? row.hireWorkerButton.GetComponent<RectTransform>() : null, 0.015f, 0.345f);
            PlaceButtonInSlot(row.hireManagerButton != null ? row.hireManagerButton.GetComponent<RectTransform>() : null, 0.360f, 0.690f);
            ShiftControlLeft(row.workerUnavailableText != null ? row.workerUnavailableText.rectTransform : null, rightButtonStart - 0.02f);
            ShiftControlLeft(row.managerUnavailableText != null ? row.managerUnavailableText.rectTransform : null, rightButtonStart - 0.02f);
        }
    }

    private static void PlaceButtonInSlot(RectTransform rt, float minX, float maxX)
    {
        if (rt == null) return;
        rt.anchorMin = new Vector2(minX, rt.anchorMin.y);
        rt.anchorMax = new Vector2(maxX, rt.anchorMax.y);
        rt.offsetMin = new Vector2(4f, rt.offsetMin.y);
        rt.offsetMax = new Vector2(-4f, rt.offsetMax.y);
    }

    private static void ShiftControlLeft(RectTransform rt, float maxRightAnchor)
    {
        if (rt == null) return;

        if (rt.anchorMax.x > maxRightAnchor)
        {
            float scale = maxRightAnchor / rt.anchorMax.x;
            rt.anchorMin = new Vector2(rt.anchorMin.x * scale, rt.anchorMin.y);
            rt.anchorMax = new Vector2(maxRightAnchor, rt.anchorMax.y);
            rt.offsetMin = new Vector2(rt.offsetMin.x * scale, rt.offsetMin.y);
            rt.offsetMax = new Vector2(rt.offsetMax.x * scale, rt.offsetMax.y);
        }
        else if (Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x) && rt.anchorMin.x > maxRightAnchor * 0.5f)
        {
            rt.anchorMin = new Vector2(rt.anchorMin.x * maxRightAnchor, rt.anchorMin.y);
            rt.anchorMax = new Vector2(rt.anchorMax.x * maxRightAnchor, rt.anchorMax.y);
        }
    }
}
