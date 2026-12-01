using UnityEngine;

[AddComponentMenu("Waves/Wave Rewards")]
public sealed class WaveRewardsComponent : MonoBehaviour
{
    [Header("Build document 4.4 - satisfaction tuning")]
    [SerializeField] private WaveRatingRules rating = new WaveRatingRules();
    // Energy is granted immediately by GameStateManager; no claim UI is required.
    [SerializeField] private WaveRewardRules rewards = new WaveRewardRules();

    public WaveResult Last { get; private set; }
    public bool IsConfigured => rating != null && rewards != null;

    public void ValidateConfiguration()
    {
        if (!IsConfigured) throw new System.InvalidOperationException("Wave Rewards is not configured.");
        rating.Validate(); rewards.Validate();
    }

    // Live satisfaction (0-100) for the HUD while the wave is running.
    // Call it from the progress event with the current snapshot.
    public double EvaluateLive(WaveSnapshot snapshot)
    {
        ValidateConfiguration();
        return rating.EvaluateLive(snapshot);
    }

    // Average satisfaction (0-100) of one need of a wave. Used by the S5 investment recommendation.
    public double EvaluateNeed(NeedSnapshot need)
    {
        ValidateConfiguration();
        return rating.NeedSatisfaction(need);
    }

    // Final evaluation after the wave ends. Computed and logged once per wave;
    // calling it again for the same wave returns the cached result without logging.
    public WaveResult Prepare(WaveSnapshot completed)
    {
        ValidateConfiguration();
        if (completed == null || !completed.IsComplete) throw new System.ArgumentException("The wave has not completed.");
        if (Last != null && Last.WaveNumber == completed.Number) return Last;
        Last = rewards.Create(completed, rating);
        LogResult(Last);
        return Last;
    }

    // Keeps S4's explanation independent from the UI. "Needs improvement" follows
    // the longest measured bottleneck; lowest satisfaction is the safe fallback.
    public void AddBreakdown(WaveResult result, WaveSnapshot completed, NeedStatusMonitor monitor)
    {
        if (result == null || completed == null) return;
        NeedType best = NeedType.None, worst = NeedType.None;
        double bestScore = double.MinValue, worstScore = double.MaxValue;
        foreach (var need in completed.Needs)
        {
            if (need.Total <= 0 || !need.Type.IsWaveNeed()) continue;
            double score = rating.NeedSatisfaction(need);
            if (score > bestScore) { best = need.Type; bestScore = score; }
            if (score < worstScore) { worst = need.Type; worstScore = score; }
        }

        double bottleneckSeconds = 0;
        if (monitor != null && monitor.TryGetLongestBottleneck(out NeedType bottleneckNeed, out double duration))
        {
            worst = bottleneckNeed;
            bottleneckSeconds = duration;
            foreach (var need in completed.Needs)
                if (need.Type == worst) { worstScore = rating.NeedSatisfaction(need); break; }
        }
        result.SetBreakdown(best, bestScore, worst, worstScore, bottleneckSeconds);
    }

    private static void LogResult(WaveResult result)
    {
        Debug.Log($"[Wave {result.WaveNumber}] RESULT\n" +
                  $"  Customers:    {result.Customers}\n" +
                  $"  Satisfaction: {result.Satisfaction:F1} / 100{(result.Perfect ? " (PERFECT)" : "")}\n" +
                  $"  Stars:        {result.Stars}");
    }
}
