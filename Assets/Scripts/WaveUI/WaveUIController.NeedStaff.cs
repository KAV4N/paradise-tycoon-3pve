public partial class WaveUIController
{
    private BuildingSystem staffBuildings;

    public void BindStaff(BuildingSystem buildings)
    {
        if (staffBuildings != null) staffBuildings.OnChanged -= RefreshNeedStaff;
        staffBuildings = buildings;
        if (staffBuildings != null) staffBuildings.OnChanged += RefreshNeedStaff;
        ConfigureResourceHud(staffBuildings);

        foreach (var item in activeNeedItems.Values) BindNeedStaff(item);
    }

    private BuildingSystem.Building StaffBuilding(NeedType need) =>
        staffBuildings != null && need.IsWaveNeed() ? staffBuildings.Find(WaveModelComponent.BuildingId(need)) : null;

    private void BindNeedStaff(NeedItemUI item)
    {
        item.SetStaffAction(staffBuildings != null ? staffBuildings.WorkerPortrait : null, () =>
        {
            if (staffBuildings != null) staffBuildings.RequestWorkerAllocation(StaffBuilding(item.Type));
        });
        RefreshNeedStaff(item);
    }

    private void RefreshNeedStaff()
    {
        RefreshResourceHud();
        foreach (var item in activeNeedItems.Values) RefreshNeedStaff(item);
    }

    private void RefreshNeedStaff(NeedItemUI item)
    {
        var b = StaffBuilding(item.Type);
        item.SetStaff(b != null && b.unlocked, b != null ? staffBuildings.GetWorkerCount(b) : 0,
            b != null ? staffBuildings.WorkerSlots(b) : 0,
            staffBuildings != null && staffBuildings.CanRequestWorkerAllocation(b));
    }
}
