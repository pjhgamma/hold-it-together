namespace HoldItTogether;

internal static class RotMeowHooks
{
    public static void Apply()
    {
        On.RainWorld.Update += On_RainWorld_Update;
        On.Room.PlaySound_SoundID_BodyChunk_bool_float_float += On_Room_PlaySound;
    }

    public static void Undo()
    {
        On.RainWorld.Update -= On_RainWorld_Update;
        On.Room.PlaySound_SoundID_BodyChunk_bool_float_float -= On_Room_PlaySound;
    }

    private static void On_RainWorld_Update(On.RainWorld.orig_Update orig, RainWorld self)
    {
        orig(self);

        RotMeows.Update(self);
    }

    private static ChunkSoundEmitter On_Room_PlaySound(On.Room.orig_PlaySound_SoundID_BodyChunk_bool_float_float orig, Room self, SoundID soundId, BodyChunk chunk, bool loop, float vol, float pitch)
    {
        if (Config.RottedMeows.Value && chunk?.owner is Player body && RotModule.Of(body) is { } module && RotMeows.IsMeow(soundId))
        {
            if (module.IsTransformed)
            {
                vol = 0f;
            }
            else if (SystemState.Of(self.game) is { } system && RotMeows.SoundFor(soundId, system.SwitchedStage) is { } rotted)
            {
                soundId = rotted;
            }
        }

        return orig(self, soundId, chunk, loop, vol, pitch);
    }
}
