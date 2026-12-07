using RWCustom;
using UnityEngine;
using VoidSea;
using Watcher;
using Random = UnityEngine.Random;

namespace HoldItTogether;

internal partial class RotModule
{
    private const float DepthPastWorms = 4000f;

    private const float RotGrowthStart = 2f / 3f;

    private const float RotGrowthEnd = 5f / 6f;

    private VoidSeaScene? _voidSea;

    public bool IsScattering { get; private set; }

    public bool IsMorphing => Morph > 0f;

    public float RotGrowth => Mathf.InverseLerp(RotGrowthStart, RotGrowthEnd, Morph);

    public float VoidSeaRot => (Stage + 1f) / (SystemState.MaxStage + 1);

    private float Morph => _body.watchermorphBody?.watcherMorph ?? 0f;

    private void UpdateVoidSea(Room room)
    {
        float depth = VoidDepth(room);

        if (IsTransformed && depth > 0f && !_body.dead)
        {
            _body.Die();
        }

        if (room.game.StoryCharacter != WatcherEnums.SlugcatStatsName.Watcher)
        {
            _system.Dissolve = Mathf.Max(Dissolve, depth);
        }

        IsScattering = depth > 0f;

        if (IsScattering)
        {
            Scatter(room);
        }
    }

    private float VoidDepth(Room room)
    {
        if (_voidSea is not { } voidSea || !room.game.cameras[0].voidSeaMode)
        {
            return 0f;
        }

        float start = voidSea.Inverted ? room.PixelHeight : 0f;
        float end = voidSea.voidWormsAltitude + (voidSea.Inverted ? -DepthPastWorms : DepthPastWorms);

        return Mathf.InverseLerp(start, end, _body.mainBodyChunk.pos.y);
    }

    private void Scatter(Room room)
    {
        if (Random.value >= VoidSeaRot * 0.1f)
        {
            return;
        }

        DaddyTentacle[] shown = [.. _allTentacles.Where((_, i) => IsShownTentacle(i))];
        Vector2 position = _body.bodyChunks[Random.Range(0, _body.bodyChunks.Length)].pos;

        if (shown.Length > 0)
        {
            Tentacle.TentacleChunk[] chunks = shown[Random.Range(0, shown.Length)].tChunks;

            position = chunks[Random.Range(0, chunks.Length)].pos;
        }

        room.AddObject(new Bubble(position, Custom.RNV() * (Random.value * 4f), false, false));
        room.AddObject(new WarpSpawningRipple.RippleSpark(position, Custom.RNV() * Random.Range(1f, 4f), 200, 400) { soundPlayed = true });
    }

    private float RetractOf(int index)
    {
        int count = TentacleCount(Stage);

        if (Dissolve <= 0f || index >= count)
        {
            return 0f;
        }

        return Mathf.InverseLerp(1f - (index + 1f) / count, 1f - (float)index / count, Dissolve);
    }
}
