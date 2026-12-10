using System;
using System.Collections.Generic;
using System.Linq;

// Serializable copy of a running queue (used by the save system).
[Serializable]
public sealed class ServiceQueueState
{
    public int type;
    public int total, baseArrived, extraArrived, arrived, inService, completed;
    public double elapsed, multiplier, rushStart, rushEnd;
    public int rushUnits;
    public double[] extraArrivals = new double[0];
    public double[] seats = new double[0];
    public double[] waiting = new double[0];
    public double[] waits = new double[0];
}

// uniform arrivals, FIFO waiting and independent occupied seats.
public class ServiceQueue
{
    protected virtual bool TrackWaitingTime => true;
    private const double Epsilon = 1e-9;
    private readonly NeedType type;
    private readonly int baseTotal;
    private int total, baseArrived, extraArrived;
    private readonly List<double> extraArrivals = new List<double>();
    private readonly double arrivalSeconds;
    private readonly double serviceSeconds;
    private readonly double[] seats;
    private readonly Queue<double> waiting = new Queue<double>();
    private readonly List<double> waits = new List<double>();
    private double elapsed;
    private int arrived, inService, completed;
    private double multiplier = 1;
    public bool IsComplete => elapsed >= arrivalSeconds && completed == total;
    public double FillRate => seats.Length * multiplier / serviceSeconds;
    private double rushStart, rushEnd;
    private int rushUnits;
    public double ArrivalRate => (elapsed < arrivalSeconds ? baseTotal / arrivalSeconds : 0) +
        (elapsed >= rushStart && elapsed < rushEnd ? rushUnits / (rushEnd - rushStart) : 0);

    // Adds a separate arrival stream; the original demand's timestamps never change.
    public void ScheduleRush(int units, double start, double duration)
    {
        Positive(duration);
        if (units < 1 || double.IsNaN(start) || double.IsInfinity(start) || start < elapsed || extraArrivals.Count != 0)
            throw new ArgumentOutOfRangeException(nameof(start));
        checked { total += units; }
        rushStart = start; rushEnd = start + duration; rushUnits = units;
        for (int i = 1; i <= units; i++) extraArrivals.Add(start + duration * i / units);
    }
    public double SpeedMultiplier
    {
        get => multiplier;
        set { Positive(value); multiplier = value; }
    }
    internal static void Positive(double value)
    {
        if (value <= 0 || double.IsNaN(value) || double.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value));
    }
    public ServiceQueue(NeedType type, int demand, int capacity, double serviceSeconds, double arrivalSeconds)
    {
        if (!type.IsWaveNeed() || demand < 0 || capacity < 1) throw new ArgumentOutOfRangeException(nameof(demand));
        Positive(serviceSeconds); Positive(arrivalSeconds);
        this.type = type; baseTotal = total = demand; this.serviceSeconds = serviceSeconds; this.arrivalSeconds = arrivalSeconds;
        seats = new double[capacity];
        for (int i = 0; i < capacity; i++) seats[i] = -1;
    }
    private double NextBaseArrival => baseArrived < baseTotal ? arrivalSeconds * ((baseArrived + 1.0) / baseTotal) : double.PositiveInfinity;
    private double NextExtraArrival => extraArrived < extraArrivals.Count ? extraArrivals[extraArrived] : double.PositiveInfinity;
    private double NextArrival => Math.Min(NextBaseArrival, NextExtraArrival);
    public void Tick(double seconds)
    {
        if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds) || double.IsInfinity(elapsed + seconds))
            throw new ArgumentOutOfRangeException(nameof(seconds));
        double target = elapsed + seconds;
        while (elapsed < target)
        {
            double rate = multiplier / serviceSeconds;
            double step = Math.Min(target - elapsed, Math.Max(0, NextArrival - elapsed));
            for (int i = 0; i < seats.Length; i++)
                if (seats[i] >= 0) step = Math.Min(step, Math.Max(0, (1 - seats[i]) / rate));
            for (int i = 0; i < seats.Length; i++) if (seats[i] >= 0) seats[i] += step * rate;
            elapsed += step;
            for (int i = 0; i < seats.Length; i++)
                if (seats[i] >= 1 - Epsilon) { seats[i] = -1; inService--; completed++; }
            while (arrived < total && NextArrival <= elapsed + Epsilon)
            {
                waiting.Enqueue(NextArrival);
                if (NextBaseArrival <= NextExtraArrival) baseArrived++; else extraArrived++;
                arrived++;
            }
            for (int i = 0; i < seats.Length && waiting.Count > 0; i++)
                if (seats[i] < 0)
                {
                    double arrival = waiting.Dequeue();
                    if (TrackWaitingTime) waits.Add(Math.Max(0, elapsed - arrival));
                    seats[i] = 0; inService++;
                }
        }
    }

    public ServiceQueueState Capture() => new ServiceQueueState
    {
        type = (int)type, total = total, baseArrived = baseArrived, extraArrived = extraArrived,
        arrived = arrived, inService = inService, completed = completed,
        elapsed = elapsed, multiplier = multiplier,
        rushStart = rushStart, rushEnd = rushEnd, rushUnits = rushUnits,
        extraArrivals = extraArrivals.ToArray(), seats = (double[])seats.Clone(),
        waiting = waiting.ToArray(), waits = waits.ToArray()
    };

    // Returns false (and changes nothing) when the saved data does not fit this queue,
    // e.g. the building capacity changed since the save.
    public bool Restore(ServiceQueueState s)
    {
        if (s == null || s.type != (int)type || s.seats == null || s.seats.Length != seats.Length ||
            s.total < baseTotal || s.multiplier <= 0 || double.IsNaN(s.multiplier) ||
            s.arrived < 0 || s.completed < 0 || s.inService < 0 ||
            s.baseArrived < 0 || s.baseArrived > baseTotal ||
            s.extraArrivals == null || s.extraArrived < 0 || s.extraArrived > s.extraArrivals.Length)
            return false;

        total = s.total; baseArrived = s.baseArrived; extraArrived = s.extraArrived;
        arrived = s.arrived; inService = s.inService; completed = s.completed;
        elapsed = s.elapsed; multiplier = s.multiplier;
        rushStart = s.rushStart; rushEnd = s.rushEnd; rushUnits = s.rushUnits;

        extraArrivals.Clear(); extraArrivals.AddRange(s.extraArrivals);
        Array.Copy(s.seats, seats, seats.Length);
        waiting.Clear(); foreach (double w in s.waiting ?? new double[0]) waiting.Enqueue(w);
        waits.Clear(); waits.AddRange(s.waits ?? new double[0]);
        return true;
    }

    public NeedSnapshot Snapshot()
    {
        // Wait so far of everyone still in the queue; needed for live satisfaction.
        var currentWaits = new List<double>(waiting.Count);
        if (TrackWaitingTime)
            foreach (double arrival in waiting)
                currentWaits.Add(Math.Max(0, elapsed - arrival));

        return new NeedSnapshot(type, total, arrived, waiting.Count, inService, completed,
            TrackWaitingTime && waiting.Count > 0 ? Math.Max(0, elapsed - waiting.Peek()) : 0,
            waits.ToArray(), (double[])seats.Clone(), TrackWaitingTime, currentWaits.ToArray());
    }
}