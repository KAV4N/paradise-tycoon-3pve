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

// One optional event per configured wave. Scene-authored prompt; no runtime UI construction.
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
    [Header("Existing S2 - optional prompt")]
    [SerializeField] private GameObject prompt;
    [SerializeField] private TMP_Text title, detail, boostLabel;
    [SerializeField] private Button moveButton, boostButton, ignoreButton;
    private bool triggered, dismissed;
    private BuildingSystem.Building target;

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

    private void Awake() { if (prompt != null) prompt.SetActive(false); }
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
        if (prompt != null) prompt.SetActive(visible);
        if (!visible) return;
        if (title != null) title.text = $"Sudden rush at {target.displayName}!";
        if (detail != null) detail.text = $"+{rushUnits} {target.needType.GetDisplayName()} over {rushDurationSeconds:0.#}s";
        if (moveButton != null) moveButton.interactable = workers != null && buildings.HasFreeWorkerSlot(target);
        if (boostButton != null) boostButton.interactable = !services.IsBoosted(target.needType) && buildings.energy >= services.BoostEnergyCost;
        if (boostLabel != null) boostLabel.text = $"Speed Up - {services.BoostEnergyCost} Energy";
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
