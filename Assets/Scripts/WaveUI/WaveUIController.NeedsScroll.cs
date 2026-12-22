using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class WaveUIController
{
    private RectTransform needsScrollArea;

    private void ConfigureNeedsScroll()
    {
        var scaler = GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
        }

        if (sidePanel == null || needItemsContainer is not RectTransform content) return;
        var panel = (RectTransform)sidePanel.transform;
        // [PT3-351] Zmenené: Horná hrana ostáva pod ukazovateľmi aj pri výreze displeja.
        LandscapePanel.Place(panel, 0.53f, 0.038f, 0.982f, 1);
        panel.offsetMax = new Vector2(0, -120);
        var background = sidePanel.GetComponent<Image>();
        LandscapePanel.Round(background, LandscapePanel.Sand, true, 28);
        if (background != null) LandscapePanel.DropShadow(background);
        if (closeSidePanelButton != null)
        {
            foreach (Transform child in closeSidePanelButton.transform) child.gameObject.SetActive(false);
            LandscapePanel.Reskin(closeSidePanelButton, LandscapePanel.Red);
            LandscapePanel.Place((RectTransform)closeSidePanelButton.transform, 0.765f, 0.865f, 0.962f, 0.95f);
            var close = LandscapePanel.Copy("CLOSE", closeSidePanelButton.transform, guestCountText?.font, 29, 0, 0, 1, 1, true);
            close.color = Color.white;
        }
        // [PT3-351] Zmenené: Nadpis ukotvi k panelu a odstráň pôvodný bambusový rám.
        if (guestCountText != null)
        {
            var legacyFrame = guestCountText.rectTransform.parent;
            if (legacyFrame != panel)
            {
                guestCountText.rectTransform.SetParent(panel, false);
                guestCountText.rectTransform.localScale = Vector3.one;
                if (legacyFrame != null && legacyFrame.parent == panel && legacyFrame.GetComponent<Image>() != null)
                    legacyFrame.gameObject.SetActive(false);
            }
            LandscapePanel.LayoutLabel(guestCountText, 46, 0.039f, 0.897f, 0.745f, 0.979f, true, TextAlignmentOptions.Left);
            guestCountText.color = LandscapePanel.Lagoon;
        }
        LandscapePanel.LayoutLabel(waveStatusTitleText, 28, 0.039f, 0.817f, 0.94f, 0.892f, false, TextAlignmentOptions.Left);
        LandscapePanel.LayoutLabel(progressLabel, 27, 0.039f, 0.755f, 0.61f, 0.818f, true, TextAlignmentOptions.Left);
        LandscapePanel.LayoutLabel(satisfactionScoreText, 26, 0.61f, 0.755f, 0.963f, 0.818f, true, TextAlignmentOptions.Right);
        if (satisfactionFill != null) satisfactionFill.transform.parent.gameObject.SetActive(false);
        satisfactionFill = LandscapePanel.Bar(panel, 0.039f, 0.729f, 0.963f, 0.751f, LandscapePanel.Green);

        var scrollArea = LandscapePanel.Tile("S2 Needs Scroll", panel, LandscapePanel.Parchment, 0.029f, 0.027f, 0.971f, 0.701f,
            radius: 25f, raycast: true);
        needsScrollArea = scrollArea.rectTransform;
        var scroll = scrollArea.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 55;

        var viewport = LandscapePanel.Container("Needs Viewport", scrollArea.transform, 0, 0, 1, 1);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.offsetMin = new Vector2(12, 12);
        viewport.offsetMax = new Vector2(-40, -12);
        content.SetParent(viewport, false);
        content.pivot = new Vector2(0.5f, 1);
        LandscapePanel.Place(content, 0, 1, 1, 1);
        var fitter = content.GetComponent<ContentSizeFitter>() ?? content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        if (content.GetComponent<VerticalLayoutGroup>() is VerticalLayoutGroup list)
        {
            list.padding = new RectOffset();
            list.spacing = 12;
        }

        var track = LandscapePanel.Tile("Needs scrollbar", scrollArea.transform, LandscapePanel.Parchment, 1, 0, 1, 1,
            radius: 12, raycast: true);
        track.rectTransform.offsetMin = new Vector2(-30, 12);
        track.rectTransform.offsetMax = new Vector2(-6, -12);
        var slide = LandscapePanel.Container("Sliding area", track.transform, 0.15f, 0, 0.85f, 1);
        var thumb = LandscapePanel.Tile("Thumb", slide, LandscapePanel.Lagoon, 0, 0, 1, 1, radius: 12, raycast: true);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = thumb.rectTransform;
        scrollbar.targetGraphic = thumb;
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        if (feedbackContainer == null) return;
        feedbackContainer.transform.SetAsLastSibling();
        LandscapePanel.Place((RectTransform)feedbackContainer.transform, 0.049f, 0.029f, 0.952f, 0.125f);
        LandscapePanel.Round(feedbackContainer.GetComponent<Image>(), LandscapePanel.Cream, true);
        if (feedbackQuoteText != null) feedbackQuoteText.color = LandscapePanel.Ink;
    }
}
