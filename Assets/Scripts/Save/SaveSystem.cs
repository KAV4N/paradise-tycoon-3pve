using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Local save system. Stores everything as JSON in Application.persistentDataPath:
//  * economy: currencies, Resort Value, Reputation, buildings, Workers, specialists, decorations
//  * the wave number and, when the game was closed during a wave, the full state of that wave
//    (queues, timers, Worker allocation, Energy boosts, Sudden Rush event).
//
//  * Loads automatically when the game starts. An in-progress wave resumes from the saved snapshot
//    in the foreground. If the ship was still arriving, the arrival starts again.
//  * Saves ~1.5 s after any purchase / upgrade / unlock / Worker move (debounced, so taps are batched).
//  * Autosaves every `autosaveIntervalSeconds` (real time, 15 s) as a safety net; during a wave always.
//  * Saves immediately when the wave is paused, on return between waves, when the app is paused /
//    loses focus and when it quits.
//  * Optional fixed comeback reward (GDD 8): not a function of time away, only of "was away long enough".
//
// The component creates itself in every game scene, so nothing has to be added manually.
[DefaultExecutionOrder(100)]
public sealed class SaveSystem : MonoBehaviour
{
    private const string FileName = "paradise_tycoon_save.json";
    private const int CurrentVersion = 2;

    [Header("Autosave")]
    [SerializeField] private bool autosaveEnabled = true;
    [SerializeField, Min(5)] private float autosaveIntervalSeconds = 15f;
    [Tooltip("After a purchase / upgrade / Worker move the game saves once things have been quiet this long.")]
    [SerializeField, Min(0.2f)] private float saveAfterChangeSeconds = 1.5f;

    [Header("Comeback reward (GDD 8) - fixed amount, 0 = disabled")]
    [SerializeField, Min(0)] private float comebackAfterMinutes = 60f;
    [SerializeField, Min(0)] private int comebackCoins = 0;
    [SerializeField, Min(0)] private int comebackEnergy = 0;

    [Header("Debug")]
    [SerializeField] private bool logToConsole = true;

    private BuildingSystem buildings;
    private GameStateManager waves;
    private SuddenRushEvent rushEvent;
    private bool loaded;     // never save before the initial load finished (would overwrite the save)
    private bool deletedThisSession;
    private bool dirty;
    private float timer;
    private float changeTimer = -1f; // < 0 = no change waiting to be saved

    // Raised after a comeback reward was paid out (coins, energy) so a popup can show it.
    public static event Action<int, int> ComebackRewardGranted;

    public static SaveSystem Instance { get; private set; }
    public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);
    private static string TempPath => SavePath + ".tmp";
    private static string BackupPath => SavePath + ".bak";

    // ---------------------------------------------------------------- bootstrap

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterBootstrap()
    {
        SceneManager.sceneLoaded -= Bootstrap;
        SceneManager.sceneLoaded += Bootstrap;
        EnsureInstance();
    }

    private static void Bootstrap(Scene scene, LoadSceneMode mode) => EnsureInstance();

    private static void EnsureInstance()
    {
        if (Instance != null || FindAnyObjectByType<SaveSystem>() != null) return;
        if (FindAnyObjectByType<BuildingSystem>() == null) return; // not a game scene
        new GameObject("SaveSystem").AddComponent<SaveSystem>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private IEnumerator Start()
    {
        buildings = FindFirstObjectByType<BuildingSystem>();
        waves = FindFirstObjectByType<GameStateManager>();
        rushEvent = FindFirstObjectByType<SuddenRushEvent>(FindObjectsInactive.Include);
        if (buildings == null)
        {
            Debug.LogWarning("[Save] BuildingSystem not found, saving disabled.");
            enabled = false;
            yield break;
        }

        // Let every other Start() run first (HUD, starting workers, wave manager).
        yield return null;
        yield return null;
        if (deletedThisSession) yield break;

        Load();
        loaded = true;

        buildings.OnChanged += MarkDirty;
        if (waves != null) waves.StateChanged += OnWaveStateChanged;
    }

    private void OnDestroy()
    {
        if (buildings != null) buildings.OnChanged -= MarkDirty;
        if (waves != null) waves.StateChanged -= OnWaveStateChanged;
        if (Instance == this) Instance = null;
    }

    // ---------------------------------------------------------------- triggers

    // Any change of currencies, buildings, Workers or decorations (purchase, upgrade, unlock, Worker move...).
    // Saved shortly after, so several quick taps become one write.
    private void MarkDirty()
    {
        dirty = true;
        changeTimer = saveAfterChangeSeconds;
    }

    private void OnWaveStateChanged(GameState state)
    {
        // Wave finished and rewards claimed (UPGRADE) or next wave ready (AWAITING_WAVE).
        // Between waves, or the wave was paused (by the player or by the app going to the background).
        if (state == GameState.UPGRADE || state == GameState.AWAITING_WAVE || state == GameState.WAVE_PAUSED)
            Save();
    }

    private void Update()
    {
        if (!loaded || !autosaveEnabled) return;

        if (changeTimer >= 0f)
        {
            changeTimer -= Time.unscaledDeltaTime;
            if (changeTimer < 0f) Save();
        }

        timer += Time.unscaledDeltaTime;
        if (timer < autosaveIntervalSeconds) return;
        timer = 0f;

        // A running wave changes every frame without raising OnChanged, so it is always worth saving.
        if (dirty || (waves != null && waves.IsWaveInProgress)) Save();
    }

    // Mobile: this is the reliable "app is being closed / sent to background" callback.
    private void OnApplicationPause(bool paused) { if (paused) Save(); }
    private void OnApplicationFocus(bool focused) { if (!focused) Save(); }
    private void OnApplicationQuit() { Save(); }

    // ---------------------------------------------------------------- save

    public bool Save()
    {
        if (!loaded || buildings == null) return false;

        if (waves != null && !waves.CanSave) return false;

        try
        {
            var file = new SaveFile
            {
                version = CurrentVersion,
                savedAtUtc = DateTime.UtcNow.ToString("o"),
                waveNumber = waves != null ? waves.WaveNumber : 1,
                allWavesComplete = waves != null && waves.AllWavesComplete,
                lastEnergyRewardedWave = waves != null ? waves.LastEnergyRewardedWave : 0,
                waveWasIncoming = waves != null && waves.IsWaveIncoming,
                progress = buildings.CaptureProgressData(),
                wave = waves != null ? waves.CaptureWave() : null
            };
            file.hasWave = file.wave != null;
            if (file.hasWave && rushEvent != null) file.rush = rushEvent.Capture();

            string json = JsonUtility.ToJson(file, true);
            WriteAtomic(json);

            dirty = false;
            timer = 0f;
            changeTimer = -1f;
            if (logToConsole) Debug.Log($"[Save] Saved (wave {file.waveNumber}{(file.hasWave ? ", in progress" : "")}) -> {SavePath}");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[Save] Save failed: " + e);
            return false;
        }
    }

    // Write to a temp file first, so a crash mid-write can never corrupt the real save.
    private static void WriteAtomic(string json)
    {
        File.WriteAllText(TempPath, json);

        if (File.Exists(SavePath))
        {
            try { File.Copy(SavePath, BackupPath, true); }
            catch (Exception) { /* backup is best-effort */ }
            File.Delete(SavePath);
        }

        File.Move(TempPath, SavePath);
    }

    // ---------------------------------------------------------------- load

    public bool Load()
    {
        var file = ReadFile(SavePath) ?? ReadFile(BackupPath);
        if (file == null || file.progress == null)
        {
            if (logToConsole) Debug.Log("[Save] No save found, starting a new game.");
            return false;
        }

        try
        {
            if (!buildings.ApplyProgressData(file.progress))
                return false;

            if (waves != null && waves.IsReady)
            {
                bool restored = file.hasWave && file.wave != null &&
                    waves.RestoreWave(file.waveNumber, file.lastEnergyRewardedWave, file.wave);

                if (restored)
                {
                    if (rushEvent != null) rushEvent.Restore(file.rush);
                    waves.ResumeRestoredWave();
                }
                else
                {
                    if (file.hasWave)
                        Debug.LogWarning("[Save] Saved wave did not fit the current setup, the wave starts again.");
                    waves.RestoreWaveProgress(file.waveNumber, file.allWavesComplete, file.lastEnergyRewardedWave);
                    if (file.waveWasIncoming) waves.StartWave();
                }
            }

            dirty = false;
            TryGrantComebackReward(file.savedAtUtc);
            if (logToConsole) Debug.Log($"[Save] Loaded save from {file.savedAtUtc} (wave {file.waveNumber}).");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[Save] Load failed: " + e);
            return false;
        }
    }

    // Fixed reward for coming back after a long break (GDD 8). Never grows with the time away.
    private void TryGrantComebackReward(string savedAtUtc)
    {
        if (comebackCoins <= 0 && comebackEnergy <= 0) return;
        if (!DateTime.TryParse(savedAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var savedAt)) return;
        if ((DateTime.UtcNow - savedAt).TotalMinutes < comebackAfterMinutes) return;

        if (comebackCoins > 0) buildings.AddRewards(comebackCoins, 0, 0, 0);
        if (comebackEnergy > 0) buildings.AddEnergy(comebackEnergy);
        dirty = true;
        if (logToConsole) Debug.Log($"[Save] Comeback reward: {comebackCoins} coins, {comebackEnergy} energy.");
        ComebackRewardGranted?.Invoke(comebackCoins, comebackEnergy);
    }

    private static SaveFile ReadFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
            return file != null && file.version >= 1 ? file : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Save] Could not read {path}: {e.Message}");
            return null;
        }
    }

    // ---------------------------------------------------------------- utility

    // Wipes the save. Call it from a "New Game" button; restart the scene afterwards.
    public static void DeleteSave() => TryDeleteSave();

    public static bool TryDeleteSave()
    {
        try
        {
            // Delete the primary save last so a cleanup failure can leave it available.
            File.Delete(TempPath);
            File.Delete(BackupPath);
            File.Delete(SavePath);
        }
        catch (Exception e)
        {
            Debug.LogError("[Save] Delete failed: " + e.Message);
            return false;
        }

        if (Instance != null)
        {
            Instance.deletedThisSession = true;
            Instance.loaded = false;
            Instance.dirty = false;
            Instance.changeTimer = -1f;
        }

        Debug.Log("[Save] Save deleted.");
        return true;
    }

    [ContextMenu("Save now")] private void SaveNow() { Save(); }
    [ContextMenu("Delete save file")] private void DeleteNow() { DeleteSave(); }
}

[Serializable]
public class SaveFile
{
    public int version = 1;
    public string savedAtUtc;
    public int waveNumber = 1;
    public bool allWavesComplete;
    public int lastEnergyRewardedWave;
    public GameProgressData progress;
    public bool waveWasIncoming;
    public bool hasWave;              // JsonUtility cannot store null objects, so this flag says if `wave` is real
    public WaveRuntimeSave wave;
    public SuddenRushState rush;
}
