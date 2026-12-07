using UnityEngine;

namespace HoldItTogether;

internal static class Config
{
    public static Configurable<string> RotSlugcats = null!;

    public static Configurable<float> HallucinationVolume = null!;

    public static Configurable<bool> CustomRotColors = null!;

    public static Configurable<Color> RotBodyColor = null!;

    public static Configurable<Color> RotEyeColor = null!;

    public static Configurable<bool> RottedMeows = null!;

    public static Configurable<bool> NoBlindness = null!;

    public static Configurable<bool> NoSleepDeath = null!;

    public static Configurable<bool> StageLock = null!;

    public static Configurable<KeyCode> StageDownKey = null!;

    public static Configurable<KeyCode> StageUpKey = null!;

    public static Configurable<KeyCode> FeedSlugcatKey = null!;

    public static Configurable<KeyCode> FeedRotKey = null!;

    public static Configurable<int> TransformedHealth = null!;

    public static Color? CustomRotBodyColor => CustomRotColors.Value ? RotBodyColor.Value : null;

    public static Color? CustomRotEyeColor => CustomRotColors.Value ? RotEyeColor.Value : null;

    public static void Bind(OptionInterface oi)
    {
        RotSlugcats = oi.config.Bind("RotSlugcats", "Red,Watcher");

        HallucinationVolume = oi.config.Bind("HallucinationVolume", 0.3f, new ConfigAcceptableRange<float>(0f, 1f));
        CustomRotColors = oi.config.Bind("CustomRotColors", false);
        RotBodyColor = oi.config.Bind("RotBodyColor", new Color(0f, 0f, 0f));
        RotEyeColor = oi.config.Bind("RotEyeColor", new Color(0f, 0f, 1f));
        RottedMeows = oi.config.Bind("RottedMeows", true);

        NoBlindness = oi.config.Bind("NoBlindness", false);
        NoSleepDeath = oi.config.Bind("NoSleepDeath", false);
        StageLock = oi.config.Bind("StageLock", false);
        StageDownKey = oi.config.Bind("StageDownKey", KeyCode.None);
        StageUpKey = oi.config.Bind("StageUpKey", KeyCode.None);
        FeedSlugcatKey = oi.config.Bind("FeedSlugcatKey", KeyCode.None);
        FeedRotKey = oi.config.Bind("FeedRotKey", KeyCode.None);
        TransformedHealth = oi.config.Bind("TransformedHealth", 1, new ConfigAcceptableRange<int>(1, 200));
    }

    public static bool HasRot(SlugcatStats.Name slugcat) => IdsOf(RotSlugcats.Value).Contains(slugcat.value);

    public static string[] IdsOf(string slugcats) => slugcats.Split([','], StringSplitOptions.RemoveEmptyEntries);
}
