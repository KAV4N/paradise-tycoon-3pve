using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// [PT3-349] PT3-350: Samostatný BOOST dialóg nad S3. Pravidlá ostávajú vo WaveServicesComponent.
public partial class BuildingSystem
{
    [SerializeField, HideInInspector] private Button boostButton; // Legacy artwork in Game.unity.

    public event Action<Building> BoostRequested;

    private WaveServicesComponent boostSource;
    private bool boostAllowed;
    private Building boostBuilding;
    private GameObject boostPanel;
    private TMP_Text boostTitle, boostEffect, boostStatus, boostActionLabel;
    private Button boostAction;
    private Image boostProgress;

    public void BindBoostSource(WaveServicesComponent source) => boostSource = source;

    public void SetBoostAllowed(bool allowed)
    {
        boostAllowed = allowed;
        RefreshBoostUI();
    }

    public bool CanOpenBoost(Building building) => waveActive && building != null && building.unlocked &&
        !building.IsSpa && boostSource != null && boostSource.HasService(building.needType);

    public void OpenBoost(Building building)
    {
        if (!CanOpenBoost(building)) return;
        if (boostPanel == null) BuildBoostPanel();
        boostBuilding = building;
        boostPanel.SetActive(true);
        RefreshBoostUI();
    }

    public void CloseBoost()
    {
        boostBuilding = null;
        if (boostPanel != null) boostPanel.SetActive(false);
    }

    private void BuildBoostPanel()
    {
        boostPanel = LandscapePanel.Modal("BOOST", 101, out var safe);
        var panel = LandscapePanel.Tile("Boost panel", safe, LandscapePanel.Sand, .245f, .21f, .755f, .79f, true, 35, true);
        LandscapePanel.DropShadow(panel);
        LandscapePanel.Title("BOOST", panel.transform, heading.font, 52, .31f, .896f, .69f, 1.058f);
        boostTitle = LandscapePanel.Copy("", panel.transform, heading.font, 46, .10f, .71f, .90f, .88f, true);
        var effect = LandscapePanel.Tile("Effect card", panel.transform, LandscapePanel.Parchment, .085f, .425f, .915f, .693f, true, 22);
        ResortArtwork.Picture("Energy", effect.transform, ResortArtwork.UI?.energy, .045f, .19f, .185f, .82f);
        boostEffect = LandscapePanel.Copy("", effect.transform, heading.font, 34, .20f, .53f, .96f, .94f,
            true, TextAlignmentOptions.Left);
        boostStatus = LandscapePanel.Copy("", effect.transform, heading.font, 29, .20f, .08f, .96f, .52f,
            false, TextAlignmentOptions.Left);
        boostProgress = LandscapePanel.Bar(panel.transform, .092f, .342f, .908f, .381f, LandscapePanel.Green);

        var back = LandscapePanel.Action("Back to staff", panel.transform, heading.font, LandscapePanel.Lagoon, CloseBoost, out _);
        LandscapePanel.Place((RectTransform)back.transform, 0.08f, 0.07f, 0.47f, 0.23f);
        boostAction = LandscapePanel.Action("BOOST", panel.transform, heading.font, LandscapePanel.Orange, ActivateBoost, out boostActionLabel);
        LandscapePanel.Place((RectTransform)boostAction.transform, 0.52f, 0.07f, 0.92f, 0.23f);
    }

    private void ActivateBoost()
    {
        if (boostAllowed && CanOpenBoost(boostBuilding)) BoostRequested?.Invoke(boostBuilding);
        RefreshBoostUI();
    }

    private void RefreshBoostUI()
    {
        if (boostBuilding == null) return;
        if (!CanOpenBoost(boostBuilding)) { CloseBoost(); return; }

        NeedType need = boostBuilding.needType;
        int cost = boostSource.BoostEnergyCost;
        float remaining = boostSource.BoostTimeLeft(need);
        bool active = remaining > 0;
        boostTitle.text = boostBuilding.displayName;
        boostEffect.text = $"×{boostSource.BoostMultiplier:0.##} service speed for {boostSource.BoostDuration:0}s";
        boostStatus.text = active ? $"{Mathf.CeilToInt(remaining)}s remaining" :
            !boostAllowed ? "Available while the wave is running" :
            energy < cost ? $"Need {cost - energy} more Energy  •  Balance {energy:N0}" : $"Balance {energy:N0} Energy";
        boostActionLabel.text = active ? "Boost active" : $"BOOST  ·  {cost} Energy";
        boostAction.interactable = boostAllowed && !active && energy >= cost;
        LandscapePanel.Progress(boostProgress, active ? remaining / boostSource.BoostDuration : 0f);
    }
}
