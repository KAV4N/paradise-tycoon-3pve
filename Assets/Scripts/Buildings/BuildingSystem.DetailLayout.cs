using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class BuildingSystem
{
    [SerializeField] private Shader lockedBuildingShader;

    private readonly Dictionary<SpriteRenderer, Material> normalBuildingMaterials = new();
    private Material lockedBuildingMaterial;
    private Image detailPreview, areaBadge, seatsBeforeBar, seatsAfterBar, workersBeforeBar, workersAfterBar, reputationBar;
    private TMP_Text detailQuestion, detailCaption, areaBadgeText, seatsPreview, workerPreview, valuePreview, managerPreview;
    private TMP_Text unlockBenefit, unlockReputation, unlockValue, unlockInfo;
    private RectTransform upgradeStats, unlockStats;

    private bool CanAffordUnlock(Building b) => !waveActive && UnlockRequirementsMet(b);

    private bool UnlockRequirementsMet(Building b) => b != null && !b.unlocked && GateMet(b) &&
        b.unlockCoins >= 0 && coins >= b.unlockCoins;

    private void ConfigureDetailLayout()
    {
        var font = heading != null ? heading.font : null;
        if (boostButton != null) boostButton.gameObject.SetActive(false);
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        foreach (Transform child in card.transform) child.gameObject.SetActive(false);
        var backdrop = overlay.transform.Find("Backdrop");
        if (backdrop != null && backdrop.GetComponent<Graphic>() is Graphic dimmer)
            dimmer.color = new Color(0.02f, 0.25f, 0.27f, 0.32f);
        var safe = LandscapePanel.Container("Safe area", overlay.transform, 0, 0, 1, 1);
        safe.gameObject.AddComponent<SafeAreaFitter>();
        var panel = (RectTransform)card.transform;
        panel.SetParent(safe, false);
        panel.localScale = Vector3.one;
        LandscapePanel.Place(panel, .091f, .059f, .909f, .90f);
        LandscapePanel.Round(card.GetComponent<Image>(), LandscapePanel.Sand, true, 35);

        heading = LandscapePanel.Title("", panel, font, 50, .26f, .952f, .74f, 1.073f);
        detailQuestion = LandscapePanel.Copy("", panel, font, 39, .13f, .825f, .87f, .925f);
        areaBadge = LandscapePanel.Tile("Area availability", panel, LandscapePanel.Green, .355f, .906f, .645f, .949f, radius: 25);
        areaBadgeText = LandscapePanel.Copy("", areaBadge.transform, font, 27, .02f, 0, .98f, 1, true);
        LandscapePanel.Tile("Header divider", panel, LandscapePanel.Line, .04f, .81f, .96f, .815f, radius: 6);
        closeButton = LandscapePanel.Action("X", panel, font, LandscapePanel.Red, null, out _);
        var closeRect = (RectTransform)closeButton.transform;
        LandscapePanel.Box(closeRect, 1, 1, -30, -30, 78, 78);
        LandscapePanel.Round((Image)closeButton.targetGraphic, LandscapePanel.Red, true, 42);

        var art = ResortArtwork.UI;
        var picture = LandscapePanel.Tile("Building artwork", panel, LandscapePanel.Parchment, .04f, .225f, .437f, .785f, true, 24);
        detailPreview = ResortArtwork.Picture("Preview", picture.transform, (Sprite)null, .045f, .19f, .955f, .963f);
        var caption = LandscapePanel.Tile("Building state", picture.transform, LandscapePanel.Sand, .12f, .047f, .88f, .183f, true, 16);
        detailCaption = LandscapePanel.Copy("", caption.transform, font, 31, .035f, 0, .965f, 1, true);
        var stats = LandscapePanel.Tile("Building benefits", panel, LandscapePanel.Cream, .457f, .225f, .96f, .785f, true, 24);
        upgradeStats = LandscapePanel.Container("Upgrade comparison", stats.transform, .035f, .16f, .965f, .972f);
        unlockStats = LandscapePanel.Container("Area unlock", stats.transform, .035f, .16f, .965f, .972f);
        status = LandscapePanel.Copy("", stats.transform, font, 29, .039f, .025f, .964f, .163f, false, TextAlignmentOptions.Left);
        LandscapePanel.Tile("Status divider", stats.transform, LandscapePanel.Line, .045f, .163f, .955f, .171f, radius: 5);

        seatsPreview = DetailLine(upgradeStats, font, .845f, .99f);
        (seatsBeforeBar, seatsAfterBar) = ComparisonBar(upgradeStats, .75f, .818f);
        LandscapePanel.Tile("Seats divider", upgradeStats, LandscapePanel.Line, 0, .685f, 1, .691f, radius: 5);
        workerPreview = DetailLine(upgradeStats, font, .51f, .664f);
        (workersBeforeBar, workersAfterBar) = ComparisonBar(upgradeStats, .422f, .492f);
        LandscapePanel.Tile("Slots divider", upgradeStats, LandscapePanel.Line, 0, .371f, 1, .377f, radius: 5);
        ResortArtwork.Picture("Resort Value", upgradeStats, art?.resortValue, 0, .195f, .084f, .369f);
        valuePreview = LandscapePanel.Copy("", upgradeStats, font, 32, .102f, .19f, 1, .364f, true, TextAlignmentOptions.Left);
        managerPreview = DetailLine(upgradeStats, font, .003f, .172f);

        ResortArtwork.Picture("Guest", unlockStats, art?.tourist, 0, .64f, .135f, .99f);
        unlockBenefit = LandscapePanel.Copy("", unlockStats, font, 34, .15f, .77f, 1, .99f, true, TextAlignmentOptions.Left);
        unlockInfo = LandscapePanel.Copy("", unlockStats, font, 27, .15f, .614f, 1, .78f, false, TextAlignmentOptions.Left);
        LandscapePanel.Tile("Benefit divider", unlockStats, LandscapePanel.Line, 0, .59f, 1, .597f, radius: 5);
        ResortArtwork.Picture("Reputation", unlockStats, art?.reputation, 0, .263f, .134f, .553f);
        unlockReputation = LandscapePanel.Copy("", unlockStats, font, 31, .15f, .415f, 1, .559f, true, TextAlignmentOptions.Left);
        reputationBar = LandscapePanel.Bar(unlockStats, .15f, .285f, 1, .367f, LandscapePanel.Green);
        LandscapePanel.Tile("Reputation divider", unlockStats, LandscapePanel.Line, 0, .225f, 1, .232f, radius: 5);
        ResortArtwork.Picture("Resort Value", unlockStats, art?.resortValue, 0, .029f, .09f, .207f);
        unlockValue = LandscapePanel.Copy("", unlockStats, font, 32, .11f, .013f, 1, .214f, true, TextAlignmentOptions.Left);

        action = LandscapePanel.Action("", panel, font, LandscapePanel.Lagoon, null, out actionLabel);
        LandscapePanel.Place((RectTransform)action.transform, .305f, .052f, .695f, .204f);
        LandscapePanel.LayoutLabel(actionLabel, 43, .04f, .42f, .96f, .96f, true);
        actionLabel.color = Color.white;
        ResortArtwork.Picture("Coins", action.transform, art?.coins, .17f, .10f, .255f, .40f);
        price = LandscapePanel.Copy("", action.transform, font, 30, .26f, .075f, .94f, .43f);
        price.color = Color.white;
        LandscapePanel.DropShadow(action.targetGraphic);
    }

    private static TMP_Text DetailLine(Transform parent, TMP_FontAsset font, float bottom, float top) =>
        LandscapePanel.Copy("", parent, font, 33, 0, bottom, 1, top, true, TextAlignmentOptions.Left);

    private static (Image, Image) ComparisonBar(Transform parent, float bottom, float top)
    {
        var after = LandscapePanel.Bar(parent, 0, bottom, 1, top, new Color32(58, 173, 176, 255));
        var before = LandscapePanel.Tile("Current capacity", after.transform.parent, LandscapePanel.Green, 0, 0, 0, 1, radius: 11);
        return (before, after);
    }

    private static string Comparison(string label, int current, int later) =>
        current == later ? $"{label}: {current} → {later}" : $"{label}: {current} → {later} (+{later - current})";

    private void RenderDetail(Building b)
    {
        bool isArea = !b.unlocked || b.IsSpa;
        UpgradeOffer offer = null;
        bool canUpgrade = !isArea && TryGetUpgradeOffer(b, out offer);
        heading.text = isArea ? b.displayName.ToUpperInvariant() : $"{b.displayName.ToUpperInvariant()} · Lv {(canUpgrade ? offer.LevelAfter : b.level)}";
        var sprite = ResortArtwork.Illustration(b, canUpgrade ? offer.LevelAfter : b.level);
        detailPreview.sprite = sprite;
        detailPreview.enabled = sprite != null;
        detailPreview.color = !b.unlocked && !UnlockRequirementsMet(b) ? new Color32(142, 148, 150, 255) : Color.white;
        areaBadge.gameObject.SetActive(isArea);
        LandscapePanel.Place(detailQuestion.rectTransform, .13f, .823f, .87f, isArea ? .901f : .941f);
        unlockStats.gameObject.SetActive(isArea);
        upgradeStats.gameObject.SetActive(!isArea);
        if (isArea) RenderArea(b);
        else RenderUpgrade(b, offer);
    }

    private void RenderArea(Building b)
    {
        bool ready = CanAffordUnlock(b);
        string state = b.unlocked ? "Unlocked" : ready ? "Available" : UnlockState(b);
        areaBadgeText.text = $"New area · {state}";
        areaBadge.color = ready || b.unlocked ? LandscapePanel.Green : LandscapePanel.Gold;
        detailQuestion.text = b.unlocked ? "Area unlocked" : "Unlock New Area?";
        detailCaption.text = $"{b.displayName} · {state}";
        unlockBenefit.text = b.IsSpa ? "Spa requests for VIP guests" : $"Adds {b.needType.GetDisplayName()} demand";
        bool includesWorker = !b.unlocked && !b.IsSpa && TotalWorkers < (TotalWorkerSlots() + Mathf.Max(0, WorkerSlots(b))) * 4L / 5L;
        unlockInfo.text = b.IsSpa ? "No wave demand or Worker slots" : includesWorker ? "Includes 1 Worker" : $"{Capacity(b)} seats · {WorkerSlots(b)} Worker slots";
        int gate = b.reputationRequired;
        unlockReputation.text = gate >= 0 ? $"Reputation: {Mathf.Min(reputation, gate):N0} / {gate:N0}" : "Reputation threshold pending";
        LandscapePanel.Progress(reputationBar, gate > 0 ? (float)reputation / gate : gate == 0 ? 1f : 0f);
        unlockValue.text = $"+{resortValueSystem.UnlockGain(b):N0} Resort Value";
        status.text = b.unlocked ? "Area unlocked" : ready ? "Ready to unlock" :
            !GateMet(b) ? "Requires more Reputation" :
            b.unlockCoins < 0 ? "Unlock price unavailable" : $"Missing {Mathf.Max(0, b.unlockCoins - coins):N0} Coins";
        status.color = ready || b.unlocked ? LandscapePanel.Lagoon : LandscapePanel.Red;
        action.gameObject.SetActive(!b.unlocked);
        action.interactable = ready;
        actionLabel.text = $"Unlock {b.displayName}";
        price.text = b.unlockCoins < 0 ? "Price unavailable" : $"{b.unlockCoins:N0} Coins";
    }

    private void RenderUpgrade(Building b, UpgradeOffer offer)
    {
        bool next = offer != null;
        detailQuestion.text = next ? $"Upgrade to Level {offer.LevelAfter}?" : "Maximum level";
        detailCaption.text = next ? $"Level {b.level} → Level {offer.LevelAfter}" : $"Level {b.level}";
        int seatsBefore = Capacity(b);
        int slotsBefore = WorkerSlots(b);
        int seatsAfter = next ? offer.SeatsAfter : seatsBefore;
        int slotsAfter = next ? offer.WorkerSlotsAfter : slotsBefore;
        seatsPreview.text = Comparison("Seats", seatsBefore, seatsAfter);
        workerPreview.text = Comparison("Worker slots", slotsBefore, slotsAfter);
        float maxSeats = Mathf.Max(1f, seatsAfter + 1f);
        float maxSlots = Mathf.Max(1f, slotsAfter + 1f);
        LandscapePanel.Progress(seatsBeforeBar, seatsBefore / maxSeats);
        LandscapePanel.Progress(seatsAfterBar, seatsAfter / maxSeats);
        LandscapePanel.Progress(workersBeforeBar, slotsBefore / maxSlots);
        LandscapePanel.Progress(workersAfterBar, slotsAfter / maxSlots);
        valuePreview.text = next ? $"+{offer.ResortValueGain:N0} Resort Value" : "Resort Value";
        managerPreview.text = b.hasManager ? $"{ManagerTitle(b)} · ×{ManagerMultiplierText()}" : "Manager not hired";
        managerPreview.color = b.hasManager ? LandscapePanel.Lagoon : new Color32(138, 82, 36, 255);
        status.text = !next ? "Fully upgraded" : !offer.IsConfigured ? "Upgrade cost unavailable" :
            offer.CanAfford ? "Ready to upgrade" : $"Missing {offer.MissingCoins:N0} Coins · {offer.MissingMaterials:N0} Materials";
        status.color = !next || offer.IsAvailable ? LandscapePanel.Lagoon : LandscapePanel.Red;
        action.gameObject.SetActive(next);
        action.interactable = next && offer.IsAvailable;
        actionLabel.text = "Upgrade Now";
        price.text = !next || !offer.IsConfigured ? "" : $"{offer.CoinCost:N0} Coins" +
            (offer.MaterialCost > 0 ? $" + {offer.MaterialCost:N0} Materials" : "");
    }

    private void RefreshLockedBuildingArt(Building b)
    {
        var art = b.slot != null ? b.slot.art : null;
        if (art == null || lockedBuildingShader == null) return;
        if (!b.unlocked && !UnlockRequirementsMet(b))
        {
            if (normalBuildingMaterials.ContainsKey(art)) return;
            if (lockedBuildingMaterial == null) lockedBuildingMaterial = new Material(lockedBuildingShader);
            normalBuildingMaterials.Add(art, art.sharedMaterial);
            art.sharedMaterial = lockedBuildingMaterial;
        }
        else if (normalBuildingMaterials.TryGetValue(art, out var normalMaterial))
        {
            art.sharedMaterial = normalMaterial;
            normalBuildingMaterials.Remove(art);
        }
    }
}
