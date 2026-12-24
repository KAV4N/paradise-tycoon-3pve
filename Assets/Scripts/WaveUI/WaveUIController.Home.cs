using System.Globalization;
using TMPro;
using UnityEngine;

public partial class WaveUIController
{
    [SerializeField] private SafeAreaFitter hudSafeArea;
    private Transform legacyHud;
    private RectTransform homeHud;
    private RectTransform forecastCard;
    private TMP_Text[] resourceValues;

    private void ConfigureHome()
    {
        if (sidePanel == null) return;
        // [PT3-351] Zmenené: Nový HUD má súradnice obrazovky. Game má rozmery pre pôvodný layout.
        var safe = hudSafeArea != null ? hudSafeArea : GetComponentInChildren<SafeAreaFitter>(true);
        if (safe == null) return;
        legacyHud = sidePanel.transform.parent;
        homeHud = LandscapePanel.Container("Resort HUD", safe.transform, 0, 0, 1, 1);
        sidePanel.transform.SetParent(homeHud, false);
        sidePanel.transform.localScale = Vector3.one;
        if (waveStatusIndicatorContainer != null) waveStatusIndicatorContainer.SetActive(false);
        waveStatusIndicatorContainer = LandscapePanel.Tile("Wave status", homeHud, LandscapePanel.Sand, 0, 0, 1, 1, true).gameObject;
        LandscapePanel.Box((RectTransform)waveStatusIndicatorContainer.transform, 0.5f, 0, 0, 35, 510, 62);
        waveStatusIndicatorText = (TextMeshProUGUI)LandscapePanel.Copy("", waveStatusIndicatorContainer.transform,
            guestCountText != null ? guestCountText.font : null, 29, 0.03f, 0, 0.97f, 1, true);

        if (openSidePanelArrowButton != null)
        {
            openSidePanelArrowButton.transform.SetParent(homeHud, false);
            LandscapePanel.UseHudButton(openSidePanelArrowButton, null, true, true, "Needs", ResortArtwork.UtilityIcon(true));
        }
    }

    public void BindPreparation(WavePreparationUI preparation)
    {
        if (homeHud == null || preparation == null) return;
        // [PT3-351] Zmenené: Predpoveď používa rovnaké ikony ako panel Needs.
        forecastCard = preparation.ConfigureHomeCard(homeHud, startWaveButton, need => GetConfigForNeed(need).icon);
        startWaveButtonTexture = null;
        PlaceHomeOverlay();
    }

    private void ConfigureResourceHud(BuildingSystem buildings)
    {
        if (homeHud == null || buildings == null || resourceValues != null) return;
        // [PT3-351] START
        // [PT3-351] Zmenené: Zdroje sú v hornom riadku, reputácia a hodnota rezortu pod nimi.
        var old = new[] { buildings.coinsHud, buildings.materialsHud, buildings.gemsHud, buildings.energyHud,
            buildings.reputationHud, buildings.resortValueHud };
        var art = ResortArtwork.UI;
        var pictures = new[] { art?.coins, art?.materials, art?.gems, art?.energy, art?.reputation, art?.resortValue };
        var names = new[] { "Coins", "Materials", "Gems", "Energy", "Reputation", "Resort Value" };
        const int countersPerRow = 4;
        const float rowHeight = 78f;
        const float rowGap = 12f;
        const float topInset = 26f;
        const float barHeight = 2 * rowHeight + rowGap;
        var bar = LandscapePanel.Container("Resource counters", homeHud, 0.018f, 1, 0.68f, 1);
        bar.offsetMin = new Vector2(0, -topInset - barHeight);
        bar.offsetMax = new Vector2(0, -topInset);
        resourceValues = new TMP_Text[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            int row = i / countersPerRow;
            int column = i % countersPerRow;
            float left = column / 6f;
            float top = 1f - row * (rowHeight + rowGap) / barHeight;
            var chip = LandscapePanel.Tile(names[i], bar, LandscapePanel.Sand,
                left, top - rowHeight / barHeight, left + 0.15f, top, true, 28);
            LandscapePanel.DropShadow(chip);
            ResortArtwork.Picture(names[i] + " icon", chip.transform, pictures[i], 0.06f, 0.14f, 0.34f, 0.86f);
            resourceValues[i] = LandscapePanel.Copy("", chip.transform, old[i] != null ? old[i].font : null,
                37, 0.35f, 0.04f, 0.95f, 0.97f, true);
        }
        // [PT3-351] END
        RefreshResourceHud();
        // [PT3-351] Zmenené: Po vytvorení nových ukazovateľov skry celé pôvodné rámy vrátane ikon a čísiel.
        foreach (var oldValue in old) HideLegacyResourceFrame(oldValue);
    }

    private void HideLegacyResourceFrame(TMP_Text oldValue)
    {
        if (oldValue == null || legacyHud == null) return;
        var icon = oldValue.transform.parent;
        var frame = icon != null ? icon.parent : null;
        if (frame != null && frame.parent == legacyHud) frame.gameObject.SetActive(false);
    }

    private void RefreshResourceHud()
    {
        if (staffBuildings == null || resourceValues == null) return;
        // [PT3-351] Zmenené: Hodnoty sa aktualizujú v poradí dvoch riadkov HUD.
        SetCounter(0, staffBuildings.coins);
        SetCounter(1, staffBuildings.materials);
        SetCounter(2, staffBuildings.gems);
        SetCounter(3, staffBuildings.energy);
        SetCounter(4, staffBuildings.reputation);
        SetCounter(5, staffBuildings.resortValue);
    }

    private void SetCounter(int index, int amount)
    {
        string value = amount >= 1_000_000 ? FormatScaled(amount, 1_000_000, "M") :
            amount >= 1_000 ? FormatScaled(amount, 1_000, "K") : amount.ToString(CultureInfo.InvariantCulture);
        if (resourceValues[index].text != value) resourceValues[index].text = value;
    }

    private static string FormatScaled(int amount, int divisor, string suffix) =>
        ((double)amount / divisor).ToString("0.#", CultureInfo.InvariantCulture) + suffix;

    private void PlaceHomeOverlay()
    {
        bool open = sidePanel != null && sidePanel.activeSelf;
        if (openSidePanelArrowButton != null) openSidePanelArrowButton.gameObject.SetActive(!open && CanPresentNeeds);
        if (forecastCard != null)
        {
            // Stred karty sleduje dostupnú šírku, pivot ostáva uprostred.
            float center = open ? 0.275f : 0.5f;
            LandscapePanel.Place(forecastCard, center - 0.188f, 0, center + 0.188f, 0);
            forecastCard.offsetMin = new Vector2(0, 48);
            forecastCard.offsetMax = new Vector2(0, 220);
        }
        if (waveStatusIndicatorContainer != null)
        {
            bool hasForecast = forecastCard != null && forecastCard.gameObject.activeSelf;
            bool showStatus = presentationState == GameState.WAVE_ACTIVE || presentationState == GameState.WAVE_PAUSED ||
                presentationState == GameState.WAVE_INCOMING || presentationState == GameState.WAVE_RESOLVING || allWavesShown;
            waveStatusIndicatorContainer.SetActive(showStatus && !open && !hasForecast);
        }
    }

    private bool allWavesShown;
    internal bool IsNeedsOpen => sidePanel != null && sidePanel.activeInHierarchy;

    // [PT3-351] Zmenené: Needs sa sprístupní po spustení vlny a zostane dostupný počas pauzy.
    private bool CanPresentNeeds => presentationState == GameState.WAVE_INCOMING || presentationState == GameState.WAVE_ACTIVE ||
        presentationState == GameState.WAVE_PAUSED;

    public void RefreshHomeOverlay() => PlaceHomeOverlay();
}
