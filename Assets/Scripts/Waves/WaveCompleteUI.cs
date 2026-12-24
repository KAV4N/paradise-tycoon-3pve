using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// S4 - Wave Complete. The scene supplies the initial panel and artwork.
// The component creates the landscape panel once per scene in play mode.
[AddComponentMenu("Waves/Wave Complete UI (S4)")]
public sealed partial class WaveCompleteUI : MonoBehaviour
{
    [Header("Panel")]
    [Tooltip("The S4 panel that is shown / hidden. Must be a different object than the one holding this script, or at least a child that can be disabled.")]
    [SerializeField] private GameObject root;
    [SerializeField] private TMP_Text titleText;          // optional: "WAVE 3 COMPLETE"

    [Header("Rating (stars)")]
    [Tooltip("Exactly 5 star Images, left to right.")]
    [SerializeField] private Image[] starImages;
    [Tooltip("Optional. If both sprites are set, stars swap sprites; otherwise the colors below are used.")]
    [SerializeField] private Sprite starFilled;
    [SerializeField] private Sprite starEmpty;
    [SerializeField] private Color filledColor = Color.white;
    [SerializeField] private Color emptyColor = new Color(1f, 1f, 1f, 0.25f);
    [SerializeField] private TMP_Text ratingText;         // optional: "3 / 5"
    [SerializeField] private GameObject perfectStayRoot;

    [Header("Results (value only, put the labels as static texts in the scene)")]
    [SerializeField] private TMP_Text guestsServedText;   // "12"
    [SerializeField] private TMP_Text satisfactionText;   // "72%"
    [Tooltip("Optional bar. Set the Image Type to Filled (Horizontal).")]
    [SerializeField] private Image satisfactionFill;

    [Header("Rewards")]
    [SerializeField] private TMP_Text coinsText;
    [SerializeField] private TMP_Text reputationText;
    [SerializeField] private TMP_Text energyText;         // "+1"
    [SerializeField] private TMP_Text materialsText;      // optional, "+2"
    [Tooltip("Optional. Hidden when the wave gave 0 Materials.")]
    [SerializeField] private GameObject materialsRow;
    [SerializeField] private TMP_Text resortValueText;

    [Header("Result breakdown (collapsible)")]
    [SerializeField] private Button wentWellButton;
    [SerializeField] private GameObject wentWellContent;
    [SerializeField] private TMP_Text wentWellText;
    [SerializeField] private Button improvementButton;
    [SerializeField] private GameObject improvementContent;
    [SerializeField] private TMP_Text improvementText;

    [Header("Continue")]
    [SerializeField] private Button continueButton;

    public event Action ContinueRequested;

    private bool bound;
    private UnityAction continueAction;
    private UnityAction wentWellAction;
    private UnityAction improvementAction;

    public bool IsConfigured
    {
        get
        {
            Bind();
            return root != null && continueButton != null && starImages != null && starImages.Length == 5 &&
                   Array.TrueForAll(starImages, s => s != null) &&
                   guestsServedText != null && satisfactionText != null && energyText != null &&
                   coinsText != null && reputationText != null && resortValueText != null &&
                   perfectStayRoot != null && wentWellButton != null && wentWellContent != null && wentWellText != null &&
                   improvementButton != null && improvementContent != null && improvementText != null;
        }
    }

    private void Awake() { Bind(); }

    private void OnDestroy()
    {
        if (referenceRoot != null) Destroy(referenceRoot);
        if (!bound) return;
        if (continueButton != null) continueButton.onClick.RemoveListener(continueAction);
        if (wentWellButton != null) wentWellButton.onClick.RemoveListener(wentWellAction);
        if (improvementButton != null) improvementButton.onClick.RemoveListener(improvementAction);
    }

    // Safe to call from anywhere, even when this object was inactive during Awake.
    private void Bind()
    {
        if (bound || !Application.isPlaying || root == null || continueButton == null) return;
        ConfigureResultLayout();
        bound = true;
        continueAction = () =>
        {
            if (!continueButton.interactable) return;
            continueButton.interactable = false;
            ContinueRequested?.Invoke();
        };
        continueButton.onClick.AddListener(continueAction);
        wentWellAction = () => Toggle(wentWellContent);
        improvementAction = () => Toggle(improvementContent);
        if (wentWellButton != null) wentWellButton.onClick.AddListener(wentWellAction);
        if (improvementButton != null) improvementButton.onClick.AddListener(improvementAction);
    }

    public void Show(WaveResult result)
    {
        Bind();
        if (result == null || root == null) return;

        if (titleText != null) titleText.text = $"WAVE {result.WaveNumber} COMPLETE!";
        ShowStars(result.Stars);
        if (ratingText != null) ratingText.text = $"{result.Stars} / {starImages.Length} stars";

        guestsServedText.text = result.Customers.ToString();
        satisfactionText.text = $"{result.Satisfaction:F0}%";
        LandscapePanel.Progress(satisfactionFill, (float)(result.Satisfaction / 100.0));

        energyText.text = $"+{result.Energy}";
        coinsText.text = $"+{result.Coins}";
        reputationText.text = $"+{result.Reputation}";
        if (materialsText != null) materialsText.text = $"Materials +{result.Materials}";
        if (materialsRow != null) materialsRow.SetActive(result.Materials > 0);
        resortValueText.text = $"+{result.ResortValue}";
        perfectStayRoot.SetActive(result.Perfect);
        wentWellText.text = FormatWentWell(result);
        improvementText.text = FormatImprovement(result);
        wentWellContent.SetActive(true);
        improvementContent.SetActive(true);
        continueButton.interactable = true;

        root.SetActive(true);
    }

    public void Hide()
    {
        Bind();
        if (root != null) root.SetActive(false);
    }

    private void ShowStars(int stars)
    {
        bool useSprites = starFilled != null && starEmpty != null;
        for (int i = 0; i < starImages.Length; i++)
        {
            bool filled = i < stars;
            if (useSprites) starImages[i].sprite = filled ? starFilled : starEmpty;
            else starImages[i].color = filled ? filledColor : emptyColor;
        }
    }

    private static void Toggle(GameObject content)
    {
        if (content != null) content.SetActive(!content.activeSelf);
    }

    private static string FormatWentWell(WaveResult result)
    {
        if (!result.HasBreakdown || !result.BestNeed.IsWaveNeed()) return "Guests were served across the resort.";
        return $"{result.BestNeed.GetDisplayName()} stayed on track — {result.BestNeedSatisfaction:F0}% satisfaction.";
    }

    private static string FormatImprovement(WaveResult result)
    {
        if (!result.HasBreakdown || !result.ImprovementNeed.IsWaveNeed()) return "Keep an eye on queues as the next wave grows.";
        string detail = result.ImprovementBottleneckSeconds > 0
            ? $"the longest bottleneck ({result.ImprovementBottleneckSeconds:F0}s)"
            : $"the lowest satisfaction ({result.ImprovementNeedSatisfaction:F0}%)";
        return $"{result.ImprovementNeed.GetDisplayName()} had {detail}. Consider adding capacity.";
    }
}
