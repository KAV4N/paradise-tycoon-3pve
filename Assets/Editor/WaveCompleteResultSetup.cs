using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Scene authoring for S4. Kept in Editor so the runtime UI remains scene-owned.
public static class WaveCompleteResultSetup
{
    [MenuItem("Tools/Waves/Configure S4 Result Breakdown")]
    public static void Configure()
    {
        var view = Object.FindAnyObjectByType<WaveCompleteUI>(FindObjectsInactive.Include);
        if (view == null) { Debug.LogError("WaveCompleteUI was not found in the open scene."); return; }

        var serialized = new SerializedObject(view);
        var root = serialized.FindProperty("root").objectReferenceValue as GameObject;
        var energyText = serialized.FindProperty("energyText").objectReferenceValue as TMP_Text;
        if (root == null || energyText == null) { Debug.LogError("S4 needs its existing Root and Energy Text references first.", view); return; }

        Transform card = root.transform.Find("Card");
        if (card == null) { Debug.LogError("S4 Card was not found.", view); return; }
        var energyRow = energyText.transform.parent.gameObject;
        var claimButton = serialized.FindProperty("continueButton").objectReferenceValue as Button;
        if (claimButton == null) { Debug.LogError("S4 Claim button was not found.", view); return; }

        Undo.RegisterFullObjectHierarchyUndo(root, "Configure S4 result breakdown");
        var perfect = CloneRow(card, energyRow, "PerfectStay", "PERFECT STAY!", "");
        var resort = CloneRow(card, energyRow, "ResortValueRow", "RESORT VALUE", "+0");
        var wellHeader = CloneRow(card, energyRow, "WhatWentWellHeader", "WHAT WENT WELL", "▼");
        var wellContent = CloneRow(card, energyRow, "WhatWentWellContent", "", "");
        var improvementHeader = CloneRow(card, energyRow, "NeedsImprovementHeader", "NEEDS IMPROVEMENT", "▼");
        var improvementContent = CloneRow(card, energyRow, "NeedsImprovementContent", "", "");

        ConfigurePerfect(perfect);
        ConfigureExpander(wellHeader, wellContent);
        ConfigureExpander(improvementHeader, improvementContent);
        ApplyTypography(root, serialized.FindProperty("titleText").objectReferenceValue as TMP_Text, claimButton);
        wellContent.SetActive(false);
        improvementContent.SetActive(false);

        // Re-read the Claim button index after every insertion: inserting a row
        // shifts the button forward in the layout group. This keeps Claim Rewards
        // as the final item in the result card.
        perfect.transform.SetSiblingIndex(claimButton.transform.GetSiblingIndex());
        resort.transform.SetSiblingIndex(claimButton.transform.GetSiblingIndex());
        wellHeader.transform.SetSiblingIndex(claimButton.transform.GetSiblingIndex());
        wellContent.transform.SetSiblingIndex(claimButton.transform.GetSiblingIndex());
        improvementHeader.transform.SetSiblingIndex(claimButton.transform.GetSiblingIndex());
        improvementContent.transform.SetSiblingIndex(claimButton.transform.GetSiblingIndex());

        var cardRect = card as RectTransform;
        if (cardRect != null) cardRect.sizeDelta = new Vector2(cardRect.sizeDelta.x, Mathf.Max(cardRect.sizeDelta.y, 980));
        // Leave clear space beneath the frame's top foliage so the wave title is
        // completely readable instead of sitting underneath the ornament.
        var cardLayout = card.GetComponent<VerticalLayoutGroup>();
        if (cardLayout != null)
        {
            cardLayout.padding.top = Mathf.Max(cardLayout.padding.top, 105);
            cardLayout.padding.bottom = Mathf.Max(cardLayout.padding.bottom, 70);
        }

        serialized.FindProperty("perfectStayRoot").objectReferenceValue = perfect;
        serialized.FindProperty("resortValueText").objectReferenceValue = ValueText(resort);
        serialized.FindProperty("wentWellButton").objectReferenceValue = EnsureButton(wellHeader);
        serialized.FindProperty("wentWellContent").objectReferenceValue = wellContent;
        serialized.FindProperty("wentWellText").objectReferenceValue = MainText(wellContent);
        serialized.FindProperty("improvementButton").objectReferenceValue = EnsureButton(improvementHeader);
        serialized.FindProperty("improvementContent").objectReferenceValue = improvementContent;
        serialized.FindProperty("improvementText").objectReferenceValue = MainText(improvementContent);

        var manager = Object.FindAnyObjectByType<GameStateManager>();
        var monitor = Object.FindAnyObjectByType<NeedStatusMonitor>();
        if (manager != null && monitor != null)
        {
            var managerData = new SerializedObject(manager);
            managerData.FindProperty("needStatusMonitor").objectReferenceValue = monitor;
            managerData.ApplyModifiedPropertiesWithoutUndo();
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("S4 result breakdown is configured: Perfect Stay, Resort Value, Materials and collapsible explanations.", view);
    }

    private static GameObject CloneRow(Transform parent, GameObject template, string name, string label, string value)
    {
        var row = parent.Find(name);
        if (row == null)
        {
            row = Object.Instantiate(template, parent).transform;
            row.name = name;
        }
        row.gameObject.SetActive(true);
        var texts = row.GetComponentsInChildren<TMP_Text>(true);
        if (texts.Length > 0) texts[0].text = label;
        if (texts.Length > 1) { texts[1].gameObject.SetActive(true); texts[1].text = value; }
        return row.gameObject;
    }

    private static void ConfigurePerfect(GameObject row)
    {
        var label = MainText(row);
        if (label != null)
        {
            label.color = new Color(1f, 0.72f, 0.12f);
            label.alignment = TextAlignmentOptions.Center;
        }
        var value = ValueText(row);
        if (value != null) value.gameObject.SetActive(false);
    }

    private static void ConfigureExpander(GameObject header, GameObject content)
    {
        EnsureButton(header);
        var headerLabel = MainText(header);
        if (headerLabel != null) headerLabel.fontStyle = FontStyles.Bold;
        var text = MainText(content);
        if (text != null)
        {
            text.textWrappingMode = TextWrappingModes.Normal;
            text.alignment = TextAlignmentOptions.Left;
            text.fontSize = Mathf.Max(16, text.fontSize - 3);
        }
        var value = ValueText(content);
        if (value != null) value.gameObject.SetActive(false);
        var layout = content.GetComponent<LayoutElement>() ?? content.AddComponent<LayoutElement>();
        layout.minHeight = 58;
        layout.preferredHeight = 58;
    }

    private static Button EnsureButton(GameObject row)
    {
        var button = row.GetComponent<Button>();
        if (button == null) button = row.AddComponent<Button>();
        var image = row.GetComponent<Image>();
        if (image != null) button.targetGraphic = image;
        return button;
    }

    // S4 uses the same TMP font asset as the rest of the tropical interface, with
    // the title and expandable headings using the established bold display treatment.
    private static void ApplyTypography(GameObject root, TMP_Text title, Button claimButton)
    {
        var reference = claimButton.GetComponentInChildren<TMP_Text>(true);
        if (reference == null) return;
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            text.font = reference.font;

        if (title != null)
        {
            title.fontStyle = FontStyles.Bold;
            title.color = new Color(1f, 0.85f, 0.43f);
        }

        foreach (var header in new[] { root.transform.Find("Card/WhatWentWellHeader"), root.transform.Find("Card/NeedsImprovementHeader") })
        {
            if (header == null) continue;
            foreach (var text in header.GetComponentsInChildren<TMP_Text>(true))
            {
                text.fontStyle = FontStyles.Bold;
                text.color = new Color(1f, 0.85f, 0.43f);
            }
        }
    }

    private static TMP_Text MainText(GameObject row)
    {
        var texts = row.GetComponentsInChildren<TMP_Text>(true);
        return texts.Length > 0 ? texts[0] : null;
    }

    private static TMP_Text ValueText(GameObject row)
    {
        var texts = row.GetComponentsInChildren<TMP_Text>(true);
        return texts.Length > 1 ? texts[1] : MainText(row);
    }
}
