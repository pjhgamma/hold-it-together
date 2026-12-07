namespace HoldItTogether;

internal partial class SystemState
{
    public const int HallucinationLeadLength = 60;

    public Alter? SwitchedFronter { get; private set; }

    public Alter FedAlter => ForcedAlter ?? SwitchedFronter ?? EatingAlter;

    public bool IsHallucinating { get; private set; }

    public int SwitchedStage => SwitchedFronter switch
    {
        Alter.Rot => MaxStage,
        Alter.Slugcat => 0,
        _ => Stage
    };

    public void UpdateSwitch(RainCycle rain, bool hasInput)
    {
        Alter? other = hasInput ? SwitchAlterOf(Stage) : null;

        SwitchedFronter = IsOthersDot(rain, rain.timer) ? other : null;
        IsHallucinating = other != null && IsOthersDot(rain, rain.timer + HallucinationLeadLength);
    }

    private static Alter? SwitchAlterOf(int stage)
    {
        return FronterOf(stage) switch
        {
            Alter.Slugcat => Alter.Rot,
            Alter.Rot => Alter.Slugcat,
            _ => null
        };
    }

    private static bool IsOthersDot(RainCycle rain, int timer)
    {
        int dots = Math.Min(30, rain.cycleLength / 1200);
        int dot = timer * dots / rain.cycleLength;

        return dot % 3 == 2;
    }
}
