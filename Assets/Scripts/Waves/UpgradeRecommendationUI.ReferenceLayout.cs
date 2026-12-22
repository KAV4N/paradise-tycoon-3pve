using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class UpgradeRecommendationUI
{
    private GameObject referenceRoot;

    private void ConfigureSmartTipLayout()
    {
        var font = buildingNameText != null ? buildingNameText.font : null;
        var art = ResortArtwork.UI;
        root.SetActive(false);
        referenceRoot = LandscapePanel.Modal("Smart Tip", 96, out var safe);
        root = referenceRoot;

        var card = LandscapePanel.Tile("Recommendation", safe, LandscapePanel.Sand, .19f, .04f, .81f, .96f, true, 36, true);
        LandscapePanel.DropShadow(card);
        LandscapePanel.Title("SMART TIP", card.transform, font, 51, .33f, .88f, .67f, .968f);
        buildingIcon = ResortArtwork.Picture("Recommended building", card.transform, (Sprite)null, .35f, .672f, .65f, .868f);
        buildingNameText = LandscapePanel.Copy("", card.transform, font, 43, .05f, .595f, .95f, .683f, true);

        var feedback = LandscapePanel.Tile("Guest feedback", card.transform, LandscapePanel.Parchment, .045f, .485f, .955f, .586f,
            radius: 21);
        ResortArtwork.Picture("Guest", feedback.transform, art?.tourist, .02f, .04f, .145f, .99f);
        reasonText = LandscapePanel.Copy("", feedback.transform, font, 35, .154f, .03f, .974f, .97f, false, TextAlignmentOptions.Left);

        var table = LandscapePanel.Tile("Upgrade comparison", card.transform, Color.white, .045f, .255f, .955f, .468f, true, 20);
        (levelBeforeText, levelAfterText) = ComparisonLine(table.transform, font, "Level", 0);
        (seatsBeforeText, seatsAfterText) = ComparisonLine(table.transform, font, "Seats", 1);
        (workerSlotsBeforeText, workerSlotsAfterText) = ComparisonLine(table.transform, font, "Worker slots", 2);

        ResortArtwork.Picture("Coins", card.transform, art?.coins, .062f, .171f, .108f, .235f);
        priceText = LandscapePanel.Copy("", card.transform, font, 31, .12f, .157f, .54f, .246f, false, TextAlignmentOptions.Left);
        ResortArtwork.Picture("Resort Value", card.transform, art?.resortValue, .59f, .171f, .633f, .235f);
        resortValueGainText = LandscapePanel.Copy("", card.transform, font, 32, .649f, .157f, .95f, .246f, true, TextAlignmentOptions.Left);
        resortValueGainText.color = LandscapePanel.Lagoon;
        statusText = LandscapePanel.Copy("", card.transform, font, 24, .05f, .135f, .95f, .163f);
        statusText.color = LandscapePanel.Red;

        laterButton = LandscapePanel.Action("Later", card.transform, font, LandscapePanel.Red, null, out _);
        upgradeNowButton = LandscapePanel.Action("Upgrade Now", card.transform, font, LandscapePanel.Lagoon, null, out _);
        LandscapePanel.Place((RectTransform)laterButton.transform, .045f, .033f, .486f, .13f);
        LandscapePanel.Place((RectTransform)upgradeNowButton.transform, .514f, .033f, .955f, .13f);
    }

    private static (TMP_Text, TMP_Text) ComparisonLine(Transform parent, TMP_FontAsset font, string title, int row)
    {
        float bottom = .67f - row * .31f;
        float top = bottom + .28f;
        LandscapePanel.Copy(title, parent, font, 33, .045f, bottom, .43f, top, false, TextAlignmentOptions.Left);
        var before = LandscapePanel.Copy("", parent, font, 33, .43f, bottom, .61f, top);
        LandscapePanel.Copy("→", parent, font, 30, .63f, bottom, .71f, top);
        var after = LandscapePanel.Copy("", parent, font, 34, .73f, bottom, .96f, top, true);
        after.color = LandscapePanel.Lagoon;
        return (before, after);
    }
}
