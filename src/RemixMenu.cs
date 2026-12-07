using Menu.Remix;
using Menu.Remix.MixedUI;
using Menu.Remix.MixedUI.ValueTypes;
using MoreSlugcats;
using UnityEngine;

namespace HoldItTogether;

internal class RemixMenu : OptionInterface
{
    private const float CanvasSize = 600f;

    private const float Padding = 30f;

    private const float Spacing = 30f;

    private const int Columns = 3;

    private const float ColumnWidth = (CanvasSize - Padding * 2) / Columns;

    public static readonly RemixMenu Instance = new();

    private static readonly Color _cheatColor = new(0.85f, 0.35f, 0.4f);

    private RemixMenu() => Config.Bind(this);

    public override void Initialize()
    {
        base.Initialize();

        OpTab slugcatTab = new(this, Translation.Of("Slugcats"));
        OpTab otherTab = new(this, Translation.Of("Other"));
        OpTab cheatTab = new(this, Translation.Of("Cheats")) { colorButton = _cheatColor };

        Tabs = [slugcatTab, otherTab, cheatTab];

        SlugcatStats.Name[] slugcats = [.. ExtEnum<SlugcatStats.Name>.values.entries
            .Select(entry => new SlugcatStats.Name(entry))
            .Where(name => !SlugcatStats.HiddenOrUnplayableSlugcat(name) || name == MoreSlugcatsEnums.SlugcatStatsName.Sofanthiel)];
        string[] ids = [.. slugcats.Select(slugcat => slugcat.value)];
        string slugcatDescription = Translation.Of("Applies the mod when playing as this slugcat");

        OpTextBox slugcatStore = new(Config.RotSlugcats, Vector2.zero, 30f) { maxLength = 1000 };
        string[] rotIds = Config.IdsOf(slugcatStore.value);

        slugcatTab.AddItems(slugcatStore);
        slugcatStore.Hide();

        int rows = (slugcats.Length + Columns - 1) / Columns;
        float height = rows * Spacing + 20f;
        IHoldUIelements holder = height > CanvasSize ? new OpScrollBox(slugcatTab, height) : slugcatTab;

        for (int i = 0; i < slugcats.Length; ++i)
        {
            string id = ids[i];
            Vector2 position = new(Padding + ColumnWidth * (i % Columns), holder.CanvasSize.y - Spacing * (i / Columns + 1) - 10f);
            OpCheckBox checkBox = new(config.Bind("_Rot" + i, rotIds.Contains(id)), position) { description = slugcatDescription };

            checkBox.OnValueUpdate += (_, _, _) => SetRot(slugcatStore, ids, id, checkBox.GetValueBool());
            slugcatStore.OnValueUpdate += (_, value, _) => checkBox.SetValueBool(Config.IdsOf(value).Contains(id));
            holder.AddItems(
                checkBox,
                new OpLabel(position + new Vector2(Spacing, 0f), new Vector2(ColumnWidth - Spacing, 24f), Translation.Of(SlugcatStats.getSlugcatName(slugcats[i])), FLabelAlignment.Left) { description = slugcatDescription }
            );
        }

        string volumeLabel = Translation.Of("Hallucination volume");
        float volumeLabelWidth = LabelTest.GetWidth(volumeLabel);
        string colorDescription = Translation.Of("Uses custom colors for the rot");
        string meowDescription = Translation.Of("Rots Push to Meow's meows as the rot grows");

        otherTab.AddItems(
            new OpLabel(new Vector2(Padding, 560f), new Vector2(volumeLabelWidth, 30f), volumeLabel, FLabelAlignment.Left),
            new OpFloatSlider(Config.HallucinationVolume, new Vector2(Padding + volumeLabelWidth + Spacing, 560f), (int)(CanvasSize - Padding * 2 - volumeLabelWidth - Spacing), 2) { description = Translation.Of("Changes the volume of the hallucination") },
            new OpCheckBox(Config.CustomRotColors, new Vector2(Padding, 525f)) { description = colorDescription },
            new OpLabel(new Vector2(Padding + Spacing, 525f), new Vector2(CanvasSize - Padding * 2 - Spacing, 24f), Translation.Of("Custom rot colors"), FLabelAlignment.Left) { description = colorDescription },
            new OpLabel(new Vector2(Padding, 490f), new Vector2(150f, 24f), Translation.Of("Rot body"), FLabelAlignment.Left) { description = Translation.Of("Colors the rot's body") },
            new OpColorPicker(Config.RotBodyColor, new Vector2(Padding, 335f)),
            new OpLabel(new Vector2(Padding + Spacing + 150f, 490f), new Vector2(150f, 24f), Translation.Of("Rot eyes"), FLabelAlignment.Left) { description = Translation.Of("Colors the rot's eyes") },
            new OpColorPicker(Config.RotEyeColor, new Vector2(Padding + Spacing + 150f, 335f)),
            new OpCheckBox(Config.RottedMeows, new Vector2(Padding, 300f)) { description = meowDescription },
            new OpLabel(new Vector2(Padding + Spacing, 300f), new Vector2(CanvasSize - Padding * 2 - Spacing, 24f), Translation.Of("Rotted meows"), FLabelAlignment.Left) { description = meowDescription }
        );

        OpLabel cheatWarning = new(new Vector2(Padding, 430f), new Vector2(CanvasSize - Padding * 2, 30f), Translation.Of("The following cheats contain spoilers.") + Environment.NewLine + Translation.Of("Are you sure you want to continue?"), FLabelAlignment.Center) { color = _cheatColor };
        OpHoldButton cheatHold = new(new Vector2((CanvasSize - 120f) / 2f, 370f), new Vector2(120f, 30f), Translation.Of("CONTINUE")) { colorEdge = _cheatColor };

        cheatHold.OnPressDone += _ => ShowCheats(cheatTab, cheatWarning, cheatHold);
        cheatTab.AddItems(
            cheatWarning,
            cheatHold
        );
    }

    private static void SetRot(OpTextBox slugcatStore, string[] ids, string id, bool hasRot)
    {
        HashSet<string> rotIds = [.. Config.IdsOf(slugcatStore.value)];

        if (hasRot)
        {
            rotIds.Add(id);
        }
        else
        {
            rotIds.Remove(id);
        }

        slugcatStore.value = string.Join(",", ids.Where(rotIds.Contains).Concat(rotIds.Except(ids)));
    }

    private static void ShowCheats(OpTab cheatTab, OpLabel cheatWarning, OpHoldButton cheatHold)
    {
        string blindnessDescription = Translation.Of("Shows the room without the rot's darkness");
        string deathDescription = Translation.Of("Keeps the body from dying in its sleep");
        string lockDescription = Translation.Of("Keeps the stage when sleeping");
        string healthDescription = Translation.Of("Sets how much harm the transformed body can take");
        float columnWidth = (CanvasSize - Padding * 2 - Spacing * 3) / 4f;
        float step = columnWidth + Spacing;
        Vector2 size = new(columnWidth, 30f);
        OpCheckBox noBlindness = new(Config.NoBlindness, new Vector2(Padding, 560f)) { description = blindnessDescription, colorEdge = _cheatColor };
        OpCheckBox noSleepDeath = new(Config.NoSleepDeath, new Vector2(Padding, 530f)) { description = deathDescription, colorEdge = _cheatColor };
        OpCheckBox stageLock = new(Config.StageLock, new Vector2(Padding, 500f)) { description = lockDescription, colorEdge = _cheatColor };
        OpKeyBinder stageDown = new(Config.StageDownKey, new Vector2(Padding + step, 460f), size) { colorEdge = _cheatColor };
        OpKeyBinder stageUp = new(Config.StageUpKey, new Vector2(Padding + step * 3, 460f), size) { colorEdge = _cheatColor };
        OpKeyBinder feedSlugcat = new(Config.FeedSlugcatKey, new Vector2(Padding + step, 420f), size) { colorEdge = _cheatColor };
        OpKeyBinder feedRot = new(Config.FeedRotKey, new Vector2(Padding + step * 3, 420f), size) { colorEdge = _cheatColor };
        OpUpdown transformedHealth = new(Config.TransformedHealth, new Vector2(Padding + step * 2, 380f), columnWidth) { description = healthDescription, colorEdge = _cheatColor };

        OpTab.DestroyItems(cheatWarning, cheatHold);

        cheatTab.AddItems(
            noBlindness,
            new OpLabel(new Vector2(Padding + Spacing, 560f), new Vector2(CanvasSize - Padding * 2 - Spacing, 24f), Translation.Of("No blindness"), FLabelAlignment.Left) { description = blindnessDescription, color = _cheatColor },
            noSleepDeath,
            new OpLabel(new Vector2(Padding + Spacing, 530f), new Vector2(CanvasSize - Padding * 2 - Spacing, 24f), Translation.Of("No death in sleep"), FLabelAlignment.Left) { description = deathDescription, color = _cheatColor },
            stageLock,
            new OpLabel(new Vector2(Padding + Spacing, 500f), new Vector2(CanvasSize - Padding * 2 - Spacing, 24f), Translation.Of("Stage lock"), FLabelAlignment.Left) { description = lockDescription, color = _cheatColor },
            new OpLabel(new Vector2(Padding, 460f), size, Translation.Of("Stage down"), FLabelAlignment.Left) { description = Translation.Of("Lowers the stage with this key"), color = _cheatColor },
            stageDown,
            new OpLabel(new Vector2(Padding + step * 2, 460f), size, Translation.Of("Stage up"), FLabelAlignment.Left) { description = Translation.Of("Raises the stage with this key"), color = _cheatColor },
            stageUp,
            new OpLabel(new Vector2(Padding, 420f), size, Translation.Of("Feed slugcat"), FLabelAlignment.Left) { description = Translation.Of("Gives the slugcat a food pip with this key"), color = _cheatColor },
            feedSlugcat,
            new OpLabel(new Vector2(Padding + step * 2, 420f), size, Translation.Of("Feed rot"), FLabelAlignment.Left) { description = Translation.Of("Gives the rot a food pip with this key"), color = _cheatColor },
            feedRot,
            new OpLabel(new Vector2(Padding, 380f), new Vector2(step * 2 - Spacing, 30f), Translation.Of("Transformed body health"), FLabelAlignment.Left) { description = healthDescription, color = _cheatColor },
            transformedHealth
        );

        UIconfig[] uiConfigs = [noBlindness, noSleepDeath, stageLock, stageDown, stageUp, feedSlugcat, feedRot, transformedHealth];

        foreach (var uiConfig in uiConfigs)
        {
            uiConfig.ShowConfig();
        }

        ConfigConnector.FocusNewElement(noBlindness);
    }
}
