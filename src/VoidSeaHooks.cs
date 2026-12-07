using UnityEngine;
using Watcher;

namespace HoldItTogether;

internal static class VoidSeaHooks
{
    public static void Apply()
    {
        On.RainWorldGame.Update += On_RainWorldGame_Update;
        On.RainWorldGame.ShutDownProcess += On_RainWorldGame_ShutDownProcess;
        On.Watcher.WatchermorphBody.DrawSprites += On_WatchermorphBody_DrawSprites;
    }

    public static void Undo()
    {
        On.RainWorldGame.Update -= On_RainWorldGame_Update;
        On.RainWorldGame.ShutDownProcess -= On_RainWorldGame_ShutDownProcess;
        On.Watcher.WatchermorphBody.DrawSprites -= On_WatchermorphBody_DrawSprites;

        Tint(false);
    }

    private static void On_RainWorldGame_Update(On.RainWorldGame.orig_Update orig, RainWorldGame self)
    {
        orig(self);

        Tint(self.Players.Any(player => player.realizedCreature is Player body && RotModule.Of(body) is { IsScattering: true }));
    }

    private static void On_RainWorldGame_ShutDownProcess(On.RainWorldGame.orig_ShutDownProcess orig, RainWorldGame self)
    {
        orig(self);

        Tint(false);
    }

    private static void On_WatchermorphBody_DrawSprites(On.Watcher.WatchermorphBody.orig_DrawSprites orig, WatchermorphBody self, RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        orig(self, sLeaser, rCam, timeStacker, camPos);

        if (RotModule.Of(self.owner) is { } module)
        {
            FSprite light = sLeaser.sprites[1];

            light.color = light.color with { a = light.color.a * Mathf.Max(0f, 1f - module.VoidSeaRot) };
        }
    }

    private static void Tint(bool isTinted) => Shader.SetGlobalColor("_RippleGold", isTinted ? new Color(0.31f, 0.87f, 0.355f) : RainWorld.RippleGold);
}
