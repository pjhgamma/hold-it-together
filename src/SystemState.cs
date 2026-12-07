using System.Runtime.CompilerServices;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HoldItTogether;

internal partial class SystemState
{
    public const int MaxStage = 3;

    public const int TransformedStage = MaxStage + 1;

    private const int StartStage = 2;

    private static readonly ConditionalWeakTable<RainWorldGame, SystemState> _systemsOf = new();

    public Alter EatingAlter { get; set; }

    public bool IsCountingFood { get; set; }

    public Alter? ForcedAlter { get; set; }

    public int Stage { get; private set; } = StartStage;

    public bool IsTransformed => Stage == TransformedStage;

    public int Seed { get; } = Random.Range(0, int.MaxValue);

    public float Dissolve { get; set; }

    private int SlugcatQuarters { get; set; }

    private int RotQuarters { get; set; }

    public static SystemState Attach(RainWorldGame game) => _systemsOf.GetValue(game, Load);

    public static SystemState? Of(RainWorldGame game) => _systemsOf.TryGetValue(game, out SystemState system) ? system : null;

    public static Alter? FronterOf(int stage)
    {
        return stage switch
        {
            0 => Alter.Slugcat,
            >= MaxStage => Alter.Rot,
            _ => null
        };
    }

    public static bool IsCoFronting(int stage) => FronterOf(stage) == null;

    public static bool IsSlugcatSide(int stage) => stage * 2 < MaxStage;

    public static float RotLevelOf(int stage) => Mathf.Sqrt(stage) / 2f;

    public static int QuartersOf(PlayerState state) => state.foodInStomach * 4 + state.quarterFoodPoints;

    public void ChangeStage(int change)
    {
        Stage = Mathf.Clamp(Stage + change, 0, TransformedStage);
    }

    public void AddFood(Alter alter, int quarters)
    {
        if (alter == Alter.Slugcat)
        {
            SlugcatQuarters += quarters;
        }
        else
        {
            RotQuarters += quarters;
        }
    }

    public void FitQuarters(int quarters)
    {
        int total = SlugcatQuarters + RotQuarters;

        if (total > quarters)
        {
            RotQuarters = Mathf.RoundToInt((float)RotQuarters * quarters / total);
            SlugcatQuarters = quarters - RotQuarters;
        }
        else
        {
            SlugcatQuarters += quarters - total;
        }
    }
}
