using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WaveCompleteUI
{
    private GameObject referenceRoot;

    private void ConfigureResultLayout()
    {
        var font = titleText != null ? titleText.font : null;
        var art = ResortArtwork.UI;
        root.SetActive(false);
        referenceRoot = LandscapePanel.Modal("Wave Complete", 96, out var safe);
        root = referenceRoot;

        var card = LandscapePanel.Tile("Wave report", safe, LandscapePanel.Sand, .083f, .046f, .917f, .954f, true, 34, true);
        var feedback = LandscapePanel.Tile("Feedback summary", card.transform, LandscapePanel.Cream, .032f, .061f, .475f, .938f, true, 24);
        var result = LandscapePanel.Tile("Wave result", card.transform, LandscapePanel.Cream, .495f, .061f, .968f, .938f, true, 24);
        LandscapePanel.Copy("Feedback Summary", feedback.transform, font, 47, .04f, .83f, .96f, .96f, true);
        (wentWellButton, wentWellContent, wentWellText) =
            FeedbackCard(feedback.transform, font, "What went well", LandscapePanel.Lagoon, .47f, .80f);
        (improvementButton, improvementContent, improvementText) =
            FeedbackCard(feedback.transform, font, "Needs improvement", LandscapePanel.Red, .09f, .42f);

        titleText = LandscapePanel.Title("WAVE COMPLETE", result.transform, font, 46, .06f, .847f, .94f, .958f);
        var stars = LandscapePanel.Container("Stars", result.transform, .115f, .697f, .885f, .835f);
        var defaultStar = starImages != null && starImages.Length > 0 && starImages[0] != null ? starImages[0].sprite : null;
        starImages = new Image[5];
        for (int i = 0; i < starImages.Length; i++)
        {
            starImages[i] = ResortArtwork.Picture("Rating star", stars, starEmpty != null ? starEmpty : defaultStar,
                i * .2f + .015f, 0, i * .2f + .185f, 1f);
        }
        ratingText = LandscapePanel.Copy("", result.transform, font, 35, .08f, .629f, .92f, .70f, true);

        guestsServedText = StatTile(result.transform, font, "Guests served", art?.tourist, false, 0, out _);
        satisfactionText = StatTile(result.transform, font, "Satisfaction", art?.satisfaction, true, 0, out var satisfaction);
        satisfactionFill = LandscapePanel.Bar(satisfaction.transform, .08f, .10f, .93f, .18f, LandscapePanel.Green);
        coinsText = StatTile(result.transform, font, "Coins", art?.coins, false, 1, out _);
        reputationText = StatTile(result.transform, font, "Reputation", art?.reputation, true, 1, out _);
        energyText = StatTile(result.transform, font, "Energy", art?.energy, false, 2, out _);
        resortValueText = StatTile(result.transform, font, "Resort Value", art?.resortValue, true, 2, out _);

        var materialsLine = LandscapePanel.Container("Materials reward", result.transform, .06f, .148f, .52f, .202f);
        ResortArtwork.Picture("Materials icon", materialsLine, art?.materials, 0, .13f, .13f, .88f);
        materialsText = LandscapePanel.Copy("", materialsLine, font, 25, .15f, 0, 1, 1, true, TextAlignmentOptions.Left);
        materialsRow = materialsLine.gameObject;
        var perfect = LandscapePanel.Copy("Perfect stay", result.transform, font, 27, .53f, .148f, .94f, .202f, true,
            TextAlignmentOptions.Right);
        perfect.color = LandscapePanel.Lagoon;
        perfectStayRoot = perfect.gameObject;

        continueButton = LandscapePanel.Action("Continue", result.transform, font, LandscapePanel.Red, null, out _);
        LandscapePanel.Place((RectTransform)continueButton.transform, .05f, .045f, .95f, .143f);
    }

    private static (Button, GameObject, TMP_Text) FeedbackCard(Transform parent, TMP_FontAsset font, string title,
        Color headingColor, float bottom, float top)
    {
        var card = LandscapePanel.Tile(title + " card", parent, Color.white, .055f, bottom, .945f, top, true, 22);
        var header = LandscapePanel.Action(title, card.transform, font, headingColor, null, out var caption);
        LandscapePanel.Place((RectTransform)header.transform, 0, .68f, 1, 1);
        caption.alignment = TextAlignmentOptions.Left;
        LandscapePanel.Place(caption.rectTransform, .06f, 0, .96f, 1);

        var body = LandscapePanel.Container("Feedback text", card.transform, .058f, .08f, .94f, .64f);
        var text = LandscapePanel.Copy("", body, font, 31, 0, 0, 1, 1, false, TextAlignmentOptions.Left);
        return (header, body.gameObject, text);
    }

    private static TMP_Text StatTile(Transform parent, TMP_FontAsset font, string name, Texture2D texture,
        bool right, int row, out Image tile)
    {
        float bottom = .493f - row * .143f;
        tile = LandscapePanel.Tile(name, parent, Color.white, right ? .516f : .05f, bottom, right ? .95f : .484f,
            bottom + .129f, true, 21);
        ResortArtwork.Picture(name + " icon", tile.transform, texture, .065f, .19f, .282f, .85f);
        LandscapePanel.Copy(name, tile.transform, font, 27, .30f, .53f, .97f, .93f, false, TextAlignmentOptions.Left);
        return LandscapePanel.Copy("", tile.transform, font, 33, .30f, .22f, .97f, .54f, true, TextAlignmentOptions.Left);
    }
}
