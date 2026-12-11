using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class PauseMenu
{
    private GameObject settingsOverlay;
    private Image settingsSwitchTrack;
    private RectTransform settingsSwitchKnob;

    private void ConfigureSettingsLayout()
    {
        settingsFont = musicValueText != null ? musicValueText.font : timeScaleValueText != null ? timeScaleValueText.font : null;
        LandscapePanel.UseHudButton(pauseButton, ResortArtwork.UI?.settings, false, false, "Settings");
        // [PT3-359] Zmenené: Voliteľné FPS sú pri pravom okraji safe area, mimo mapy a zdrojov.
        if (pauseButton != null && fpsCounter != null && fpsCounter.fps_text != null)
        {
            var fps = fpsCounter.fps_text;
            fps.transform.SetParent(pauseButton.transform.parent, false);
            fps.transform.localScale = Vector3.one;
            LandscapePanel.LayoutLabel(fps, 24, .777f, .901f, .975f, .968f, false, TextAlignmentOptions.Right);
            fps.color = LandscapePanel.Ink;
        }
        menuPanel.SetActive(false);
        settingsOverlay = LandscapePanel.Modal("Settings", 110, out var safe);
        menuPanel = settingsOverlay;
        var card = LandscapePanel.Tile("Settings panel", safe, LandscapePanel.Sand, .153f, .092f, .847f, .90f, true, 34, true);
        LandscapePanel.DropShadow(card);
        LandscapePanel.Title("SETTINGS", card.transform, settingsFont, 54, .31f, .925f, .69f, 1.058f);

        var close = LandscapePanel.Action("X", card.transform, settingsFont, LandscapePanel.Sand, Close, out var closeLabel);
        LandscapePanel.Box((RectTransform)close.transform, 1, 1, -24, -23, 73, 73);
        LandscapePanel.Round((Image)close.targetGraphic, LandscapePanel.Sand, false);
        closeLabel.color = new Color32(145, 123, 92, 255);
        (musicSlider, musicValueText) = SettingsSlider(card.transform, "Music", .656f, .856f);
        (timeScaleSlider, timeScaleValueText) = SettingsSlider(card.transform, "Game speed", .429f, .629f);

        var row = LandscapePanel.Tile("Frame rate", card.transform, LandscapePanel.Cream, .038f, .247f, .962f, .402f, true, 24);
        LandscapePanel.Copy("Show frame rate", row.transform, settingsFont, 39, .037f, 0, .73f, 1, true, TextAlignmentOptions.Left);
        var switchButton = LandscapePanel.Tile("FPS switch area", row.transform, LandscapePanel.Parchment, .77f, .145f, .945f, .855f,
            radius: 25, raycast: true);
        settingsSwitchTrack = LandscapePanel.Tile("Switch track", switchButton.transform, LandscapePanel.Lagoon, .21f, .18f, .79f, .82f,
            radius: 34);
        var knob = LandscapePanel.Tile("Switch knob", settingsSwitchTrack.transform, LandscapePanel.Cream, .50f, .10f, .96f, .90f,
            true, 31);
        var aspect = knob.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
        aspect.aspectRatio = 1;
        settingsSwitchKnob = knob.rectTransform;
        showFpsToggle = switchButton.gameObject.AddComponent<Toggle>();
        showFpsToggle.targetGraphic = switchButton;

        var reset = LandscapePanel.Action("Reset progress", card.transform, settingsFont, LandscapePanel.Red, ShowResetConfirmation, out _);
        LandscapePanel.Place((RectTransform)reset.transform, .235f, .122f, .765f, .217f);
        LandscapePanel.DropShadow(reset.targetGraphic);
        resumeButton = LandscapePanel.Action("Resume", card.transform, settingsFont, LandscapePanel.Lagoon, null, out _);
        LandscapePanel.Place((RectTransform)resumeButton.transform, .362f, -.065f, .638f, .063f);
        LandscapePanel.DropShadow(resumeButton.targetGraphic);
    }

    private (Slider, TMP_Text) SettingsSlider(Transform parent, string title, float bottom, float top)
    {
        var row = LandscapePanel.Tile(title + " setting", parent, LandscapePanel.Cream, .038f, bottom, .962f, top, true, 24);
        LandscapePanel.Copy(title, row.transform, settingsFont, 39, .036f, .53f, .76f, .91f, true, TextAlignmentOptions.Left);
        var label = LandscapePanel.Copy("", row.transform, settingsFont, 39, .76f, .53f, .932f, .91f, true, TextAlignmentOptions.Right);
        var hit = LandscapePanel.Tile(title + " slider", row.transform, new Color(0, 0, 0, 0), .036f, .11f, .964f, .55f, raycast: true);
        var slider = hit.gameObject.AddComponent<Slider>();
        slider.direction = Slider.Direction.LeftToRight;
        var track = LandscapePanel.Tile("Track", hit.transform, LandscapePanel.Parchment, 0, .31f, 1, .69f, radius: 24);
        var fillArea = LandscapePanel.Container("Fill area", track.transform, 0, 0, 1, 1);
        slider.fillRect = LandscapePanel.Tile("Fill", fillArea, LandscapePanel.Lagoon, 0, 0, 1, 1, radius: 24).rectTransform;
        var handleArea = LandscapePanel.Container("Handle area", hit.transform, 0, 0, 1, 1);
        handleArea.offsetMin = new Vector2(30, 0);
        handleArea.offsetMax = new Vector2(-30, 0);
        var handle = LandscapePanel.Tile("Handle", handleArea, LandscapePanel.Cream, 0, .13f, 0, .87f, true, 32, true);
        handle.rectTransform.sizeDelta = new Vector2(58, 0);
        LandscapePanel.DropShadow(handle);
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        return (slider, label);
    }

    private void RefreshSettingsSwitch(bool show)
    {
        if (settingsSwitchTrack == null) return;
        settingsSwitchTrack.color = show ? LandscapePanel.Lagoon : LandscapePanel.Line;
        LandscapePanel.Place(settingsSwitchKnob, show ? .50f : .03f, .10f, show ? .97f : .50f, .90f);
    }
}
