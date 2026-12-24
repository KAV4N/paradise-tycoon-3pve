using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class NeedItemUI
{
    private Button staffAction;
    private TMP_Text workerCount;
    private RawImage workerIcon;
    private Image staffingChip;
    private Action openStaff;

    public void SetStaffAction(Texture2D portrait, Action handler)
    {
        openStaff = handler;
        if (staffAction == null)
        {
            var background = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            LandscapePanel.Round(background, Color.white, false, 21f);
            staffAction = GetComponent<Button>() ?? gameObject.AddComponent<Button>();
            staffAction.targetGraphic = background;
            var colors = staffAction.colors;
            colors.disabledColor = Color.white;
            staffAction.colors = colors;
            staffAction.onClick.AddListener(() => openStaff?.Invoke());

            staffingChip = LandscapePanel.Tile("Worker occupancy", transform, LandscapePanel.Green, 0.633f, 0.594f, 0.97f, 0.905f,
                radius: 25f);
            var id = staffingChip;
            workerIcon = new GameObject("Worker portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            workerIcon.transform.SetParent(id.transform, false);
            workerIcon.raycastTarget = false;
            LandscapePanel.Place(workerIcon.rectTransform, 0.03f, 0.03f, 0.24f, 0.97f);
            var aspect = workerIcon.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            // Use an anchored parent so fitting the source keeps the icon next to the occupancy text.
            var iconSlot = new GameObject("Portrait slot", typeof(RectTransform)).GetComponent<RectTransform>();
            iconSlot.SetParent(id.transform, false);
            LandscapePanel.Place(iconSlot, 0.02f, 0.02f, 0.25f, 0.98f);
            workerIcon.transform.SetParent(iconSlot, false);
            workerCount = LandscapePanel.Copy("", id.transform, needNameText != null ? needNameText.font : null,
                25f, 0.23f, 0, 0.99f, 1, true, TextAlignmentOptions.Left);
        }

        workerIcon.texture = portrait;
        workerIcon.enabled = portrait != null;
        if (portrait != null) workerIcon.GetComponent<AspectRatioFitter>().aspectRatio = (float)portrait.width / portrait.height;
    }

    public void SetStaff(bool unlocked, int count, int slots, bool canAllocate)
    {
        if (staffAction == null) return;
        staffAction.interactable = canAllocate;
        workerCount.text = !unlocked ? "Locked" : count == 0 ? $"Empty · {count} / {slots}" : $"Staffed · {count} / {slots}";
        staffingChip.color = !unlocked ? LandscapePanel.Parchment : count > 0 ? LandscapePanel.Green : LandscapePanel.Gold;
        workerIcon.color = Color.white;
    }
}
