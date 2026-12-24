using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorkerAllocationUI
{
    [SerializeField] private SafeAreaFitter hudSafeArea;
    private GameObject staffOverlay;
    private GameObject specialistsSection;

    private void ConfigureLandscapeLayout()
    {
        if (s3Panel == null || externalContainer == null) return;
        var panel = (RectTransform)s3Panel.transform;
        var card = (RectTransform)externalContainer.parent;
        if (card.parent != panel) return;

        // [PT3-356] Zmenené: Tlačidlo patrí do safe area, Staff má vlastný Canvas.
        if (hudSafeArea == null && openButton != null)
            hudSafeArea = openButton.GetComponentInParent<SafeAreaFitter>(true);
        if (openButton != null && hudSafeArea != null)
        {
            openButton.transform.SetParent(hudSafeArea.transform, false);
            openButton.transform.localScale = Vector3.one;
            LandscapePanel.UseHudButton(openButton, buildingSystem != null ? buildingSystem.WorkerPortrait : ResortArtwork.UI?.worker,
                true, false, "Staff");
        }
        staffOverlay = LandscapePanel.Modal("Staff", 94, out var safe);
        panel.SetParent(safe, false);
        panel.localScale = Vector3.one;
        LandscapePanel.Place(panel, 0, 0, 1, 1);
        foreach (Transform child in panel)
            if (child != card) child.gameObject.SetActive(false);

        var backdrop = panel.GetComponent<Image>();
        if (backdrop != null) backdrop.enabled = false;
        LandscapePanel.Place(card, .081f, .044f, .919f, .956f);
        // [PT3-356] Zmenené: Pozadie karty musí kresliť aj v scéne so starým vypnutým Image.
        var background = card.GetComponent<Image>() ?? card.gameObject.AddComponent<Image>();
        LandscapePanel.Round(background, LandscapePanel.Sand, true, 32);
        background.enabled = true;
        background.raycastTarget = true;
        var font = titleText != null ? titleText.font : null;
        if (titleText != null) titleText.gameObject.SetActive(false);
        titleText = LandscapePanel.Title("STAFF", card, font, 51, .255f, .883f, .745f, .974f);

        var summary = LandscapePanel.Tile("Worker capacity", card, LandscapePanel.Parchment, .035f, .772f, .964f, .858f, radius: 22);
        ResortArtwork.Picture("Worker", summary.transform, ResortArtwork.UI?.worker, .035f, .08f, .108f, .92f);
        if (summaryText != null) summaryText.gameObject.SetActive(false);
        summaryText = LandscapePanel.Copy("", summary.transform, font, 38, .11f, 0, .94f, 1, true);
        LandscapePanel.LayoutLabel(hintText, 27, .046f, .709f, .964f, .768f, false, TextAlignmentOptions.Left);

        LandscapePanel.Place(externalContainer, .035f, .109f, .964f, .711f);
        // [PT3-356] Zmenené: Panel sa zatvára spodným tlačidlom Done.
        if (closeButton != null && closeButton.transform != card && closeButton.transform.IsChildOf(card))
            closeButton.gameObject.SetActive(false);
        var done = LandscapePanel.Action("Done", card, font, LandscapePanel.Red, Close, out _);
        LandscapePanel.Place((RectTransform)done.transform, .035f, .022f, .964f, .096f);
    }

    private void StyleLandscapeRow(WorkerAllocationRow row, BuildingSystem.Building building)
    {
        var font = row.nameText != null ? row.nameText.font : titleText != null ? titleText.font : null;
        foreach (Transform child in row.transform) child.gameObject.SetActive(false);
        if (row.button != null && row.button.gameObject == row.gameObject) row.button.enabled = false;
        if (row.rowImage == null) row.rowImage = row.GetComponent<Image>() ?? row.gameObject.AddComponent<Image>();
        // [PT3-356] Zmenené: Karty budov v Staff nemajú obrys.
        if (row.selectionOutline != null) row.selectionOutline.enabled = false;
        LandscapePanel.Round(row.rowImage, Color.white, false, 20f);
        if (row.GetComponent<LayoutElement>() is LayoutElement size)
        {
            size.minHeight = 144;
            size.preferredHeight = 144;
        }
        if (row.GetComponent<HorizontalLayoutGroup>() is HorizontalLayoutGroup layout) layout.enabled = false;

        bool shop = CanShop;
        float bodyEnd = shop ? .768f : .661f;
        ResortArtwork.Picture("Building illustration", row.transform, ResortArtwork.Illustration(building),
            .015f, .07f, .163f, .95f);
        var level = LandscapePanel.Tile("Level badge", row.transform, LandscapePanel.Sand, .114f, .075f, .162f, .293f, true, 11);
        LandscapePanel.Copy($"Lv. {building.level}", level.transform, font, 19, .035f, 0, .965f, 1, true);
        row.nameText = LandscapePanel.Copy("", row.transform, font, 32, .178f, .705f, bodyEnd, .979f, true, TextAlignmentOptions.Left);
        var occupancy = LandscapePanel.Tile("Occupancy track", row.transform, LandscapePanel.Parchment, .178f, .552f, bodyEnd, .709f, radius: 14);
        row.occupancyFill = LandscapePanel.Tile("Occupancy", occupancy.transform, LandscapePanel.Green, 0, 0, 1, 1, radius: 14);
        row.countText = LandscapePanel.Copy("", occupancy.transform, font, 24, .025f, 0, .975f, 1, true);
        row.speedText = LandscapePanel.Copy("", row.transform, font, 25, .178f, .325f, bodyEnd, .545f, false, TextAlignmentOptions.Left);
        if (!shop) row.serviceProgress = LandscapePanel.Bar(row.transform, .178f, .231f, bodyEnd, .309f, LandscapePanel.Green);
        else row.serviceProgress = null;

        row.button = LandscapePanel.Action("", row.transform, font, LandscapePanel.Lagoon, null, out row.actionText);
        // [PT3-356] Zmenené: Akcia presunu využíva celý pravý stĺpec v Hire & Assign.
        LandscapePanel.Place((RectTransform)row.button.transform, shop ? .787f : .681f, shop ? .058f : .195f,
            shop ? .981f : .835f, shop ? .942f : .825f);
        LandscapePanel.LayoutLabel(row.actionText, 31, .035f, 0, .965f, 1, true);
        row.actionText.color = Color.white;

        row.hireWorkerButton = LandscapePanel.Action("", row.transform, font, shop ? LandscapePanel.Lagoon : LandscapePanel.Orange,
            null, out row.hireWorkerText);
        row.hireManagerButton = LandscapePanel.Action("", row.transform, font, LandscapePanel.Lagoon, null, out row.hireManagerText);
        LandscapePanel.LayoutLabel(row.hireWorkerText, shop ? 26 : 31, .13f, .01f, .98f, .99f, true);
        LandscapePanel.LayoutLabel(row.hireManagerText, 25, .095f, .01f, .98f, .99f, true);
        row.hireWorkerText.color = row.hireManagerText.color = Color.white;
        if (shop)
        {
            LandscapePanel.Place((RectTransform)row.hireWorkerButton.transform, .178f, .058f, .422f, .319f);
            LandscapePanel.Place((RectTransform)row.hireManagerButton.transform, .437f, .058f, .768f, .319f);
            ResortArtwork.Picture("Coins", row.hireWorkerButton.transform, ResortArtwork.UI?.coins, .034f, .13f, .13f, .87f);
            ResortArtwork.Picture("Coins", row.hireManagerButton.transform, ResortArtwork.UI?.coins, .022f, .13f, .092f, .87f);
        }
        else
        {
            LandscapePanel.Place((RectTransform)row.hireWorkerButton.transform, .852f, .195f, .981f, .825f);
            ResortArtwork.Picture("Energy", row.hireWorkerButton.transform, ResortArtwork.UI?.energy, .035f, .18f, .20f, .83f);
            LandscapePanel.Place(row.hireWorkerText.rectTransform, .20f, 0, .98f, 1);
        }
    }

    private void BuildSpecialistsFooter()
    {
        if (externalContainer == null) return;
        var font = titleText != null ? titleText.font : null;
        var section = LandscapePanel.Tile("Specialists", externalContainer, LandscapePanel.Parchment, 0, 0, 1, 1, radius: 19);
        var le = section.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 75;
        specialistsSection = section.gameObject;
        LandscapePanel.Copy("SPECIALISTS", section.transform, font, 27, .01f, 0, .158f, 1, true);
        var art = ResortArtwork.UI;
        (butlerButton, butlerText) = SpecialistCard(section.transform, font, SpecialistType.Butler, art?.butler, .165f, .574f);
        (captainButton, captainText) = SpecialistCard(section.transform, font, SpecialistType.Captain, art?.captain, .585f, .997f);
    }

    private (Button, TMP_Text) SpecialistCard(Transform parent, TMP_FontAsset font, SpecialistType type, Texture2D portrait,
        float left, float right)
    {
        string title = type == SpecialistType.Butler ? "Butler" : "Captain";
        var card = LandscapePanel.Tile(title + " specialist", parent, Color.white, left, .057f, right, .943f, true, 17);
        ResortArtwork.Picture(title, card.transform, portrait, .012f, .025f, .195f, .974f);
        LandscapePanel.Copy(title, card.transform, font, 27, .207f, .46f, .50f, .94f, true, TextAlignmentOptions.Left);
        LandscapePanel.Copy("VIP specialist", card.transform, font, 21, .207f, .06f, .52f, .47f, false, TextAlignmentOptions.Left);
        var action = LandscapePanel.Action("Hire", card.transform, font, LandscapePanel.Red, () => HireSpecialist(type), out var text);
        LandscapePanel.Place((RectTransform)action.transform, .52f, .12f, .978f, .88f);
        LandscapePanel.LayoutLabel(text, 24, .13f, 0, .98f, 1, true);
        text.color = Color.white;
        ResortArtwork.Picture("Coins", action.transform, ResortArtwork.UI?.coins, .025f, .14f, .133f, .864f);
        return (action, text);
    }

    // [PT3-352] Zmenené: Pri vstupe z mapy alebo potreby zaroluj k vybranej budove.
    private void ScrollToBuilding(BuildingSystem.Building building)
    {
        if (scrollRect == null || scrollRect.viewport == null) return;
        scrollRect.StopMovement();
        if (building == null) { scrollRect.verticalNormalizedPosition = 1f; return; }

        Canvas.ForceUpdateCanvases();
        float overflow = rowContainer.rect.height - scrollRect.viewport.rect.height;
        if (overflow <= 0f) { scrollRect.verticalNormalizedPosition = 1f; return; }
        int index = 0;
        foreach (var b in buildingSystem.buildings)
        {
            if (b == null || !b.unlocked || b.IsSpa) continue;
            if (b == building && index < rows.Count)
            {
                var row = (RectTransform)rows[index].transform;
                float distFromTop = -row.anchoredPosition.y + row.rect.height * row.pivot.y;
                scrollRect.verticalNormalizedPosition = 1f - Mathf.Clamp01((distFromTop - scrollRect.viewport.rect.height * 0.5f) / overflow);
                return;
            }
            index++;
        }
    }
}
