using System;
using System.Collections.Generic;

[Serializable]
public sealed class WaveServicesState
{
    public double elapsed;
    public List<ServiceQueueState> queues = new List<ServiceQueueState>();
}

public sealed class WaveServices
{
    public WaveDefinition Definition { get; }
    public double Elapsed { get; private set; }
    private readonly Dictionary<NeedType, ServiceQueue> services = new Dictionary<NeedType, ServiceQueue>();
    public bool IsComplete
    {
        get
        {
            if (Elapsed < Definition.ArrivalSeconds) return false;
            foreach (var service in services.Values) if (!service.IsComplete) return false;
            return true;
        }
    }
    public WaveServices(WaveDefinition definition, Func<NeedType, int> availableCapacity, double serviceSeconds = 12)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        ServiceQueue.Positive(serviceSeconds);
        foreach (var pair in definition.Demand)
        {
            int capacity = availableCapacity(pair.Key);
            // WR9: unavailable services produce no demand, rather than blocking the wave.
            if (pair.Value == 0 || capacity <= 0) continue;
            services.Add(pair.Key, new ServiceQueue(pair.Key, pair.Value, capacity, serviceSeconds, definition.ArrivalSeconds));
        }
    }
    public void Tick(double seconds)
    {
        if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds) || double.IsInfinity(Elapsed + seconds))
            throw new ArgumentOutOfRangeException(nameof(seconds));
        foreach (var service in services.Values) service.Tick(seconds);
        Elapsed += seconds;
    }
    public bool ScheduleRush(NeedType need, int units, double start, double duration)
    {
        if (!services.TryGetValue(need, out var service)) return false;
        service.ScheduleRush(units, start, duration);
        return true;
    }
    public void SetSpeedMultiplier(NeedType need, double multiplier)
    {
        ServiceQueue.Positive(multiplier);
        if (services.TryGetValue(need, out var service)) service.SpeedMultiplier = multiplier;
    }
    public bool TryGetRates(NeedType need, out double fillRate, out double arrivalRate)
    {
        fillRate = arrivalRate = 0;
        if (!services.TryGetValue(need, out var service)) return false;
        fillRate = service.FillRate;
        arrivalRate = service.ArrivalRate;
        return true;
    }
    public WaveServicesState Capture()
    {
        var state = new WaveServicesState { elapsed = Elapsed };
        foreach (var service in services.Values) state.queues.Add(service.Capture());
        return state;
    }

    // All-or-nothing: if any queue does not match, nothing is restored.
    public bool Restore(WaveServicesState state)
    {
        if (state == null || state.queues == null || state.queues.Count != services.Count || state.elapsed < 0) return false;
        foreach (var saved in state.queues)
            if (!services.ContainsKey((NeedType)saved.type)) return false;

        foreach (var saved in state.queues)
            if (!services[(NeedType)saved.type].Restore(saved)) return false;

        Elapsed = state.elapsed;
        return true;
    }

    public WaveSnapshot Snapshot()
    {
        var needs = new List<NeedSnapshot>();
        foreach (var service in services.Values) needs.Add(service.Snapshot());
        return new WaveSnapshot(Definition, Elapsed, needs);
    }
}
