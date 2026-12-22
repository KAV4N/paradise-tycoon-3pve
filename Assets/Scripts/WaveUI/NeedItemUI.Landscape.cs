using TMPro;
using UnityEngine;

public partial class NeedItemUI
{
    public void ConfigureLandscapeCard()
    {
        var rect = (RectTransform)transform;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, 138);
        if (needIcon != null)
        {
            needIcon.preserveAspect = true;
            needIcon.raycastTarget = false;
            LandscapePanel.Place(needIcon.rectTransform, 0.024f, 0.12f, 0.158f, 0.89f);
        }

        LandscapePanel.LayoutLabel(needNameText, 35, 0.18f, 0.52f, 0.63f, 0.96f, true, TextAlignmentOptions.Left);
        LandscapePanel.LayoutLabel(progressText, 26, 0.78f, 0.26f, 0.97f, 0.59f, true, TextAlignmentOptions.Right);
        if (progressBarFill != null) progressBarFill.transform.parent.gameObject.SetActive(false);
        progressBarFill = LandscapePanel.Bar(transform, 0.18f, 0.107f, 0.97f, 0.209f, LandscapePanel.Green);
        if (warningContainer != null)
            LandscapePanel.Place((RectTransform)warningContainer.transform, 0.18f, 0.25f, 0.785f, 0.56f);
        LandscapePanel.LayoutLabel(warningText, 26, 0, 0, 1, 1, false, TextAlignmentOptions.Left);
        normalTextColor = LandscapePanel.Ink;
        detailTextColor = LandscapePanel.Ink;
        normalBarColor = LandscapePanel.Green;
        warningBarColor = LandscapePanel.Red;
        recoveringColor = LandscapePanel.Lagoon;
    }
}
