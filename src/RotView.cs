using HUD;
using RWCustom;
using UnityEngine;

namespace HoldItTogether;

internal partial class RotView : HudPart
{
    private const float TileSize = 20f;

    private const float FadeLerp = 0.04f;

    private const float FadeTick = 1f / 30f;

    private readonly RoomCamera _camera;

    private float _level;

    private RotModule? _module;

    public RotView(HUD.HUD hud, RoomCamera camera) : base(hud)
    {
        _camera = camera;
        _shade = CreateShade(out _gridPositions);
        _lines = CreateLines();

        hud.fContainers[0].AddChild(Lifted);
    }

    private bool IsShown => _level > 0f && _camera.room != null;

    private float TargetLevel
    {
        get
        {
            if (SystemState.Of(_camera.game) is not { } system || _module?.Body is not { } body || body.dead || !IsInView(body) || Config.NoBlindness.Value)
            {
                return 0f;
            }

            return SystemState.RotLevelOf(system.SwitchedStage) * (1f - system.Dissolve);
        }
    }

    public static RotView? Of(RoomCamera camera) => camera.hud == null ? null : Of(camera.hud);

    public static RotView? Of(HUD.HUD hud)
    {
        foreach (var part in hud.parts)
        {
            if (part is RotView view)
            {
                return view;
            }
        }

        return null;
    }

    public override void Update()
    {
        base.Update();

        _module = _camera.game.Players[0].realizedCreature is Player body ? RotModule.Of(body) : null;
        _level = Custom.LerpAndTick(_level, TargetLevel, FadeLerp, FadeTick);
        UpdateLightFade();
        UpdateWarpPoints();
    }

    public override void Draw(float timeStacker)
    {
        base.Draw(timeStacker);

        UpdateLightPosition(timeStacker);

        Color rotColor = RotModule.RotColor(_camera.room);
        Color lineColor = Color.Lerp(rotColor, Color.white, 0.5f);

        DrawShade(rotColor);
        DrawTerrain(lineColor);
        DrawEntrances(lineColor);
        DrawWarpPoints(lineColor);
    }

    public override void ClearSprites()
    {
        base.ClearSprites();

        _shade.RemoveFromContainer();

        foreach (var line in _lines)
        {
            line.RemoveFromContainer();
        }

        Lifted.RemoveFromContainer();

        foreach (var entrance in _entrances)
        {
            entrance.RemoveFromContainer();
        }

        foreach (var sprite in _warpSprites.Values)
        {
            sprite.RemoveFromContainer();
        }
    }

    private bool IsInView(Player body)
    {
        if (!body.inShortcut)
        {
            return body.room == _camera.room;
        }

        return VesselOf(body) is not { } vessel || vessel.room == _camera.room?.abstractRoom;
    }

    private ShortcutHandler.ShortCutVessel? VesselOf(Player body) => _camera.game.shortcuts.transportVessels.FirstOrDefault(vessel => vessel.creature == body);
}
