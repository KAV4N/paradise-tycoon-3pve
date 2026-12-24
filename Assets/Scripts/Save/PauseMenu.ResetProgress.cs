using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed partial class PauseMenu
{
    private GameObject resetConfirmation;
    private TMP_Text resetMessage;
    private TMP_FontAsset settingsFont;
    private Button resetConfirmButton, resetCancelButton;
    private bool restarting;

    private void ShowResetConfirmation()
    {
        if (!IsPaused || restarting) return;
        if (resetConfirmation == null) CreateResetConfirmation();
        resetMessage.text = "Delete your saved resort and restart at Wave 1? This cannot be undone.";
        resetConfirmation.SetActive(true);
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(resetCancelButton.gameObject);
    }

    private bool DismissResetConfirmation()
    {
        if (resetConfirmation == null || !resetConfirmation.activeSelf) return false;
        if (!restarting) resetConfirmation.SetActive(false);
        return true;
    }

    private void CreateResetConfirmation()
    {
        resetConfirmation = LandscapePanel.Modal("Reset progress confirmation", 300, out var safe);
        var card = LandscapePanel.Tile("Confirmation", safe, LandscapePanel.Sand, .27f, .25f, .73f, .75f,
            true, 32, true);
        LandscapePanel.Title("Reset progress?", card.transform, settingsFont, 42, .20f, .855f, .80f, 1.065f);

        resetMessage = LandscapePanel.Label("Consequence", card.transform, settingsFont, 34);
        LandscapePanel.Place(resetMessage.rectTransform, 0.09f, 0.34f, 0.91f, 0.69f);

        resetCancelButton = LandscapePanel.Action("Cancel", card.transform, settingsFont, LandscapePanel.Lagoon, () => DismissResetConfirmation(), out _);
        LandscapePanel.Place((RectTransform)resetCancelButton.transform, 0.08f, 0.08f, 0.45f, 0.28f);
        resetConfirmButton = LandscapePanel.Action("Delete and restart", card.transform, settingsFont,
            LandscapePanel.Red, RestartProgress, out _);
        LandscapePanel.Place((RectTransform)resetConfirmButton.transform, 0.49f, 0.08f, 0.92f, 0.28f);
    }

    private void RestartProgress()
    {
        if (restarting) return;
        Scene scene = gameObject.scene;
        if (scene.buildIndex < 0 && !CanReloadEditorScene(scene))
        {
            resetMessage.text = "This game scene is unavailable. Progress has been kept.";
            return;
        }
        if (!SaveSystem.TryDeleteSave())
        {
            resetMessage.text = "Could not delete the save. Try again.";
            return;
        }

        restarting = true;
        resetCancelButton.interactable = resetConfirmButton.interactable = false;
        resetMessage.text = "Starting a new resort…";
        try
        {
            if (scene.buildIndex >= 0) SceneManager.LoadSceneAsync(scene.buildIndex);
#if UNITY_EDITOR
            else UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
        }
        catch (Exception exception)
        {
            Debug.LogError("Could not reload the game scene: " + exception.Message, this);
            resetMessage.text = "The save was deleted. Try restarting again.";
            restarting = false;
            resetConfirmButton.interactable = true;
        }
    }

    private static bool CanReloadEditorScene(Scene scene)
    {
#if UNITY_EDITOR
        return !string.IsNullOrEmpty(scene.path);
#else
        return false;
#endif
    }
}
