using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[Serializable]
public sealed class SuddenRushState
{
    public bool triggered, dismissed;
    public string targetId = "";
}

// One optional event per configured wave with a landscape HUD banner.
public sealed class SuddenRushEvent : MonoBehaviour
{
    [SerializeField] private GameStateManager gameState;
    [SerializeField] private WaveServicesComponent services;
    [SerializeField] private BuildingSystem buildings;
    [SerializeField] private WorkerAllocationUI workers;
    [Header("Tuning (wave time)")]
    [SerializeField, Min(1)] private int rushWave = 2;
    [SerializeField, Min(0)] private float rushTimeSeconds = 45;
    [SerializeField, Min(1)] private int rushUnits = 6;
    [SerializeField, Min(0.1f)] private float rushDurationSeconds = 10;
    [Header("Sudden Rush prompt")]
    [SerializeField] private GameObject prompt;
    [SerializeField] private TMP_Text title, detail, boostLabel;
    [SerializeField] private Button moveButton, boostButton, ignoreButton;
    private bool triggered, dismissed;
    private BuildingSystem.Building target;
    private RectTransform bannerRect;
    private Image rushArtwork;
    private BuildingSystem.Building illustratedTarget;
    private WaveUIController waveUI;
    private bool bannerBesideNeeds;

    // ---- save system ----
    public SuddenRushState Capture() => new SuddenRushState
    {
        triggered = triggered, dismissed = dismissed, targetId = target != null ? target.id : ""
    };

    public void Restore(SuddenRushState state)
    {
        triggered = dismissed = false; target = null;
        if (state != null)
        {
            triggered = state.triggered; dismissed = state.dismissed;
            if (!string.IsNullOrEmpty(state.targetId) && buildings != null) target = buildings.Find(state.targetId);
        }
        Refresh();
    }

    private void Awake()
    {
        if (prompt == null) return;
        prompt.SetActive(false);
        var safe = prompt.GetComponentInParent<SafeAreaFitter>(true);
        if (safe != null) ConfigureRushBanner(safe);
    }

    private void OnDestroy()
    {
        if (bannerRect != null) Destroy(bannerRect.gameObject);
    }

    private void ConfigureRushBanner(SafeAreaFitter safe)
    {
        var font = title != null ? title.font : null;
        waveUI = safe.GetComponentInParent<WaveUIController>();

        var card = LandscapePanel.Tile("Sudden Rush", safe.transform, LandscapePanel.Sand, 0, 0, 1, 1, true, 28, true);
        LandscapePanel.DropShadow(card);
        prompt = card.gameObject;
        prompt.SetActive(false);
        bannerRect = card.rectTransform;
        PositionRushBanner(false);

        // TODO ASSET Replace the building preview and alert marker with the illustrated Sudden Rush badge.
        rushArtwork = ResortArtwork.Picture("Rush building", card.transform, (Sprite)null, .032f, .445f, .19f, .95f);
        var alert = LandscapePanel.Tile("Rush alert", card.transform, LandscapePanel.Gold, .036f, .76f, .086f, .961f,
            radius: 24);
        LandscapePanel.Copy("!", alert.transform, font, 32, 0, 0, 1, 1, true);
        title = LandscapePanel.Copy("", card.transform, font, 44, .197f, .716f, .966f, .961f, true);
        title.color = LandscapePanel.Lagoon;
        detail = LandscapePanel.Copy("", card.transform, font, 32, .197f, .462f, .966f, .715f);

        moveButton = LandscapePanel.Action("Move Worker", card.transform, font, LandscapePanel.Red, null, out _);
        boostButton = LandscapePanel.Action("Boost", card.transform, font, LandscapePanel.Orange, null, out var boostCaption);
        ignoreButton = LandscapePanel.Action("Ignore", card.transform, font, LandscapePanel.Lagoon, null, out _);
        LandscapePanel.Place((RectTransform)moveButton.transform, .035f, .078f, .379f, .415f);
        LandscapePanel.Place((RectTransform)boostButton.transform, .399f, .078f, .676f, .415f);
        LandscapePanel.Place((RectTransform)ignoreButton.transform, .696f, .078f, .965f, .415f);

        LandscapePanel.Place(boostCaption.rectTransform, .21f, .35f, .962f, .965f);
        boostLabel = LandscapePanel.Copy("", boostButton.transform, font, 22, .21f, .036f, .962f, .37f, true);
        boostLabel.color = Color.white;
        ResortArtwork.Picture("Energy", boostButton.transform, ResortArtwork.UI?.energy, .035f, .17f, .205f, .83f);
    }

    private void PositionRushBanner(bool besideNeeds)
    {
        bannerBesideNeeds = besideNeeds;
        // Keep the action row above the wave status and outside the right-hand Needs panel.
        LandscapePanel.Place(bannerRect, besideNeeds ? .108f : .17f, 0, besideNeeds ? .505f : .83f, 0);
        bannerRect.offsetMin = new Vector2(0, 118);
        bannerRect.offsetMax = new Vector2(0, 362);
    }

    private void OnEnable()
    {
        if (services != null) services.BeforeTick += BeforeTick;
        if (gameState != null) gameState.StateChanged += OnState;
        if (moveButton != null) moveButton.onClick.AddListener(MoveHere);
        if (boostButton != null) boostButton.onClick.AddListener(Boost);
        if (ignoreButton != null) ignoreButton.onClick.AddListener(Dismiss);
    }
    private void OnDisable()
    {
        if (services != null) services.BeforeTick -= BeforeTick;
        if (gameState != null) gameState.StateChanged -= OnState;
        if (moveButton != null) moveButton.onClick.RemoveListener(MoveHere);
        if (boostButton != null) boostButton.onClick.RemoveListener(Boost);
        if (ignoreButton != null) ignoreButton.onClick.RemoveListener(Dismiss);
    }
    private void OnState(GameState state)
    {
        if (state == GameState.WAVE_INCOMING || state == GameState.AWAITING_WAVE)
        { triggered = dismissed = false; target = null; }
        Refresh();
    }
    private void BeforeTick(double seconds)
    {
        if (triggered || gameState == null || gameState.State != GameState.WAVE_ACTIVE ||
            gameState.WaveNumber != rushWave || buildings == null) return;
        var snapshot = services.Snapshot();
        if (snapshot == null) return;
        // Short test waves still receive the event; its arrivals may finish during drain.
        double start = System.Math.Min(rushTimeSeconds, services.ArrivalSeconds);
        if (snapshot.Elapsed + seconds < start) return;
        triggered = true;
        foreach (var building in buildings.buildings)
        {
            if (building == null || !building.unlocked || building.IsSpa || building.workers != 0 ||
                !buildings.HasFreeWorkerSlot(building) || !services.HasService(building.needType)) continue;
            target = building; break;
        }
        if (target == null) return; // MVP can have every building staffed: do not manufacture an unsolvable event.
        services.ScheduleRush(target.needType, rushUnits, System.Math.Max(start, snapshot.Elapsed), rushDurationSeconds);
        Refresh();
    }
    private void Update() { if (target != null && !dismissed) Refresh(); }
    private void Refresh()
    {
        bool active = gameState != null && gameState.State == GameState.WAVE_ACTIVE;
        bool visible = target != null && !dismissed && active;
        if (prompt != null && prompt.activeSelf != visible)
        {
            if (visible && bannerRect != null) bannerRect.SetAsLastSibling();
            prompt.SetActive(visible);
        }
        if (!visible) return;
        if (bannerRect != null)
        {
            bool besideNeeds = waveUI != null && waveUI.IsNeedsOpen;
            if (besideNeeds != bannerBesideNeeds) PositionRushBanner(besideNeeds);
            if (illustratedTarget != target)
            {
                illustratedTarget = target;
                var sprite = ResortArtwork.Illustration(target);
                rushArtwork.sprite = sprite;
                rushArtwork.enabled = sprite != null;
            }
        }
        if (title != null) title.text = $"Sudden rush at {target.displayName}!";
        if (detail != null) detail.text = $"+{rushUnits} {target.needType.GetDisplayName()} over {rushDurationSeconds:0.#}s";
        if (moveButton != null) moveButton.interactable = workers != null && buildings.HasFreeWorkerSlot(target);
        if (boostButton != null) boostButton.interactable = !services.IsBoosted(target.needType) && buildings.energy >= services.BoostEnergyCost;
        if (boostLabel != null) boostLabel.text = bannerRect != null
            ? $"{services.BoostEnergyCost} Energy" : $"Speed Up - {services.BoostEnergyCost} Energy";
    }
    private void MoveHere()
    {
        if (gameState.State != GameState.WAVE_ACTIVE || target == null || !buildings.HasFreeWorkerSlot(target)) return;
        workers.OpenForTarget(target);
        Dismiss();
    }
    private void Boost()
    {
        if (gameState.State == GameState.WAVE_ACTIVE && target != null && services.TryActivateBoost(target.needType)) Dismiss();
    }
    private void Dismiss() { dismissed = true; if (prompt != null) prompt.SetActive(false); }
}
