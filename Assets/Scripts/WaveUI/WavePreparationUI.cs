using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Scene-authored presentation. The existing wave/services model owns the forecast data.
public sealed class WavePreparationUI : MonoBehaviour
{
    [Serializable]
    public struct ForecastNeed
    {
        public NeedType type;
        public GameObject root;
        public TMP_Text label;
        // [PT3-351] Zmenené: Pri ikone sa zobrazuje iba počet.
        internal bool HasIcon { get; set; }
    }
    [Header("Home - next wave forecast")]
    [SerializeField] private GameObject forecastRoot;
    [SerializeField] private TMP_Text forecastTitle;
    [SerializeField] private ForecastNeed[] forecastNeeds;
    public bool IsConfigured => forecastRoot != null && forecastTitle != null &&
        forecastNeeds != null && forecastNeeds.Length == 5;

    private bool hasForecast;
    private bool canPrepareWave;

    // [PT3-351] Zmenené: Predpoveď, ikony potrieb a Start Wave zdieľajú kartu na spodku HUD.
    internal RectTransform ConfigureHomeCard(RectTransform parent, Button startWave, Func<NeedType, Sprite> getNeedIcon)
    {
        var old = forecastRoot;
        var font = forecastTitle != null ? forecastTitle.font : null;
        var card = LandscapePanel.Tile("Wave forecast", parent, LandscapePanel.Sand, 0, 0, 1, 1, true, 28);
        LandscapePanel.DropShadow(card);
        forecastRoot = card.gameObject;
        forecastTitle = LandscapePanel.Copy("", card.transform, font, 38, 0.035f, 0.61f, 0.965f, 0.92f, true);
        // [PT3-351] START
        // [PT3-351] Zmenené: Ikony s počtami sú vycentrované v jednom riadku.
        var row = LandscapePanel.Container("Forecast needs", card.transform, 0.045f, 0.24f, 0.955f, 0.61f);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 14;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;
        layout.childAlignment = TextAnchor.MiddleCenter;

        for (int i = 0; i < forecastNeeds.Length; i++)
        {
            var type = forecastNeeds[i].type;
            var icon = getNeedIcon(type);
            bool hasIcon = icon != null;
            var item = LandscapePanel.Container(type.GetDisplayName(), row, 0, 0, 1, 1);
            item.gameObject.AddComponent<LayoutElement>().preferredWidth = 104;
            ResortArtwork.Picture("Need icon", item, icon, 0.04f, 0.12f, 0.43f, 0.88f);
            var value = LandscapePanel.Copy("", item, font, hasIcon ? 31 : 25, hasIcon ? 0.49f : 0f, 0, 1, 1,
                alignment: hasIcon ? TextAlignmentOptions.Left : TextAlignmentOptions.Center);
            forecastNeeds[i] = new ForecastNeed { type = type, root = item.gameObject, label = value, HasIcon = hasIcon };
        }
        // [PT3-351] END

        if (startWave != null)
        {
            startWave.transform.SetParent(card.transform, false);
            foreach (Transform child in startWave.transform) child.gameObject.SetActive(false);
            LandscapePanel.Reskin(startWave, LandscapePanel.Red);
            LandscapePanel.Place((RectTransform)startWave.transform, 0.303f, -0.21f, 0.697f, 0.20f);
            var label = LandscapePanel.Copy("START WAVE", startWave.transform, font, 34, 0, 0, 1, 1, true);
            label.color = Color.white;
            LandscapePanel.DropShadow(startWave.targetGraphic);
        }
        if (old != null) old.SetActive(false);
        return card.rectTransform;
    }

    public void ApplyState(GameState state, bool allComplete)
    {
        // [PT3-351] Zmenené: Predpoveď patrí iba do prípravy na ďalšiu vlnu.
        canPrepareWave = state == GameState.AWAITING_WAVE && !allComplete;
        UpdateForecastVisibility();
    }

    private void UpdateForecastVisibility()
    {
        if (forecastRoot != null) forecastRoot.SetActive(canPrepareWave && hasForecast);
    }

    public void RenderForecast(WaveSnapshot forecast)
    {
        hasForecast = forecast != null && IsConfigured;
        if (!hasForecast)
        {
            UpdateForecastVisibility();
            return;
        }

        forecastTitle.text = $"Wave {forecast.Number} forecast · {forecast.Customers} guests";
        foreach (var slot in forecastNeeds)
        {
            int total = 0;
            foreach (var need in forecast.Needs) if (need.Type == slot.type) { total = need.Total; break; }
            if (slot.root != null) slot.root.SetActive(total > 0);
            // [PT3-351] Zmenené: Textový názov ostáva iba ako náhrada pri chýbajúcej ikone.
            if (slot.label != null) slot.label.text = slot.HasIcon ? $"{total}" : $"{slot.type.GetDisplayName()} {total}";
        }
        // [PT3-351] Zmenené: Aj prvá predpoveď po novej hre alebo resete zobrazí kartu so Start Wave.
        UpdateForecastVisibility();
    }

}
