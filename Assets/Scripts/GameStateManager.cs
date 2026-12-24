using System;
using UnityEngine;

// the sole Unity owner of wave lifecycle, using the original GameState/GameData.
public class GameStateManager : MonoBehaviour
{
    [SerializeField] private GameData game_data;
    [SerializeField] private BuildingSystem buildings;
    [SerializeField] private WaveUIController waveUI;
    [Header("Scene components - drag the task objects here")]
    [SerializeField] private WaveModelComponent waveModel;
    [SerializeField] private WaveStatesComponent states;
    [SerializeField] private WaveServicesComponent services;
    [Header("Next wave forecast")]
    [SerializeField] private WavePreparationUI preparationUI;
    [Header("Ship")]
    [SerializeField] private ShipController ship; // SHIP: optional, drag the ShipController object here
    [Header("Wave results")]
    [SerializeField] private WaveRewardsComponent waveRewards;
    [SerializeField] private NeedStatusMonitor needStatusMonitor;
    [Header("Wave complete (S4) and recommended investment (S5)")]
    [SerializeField] private WaveCompleteUI waveCompleteUI;
    [SerializeField] private UpgradeRecommendationUI upgradeUI;
    [Header("lifecycle")]
    [SerializeField, Min(0)] private float incomingSeconds = 3;
    private float incomingRemaining;
    private int waveNumber = 1;
    private int lastEnergyRewardedWave;
    private bool allComplete;
    private bool ready;
    // Data of the wave that just ended, kept until the player leaves S4 / S5.
    private WaveResult completedResult;
    private bool completedRewardsClaimed;
    private WaveSnapshot completedSnapshot;
    private UpgradeOffer pendingOffer;
    private string pendingReason = "";
    private bool applicationPaused, focusLost, automaticallyPaused;
    public GameState State => states != null ? states.State : GameState.AWAITING_WAVE;
    public int WaveNumber => waveNumber;
    public bool AllWavesComplete => allComplete;
    public bool IsReady => ready;
    public int LastEnergyRewardedWave => lastEnergyRewardedWave;
    public bool CanSave => ready;
    public bool IsWaveIncoming => State == GameState.WAVE_INCOMING ||
        (State == GameState.WAVE_PAUSED && states.PausedFrom == GameState.WAVE_INCOMING);
    // True while a wave is running, paused or showing its result (anything that has wave progress to save).
    public bool IsWaveInProgress =>
        State == GameState.WAVE_ACTIVE || State == GameState.WAVE_RESOLVING || State == GameState.WAVE_COMPLETE ||
        (State == GameState.WAVE_PAUSED && states.PausedFrom != GameState.WAVE_INCOMING);
    public WaveSnapshot CurrentSnapshot { get; private set; }
    public event Action<GameState> StateChanged;
    public event Action<WaveSnapshot> ProgressChanged;

    private void Start()
    {
        if (game_data == null) game_data = GetComponent<GameData>();
        if (game_data == null || buildings == null || waveUI == null || waveModel == null ||
            states == null || services == null || !services.IsConfigured || waveModel.Count == 0 ||
            preparationUI == null || !preparationUI.IsConfigured || waveRewards == null || !waveRewards.IsConfigured)
        {
            Debug.LogError("Assign GameData, Buildings, Wave UI and all three task components; configure the wave list and service Buildings reference.", this);
            enabled = false;
            return;
        }
        if (waveCompleteUI == null || !waveCompleteUI.IsConfigured || upgradeUI == null || !upgradeUI.IsConfigured)
        {
            Debug.LogError("Assign Wave Complete UI (S4) and Upgrade Recommendation UI (S5) and fill in their required references.", this);
            enabled = false;
            return;
        }
        try { waveRewards.ValidateConfiguration(); }
        catch (Exception exception) { Debug.LogError("Wave rewards: " + exception.Message, this); enabled = false; return; }
        ready = true;
        buildings.BindBoostSource(services);
        // [PT3-351, PT3-352] Zmenené: Zapoj importovaný HUD pred prvým vykreslením vlny.
        waveUI.BindPreparation(preparationUI);
        waveUI.BindStaff(buildings);
        buildings.BoostRequested += OnBoostRequested;
        states.Changed += ApplyState;
        waveUI.StartWaveRequested += StartWave;
        waveUI.FlowActionRequested += FlowAction;
        buildings.OnChanged += RefreshForecast;
        buildings.OnChanged += RefreshUpgradeOffer;
        waveCompleteUI.ContinueRequested += ContinueFromWaveComplete;
        upgradeUI.UpgradeNowRequested += UpgradeNow;
        upgradeUI.LaterRequested += FinishUpgrade;
        ApplyState(State);
        RefreshForecast();
    }

    // ---- save system ----

    // Snapshot of the running wave (queues, timers, boosts). Null when no wave has progress yet
    // (between waves, or the ship is still arriving: that wave simply starts again).
    public WaveRuntimeSave CaptureWave()
    {
        if (!ready || !IsWaveInProgress || !services.HasWave) return null;
        var queues = services.CaptureWave();
        if (queues == null) return null;
        return new WaveRuntimeSave { services = queues, boosts = services.CaptureBoosts() };
    }

    // Loaded between waves.
    public void RestoreWaveProgress(int savedWaveNumber, bool savedAllComplete, int savedLastEnergyWave)
    {
        if (!ready || (State != GameState.AWAITING_WAVE && State != GameState.UPGRADE)) return;
        waveNumber = Mathf.Clamp(savedWaveNumber, 1, Mathf.Max(1, waveModel.Count));
        allComplete = savedAllComplete;
        lastEnergyRewardedWave = savedLastEnergyWave;
        pendingOffer = null; pendingReason = "";
        states.TryEnter(GameState.AWAITING_WAVE);
        ApplyState(State);
        RefreshForecast();
    }

    // Keep the wave paused until the save system finishes restoring its other state.
    public bool RestoreWave(int savedWaveNumber, int savedLastEnergyWave, WaveRuntimeSave save)
    {
        if (!ready || State != GameState.AWAITING_WAVE || save == null) return false;
        try
        {
            var definition = waveModel.Get(savedWaveNumber);
            if (!services.RestoreWave(definition, save.services, save.boosts)) return false;
        }
        catch (ArgumentException) { return false; }

        waveNumber = savedWaveNumber;
        allComplete = false;
        lastEnergyRewardedWave = savedLastEnergyWave;
        completedResult = null; completedSnapshot = null;
        completedRewardsClaimed = false;
        pendingOffer = null; pendingReason = "";
        buildings.Close();
        waveUI.SetCustomerFeedback(null, null);

        Publish(true);
        if (ship != null) ship.PlaceAtDock(CurrentSnapshot.ArrivalsClosed);
        automaticallyPaused = false;
        states.RestorePaused(); // -> ApplyState(WAVE_PAUSED)
        return true;
    }

    internal void ResumeRestoredWave()
    {
        automaticallyPaused = true;
        CheckApplicationPause();
    }

    public void StartWave()
    {
        if (!ready || !isActiveAndEnabled || State != GameState.AWAITING_WAVE || allComplete) return;
        try
        {
            services.BeginWave(waveModel.Get(waveNumber));
        }
        catch (ArgumentException exception) { Debug.LogError("Wave configuration: " + exception.Message, this); return; }
        buildings.Close();
        completedResult = null; completedSnapshot = null;
        completedRewardsClaimed = false;
        pendingOffer = null; pendingReason = "";
        waveUI.SetCustomerFeedback(null, null);
        incomingRemaining = Mathf.Max(0, incomingSeconds);
        Publish(true);
        states.TryEnter(GameState.WAVE_INCOMING);
        if (ship != null) ship.Arrive(); // SHIP: spawn and sail to the dock
        CheckApplicationPause();
    }

    private void Update()
    {
        if (!ready) return;
        switch (State)
        {
            case GameState.WAVE_INCOMING:
                // SHIP: wait for the ship to arrive; fall back to the timer if no ship is assigned
                if (ship != null)
                {
                    if (ship.HasArrived) states.TryEnter(GameState.WAVE_ACTIVE);
                }
                else
                {
                    incomingRemaining -= Time.deltaTime;
                    if (incomingRemaining <= 0) states.TryEnter(GameState.WAVE_ACTIVE);
                }
                break;
            case GameState.WAVE_ACTIVE:
                services.Tick(Time.deltaTime);
                Publish(false);
                if (ship != null && CurrentSnapshot.ArrivalsClosed) ship.SetEmpty(); // SHIP: all guests are out
                if (services.IsComplete) states.TryEnter(GameState.WAVE_RESOLVING, true);
                break;
            case GameState.WAVE_RESOLVING:
                if (ship != null) ship.Depart(); // SHIP: sail back to the spawn point
                EvaluateWaveResult();            // Evaluate and award Energy before ClearWave.
                states.TryEnter(GameState.WAVE_COMPLETE); // S4 stays open until the player presses Continue.
                if (completedResult == null) ContinueFromWaveComplete(); // nothing to rate -> no S4
                break;
        }
    }

    private void Publish(bool rebuild)
    {
        CurrentSnapshot = services.Snapshot();
        waveUI.RenderWave(CurrentSnapshot, rebuild);
        ProgressChanged?.Invoke(CurrentSnapshot);

        // Optional debug: live satisfaction roughly once per 60 frames. Delete after testing.
        if (waveRewards != null && !rebuild && Time.frameCount % 60 == 0)
            Debug.Log($"[Wave {CurrentSnapshot.Number}] live satisfaction: {waveRewards.EvaluateLive(CurrentSnapshot):F1}");
    }

    private void RefreshForecast()
    {
        if (!ready || (State != GameState.AWAITING_WAVE && State != GameState.UPGRADE) || allComplete) return;
        try
        {
            var forecast = services.Forecast(waveModel.Get(waveNumber));
            waveUI.RenderWave(forecast, true);
            preparationUI.RenderForecast(forecast);
        }
        catch (ArgumentException exception) { Debug.LogError("Wave configuration: " + exception.Message, this); }
    }

    private void ApplyState(GameState state)
    {
        game_data.SetState(state);
        bool canUpgrade = state == GameState.AWAITING_WAVE || state == GameState.UPGRADE;
        buildings.SetWaveActive(!canUpgrade);
        buildings.SetBoostAllowed(state == GameState.WAVE_ACTIVE);
        // [PT3-352] Zmenené: Z mapy a Needs možno otvoriť Staff počas obsluhy.
        buildings.SetWorkerAllocationAvailable(state == GameState.WAVE_ACTIVE || state == GameState.WAVE_PAUSED);
        preparationUI.ApplyState(state, allComplete);
        waveUI.ApplyGameState(state, waveNumber, allComplete);
        if (ship != null) ship.SetPaused(state == GameState.WAVE_PAUSED); // SHIP: freeze ship while paused
        RenderResultScreens(state);
        StateChanged?.Invoke(state);
    }

    public void PauseWave()
    {
        automaticallyPaused = false;
        states.TryEnter(GameState.WAVE_PAUSED);
    }
    public void ResumeWave()
    {
        if (applicationPaused || focusLost) return;
        automaticallyPaused = false;
        states.Resume();
    }
    // S4 -> S5. Coins and Reputation are credited only when Claim Rewards is pressed.
    private void ContinueFromWaveComplete()
    {
        if (!ready || State != GameState.WAVE_COMPLETE) return;
        if (completedResult != null)
        {
            if (completedRewardsClaimed) return;
            // Mark before wallet callbacks: repeated/reentrant clicks cannot pay twice.
            completedRewardsClaimed = true;
            buildings.AddRewards(completedResult.Coins, completedResult.Materials, completedResult.Reputation,
                completedResult.ResortValue);
        }
        allComplete = waveNumber >= waveModel.Count;
        if (!allComplete) waveNumber++;

        pendingOffer = null; pendingReason = "";
        if (!allComplete &&
            UpgradeRecommender.TryRecommend(buildings, completedSnapshot, waveRewards.EvaluateNeed, out var offer, out var reason))
        {
            pendingOffer = offer; pendingReason = reason;
        }

        services.ClearWave();
        if (!states.TryEnter(GameState.UPGRADE)) return;
        // After the last wave, or when everything is maxed, there is nothing to recommend.
        if (pendingOffer == null) FinishUpgrade();
    }

    // S5 -> next wave. Reached by "Later" and after a successful "Upgrade Now".
    private void FinishUpgrade()
    {
        if (!ready || State != GameState.UPGRADE) return;
        pendingOffer = null; pendingReason = "";
        states.TryEnter(GameState.AWAITING_WAVE);
        RefreshForecast();
    }

    private void UpgradeNow()
    {
        if (!ready || State != GameState.UPGRADE || pendingOffer == null) return;
        var offer = pendingOffer;
        pendingOffer = null; // OnChanged fires inside TryUpgrade; S5 must not re-render with the next level.
        if (buildings.TryUpgrade(offer.Building)) { FinishUpgrade(); return; }
        pendingOffer = offer;
        RefreshUpgradeOffer(); // not affordable (anymore): update the panel instead of closing it
    }

    // Keeps S5 live while it is open (Coins / Materials changed).
    private void RefreshUpgradeOffer()
    {
        if (!ready || State != GameState.UPGRADE || pendingOffer == null) return;
        if (!buildings.TryGetUpgradeOffer(pendingOffer.Building, out var fresh)) return;
        pendingOffer = fresh;
        upgradeUI.Show(fresh, pendingReason);
    }

    private void RenderResultScreens(GameState state)
    {
        if (state == GameState.WAVE_COMPLETE && completedResult != null) waveCompleteUI.Show(completedResult);
        else waveCompleteUI.Hide();

        if (state == GameState.UPGRADE && pendingOffer != null) upgradeUI.Show(pendingOffer, pendingReason);
        else upgradeUI.Hide();
    }

    // Final wave evaluation. Must run before ContinueFromWaveComplete(), which clears the wave.
    private void EvaluateWaveResult()
    {
        completedResult = null; completedSnapshot = null;
        if (waveRewards == null) return;
        var snapshot = services.Snapshot();
        // A wave with no available services has no customers to rate.
        if (snapshot == null || !snapshot.IsComplete || snapshot.Total == 0) return;
        try
        {
            var result = waveRewards.Prepare(snapshot);
            waveRewards.AddBreakdown(result, snapshot, needStatusMonitor);
            completedResult = result;       // shown on S4
            completedSnapshot = snapshot;   // used by the S5 recommendation
            if (lastEnergyRewardedWave == result.WaveNumber) return;
            lastEnergyRewardedWave = result.WaveNumber;
            buildings.AddEnergy(result.Energy);
        }
        catch (Exception exception) { Debug.LogError("Wave result: " + exception.Message, this); }
    }

    private void FlowAction()
    {
        switch (State)
        {
            case GameState.WAVE_INCOMING:
            case GameState.WAVE_ACTIVE: PauseWave(); break;
            case GameState.WAVE_PAUSED: ResumeWave(); break;
        }
    }
    // Energy boost pressed in the building panel. Only while guests are being served (not paused / incoming).
    private void OnBoostRequested(BuildingSystem.Building building)
    {
        if (!ready || building == null || State != GameState.WAVE_ACTIVE) return;
        services.TryActivateBoost(building.needType);
    }

    // Integration point for future Worker/boost tasks; active work is never reset.
    public void SetServiceSpeed(NeedType need, double multiplier) { services?.SetSpeedMultiplier(need, multiplier); }

    private void OnApplicationPause(bool paused) { applicationPaused = paused; CheckApplicationPause(); }
    private void OnApplicationFocus(bool focused) { focusLost = !focused; CheckApplicationPause(); }
    private void CheckApplicationPause()
    {
        if (!ready) return;
        if (applicationPaused || focusLost)
        {
            if (State == GameState.WAVE_INCOMING || State == GameState.WAVE_ACTIVE)
            {
                automaticallyPaused = true;
                states.TryEnter(GameState.WAVE_PAUSED);
            }
        }
        else if (automaticallyPaused)
        {
            automaticallyPaused = false;
            states.Resume();
        }
    }
    private void OnDisable()
    {
        if (ready && (State == GameState.WAVE_ACTIVE || State == GameState.WAVE_INCOMING)) PauseWave();
    }
    private void OnDestroy()
    {
        if (states != null) states.Changed -= ApplyState;
        if (waveUI != null) { waveUI.StartWaveRequested -= StartWave; waveUI.FlowActionRequested -= FlowAction; }
        if (buildings != null) { buildings.OnChanged -= RefreshForecast; buildings.OnChanged -= RefreshUpgradeOffer; buildings.BoostRequested -= OnBoostRequested; }
        if (waveCompleteUI != null) waveCompleteUI.ContinueRequested -= ContinueFromWaveComplete;
        if (upgradeUI != null) { upgradeUI.UpgradeNowRequested -= UpgradeNow; upgradeUI.LaterRequested -= FinishUpgrade; }
    }
}

[Serializable]
public sealed class WaveRuntimeSave
{
    public WaveServicesState services;
    public System.Collections.Generic.List<BoostState> boosts = new System.Collections.Generic.List<BoostState>();
}
