using System.Runtime.CompilerServices;
using Noise;
using RWCustom;
using UnityEngine;
using VoidSea;
using Random = UnityEngine.Random;

namespace HoldItTogether;

internal partial class RotModule : DaddyLongLegs.IHaveRotParts, DaddyLongLegs.IHaveTentacleHealthState, PhysicalObject.IHaveAppendages
{
    public const int MaxTentacles = 9;

    private const int RotSlot = 1;

    private static readonly ConditionalWeakTable<Player, RotModule> _modulesOf = new();

    private readonly Player _body;

    private readonly SystemState _system;

    private readonly RotAI _ai;

    private readonly DaddyTentacle[] _allTentacles;

    private readonly float[] _tentacleHealth = [.. Enumerable.Repeat(1f, MaxTentacles * 2)];

    private readonly bool[] _lastShownTentacles = new bool[MaxTentacles * 2];

    private readonly Hallucination _hallucination;

    private DaddyTentacle[] _tentacles = [];

    private int _activeTentacleCount;

    private int _firstTentacle;

    private bool _isDaddyMode;

    private Room? _room;

    private Vector2 _moveDirection = Vector2.down;

    private float _squeeze;

    private int _eyesClosed;

    private RotModule(Player body, SystemState system)
    {
        Random.State state = Random.state;

        Random.InitState(body.SlugCatClass.value.GetHashCode());
        GraphicsSeed = Random.Range(0, int.MaxValue);

        _body = body;
        _system = system;
        _ai = new RotAI(body);
        _allTentacles = new DaddyTentacle[MaxTentacles * 2];
        body.appendages = [];

        for (int i = 0; i < _allTentacles.Length; ++i)
        {
            float length = i < MaxTentacles ? Mathf.Lerp(1440f, MaxTentacles * 192f, 0.5f) : Mathf.Lerp(3000f, MaxTentacles * 400f, 0.5f);

            _allTentacles[i] = new DaddyTentacle(body, this, body.bodyChunks[i % body.bodyChunks.Length], length / MaxTentacles, i, RestDirection(i % MaxTentacles, MaxTentacles)) { neededForLocomotion = true };
            body.appendages.Add(new PhysicalObject.Appendage(body, i, _allTentacles[i].tChunks.Length + 1) { ownerApps = this });
        }

        if (IsTransformed)
        {
            SwitchToDaddyMode();
        }
        else
        {
            UseTentacleSet();
        }

        _hallucination = new Hallucination(body, system);

        Random.state = state;
    }

    public Player Body => _body;

    public int GraphicsSeed { get; }

    public int GameSeed => _system.Seed;

    public DaddyGraphics.IHaveRotGraphics RotGraphicsOwner => RotGraphics.Of(_body.graphicsModule)!;

    public DaddyTentacle[] RotTentacles => _allTentacles;

    public ArtificialIntelligence RotAI => _ai;

    public Vector2 RotMoveDirection => _moveDirection;

    public bool RotSizeClass => true;

    public Color RotEyeColor => RotColor(_body.room);

    public int RotEyesClose => _eyesClosed;

    public bool RotDigesting => _meal != null;

    public int RotStuckCounter => _stuckCounter;

    public float[] TentacleHealth => _tentacleHealth;

    public int Stage => _system.Stage;

    public bool IsRotLeading => StageFronter == Alter.Rot;

    public bool IsTransformed => _system.IsTransformed;

    public float Dissolve => _system.Dissolve;

    public bool IsTentacleWalking { get; private set; }

    public float Squeeze => _squeeze;

    public bool IsRotHidden => _body.watcherForceOriginalLook;

    public bool CanGrabBatflies => HandsAlter != null;

    private Alter? StageFronter => SystemState.FronterOf(Stage);

    private Alter? CurrentFronter => _system.SwitchedFronter ?? StageFronter;

    private Alter? HandsAlter => IsRotLeading ? null : _system.SwitchedFronter ?? Alter.Slugcat;

    private bool LeadsWithoutTentacles => _activeTentacleCount == 0 && IsRotLeading;

    public static void Attach(Player player)
    {
        RainWorldGame game = player.abstractCreature.world.game;

        if (game.IsStorySession && !game.wasAnArtificerDream && !player.isNPC && player.playerState.playerNumber == 0 && Config.HasRot(game.StoryCharacter))
        {
            _modulesOf.Add(player, new RotModule(player, SystemState.Attach(game)));
        }
    }

    public static RotModule? Of(Player player) => _modulesOf.TryGetValue(player, out RotModule module) ? module : null;

    public static Color RotColor(Room? room) => Config.CustomRotEyeColor ?? room?.world.region?.regionParams.corruptionEffectColor ?? new Color(0f, 0f, 1f);

    public bool IsActiveTentacle(int number) => IsCurrentTentacle(number) && number - _firstTentacle < _activeTentacleCount;

    public bool IsShownTentacle(int number) => IsActiveTentacle(number) || number < Mathf.RoundToInt(RotGrowth * VoidSeaRot * _allTentacles.Length);

    public void Update(bool eu)
    {
        _system.IsMalnourished = _body.Malnourished;

        if (HandsAlter == null)
        {
            _body.dontEatExternalFoodSourceCounter = Math.Max(_body.dontEatExternalFoodSourceCounter, 1);
        }

        if (IsTransformed && !_body.dead)
        {
            _body.airInLungs = 1f;
            _body.lungsExhausted = false;
            _body.immuneToFallDamage = Math.Max(_body.immuneToFallDamage, 2);

            if (_system.Health < 0f && Random.value < -_system.Health && Random.value < 0.025f)
            {
                _body.Die();
            }
        }

        if (_tentacleGrasps.Any(grasp => grasp?.grabbed is VultureMask { maskGfx.ScavKing: true }))
        {
            _body.scavengerImmunity = 2400;
        }

        if (_body.room is not { } room)
        {
            _squeeze = 1f;
            StopMeal(false);

            return;
        }

        UpdateRoom(room);
        UpdateVoidSea(room);
        UpdateMode();
        UpdateActiveTentacles();
        _ai.Update();
        _system.UpdatePull(room.game.GetStorySession);

        Control(eu);
        UpdateMoveDirection();
        UpdateSqueeze();
        UpdateTentacles();
        UpdateEyes();
        UpdateMeal(eu);
        Walk();
        UpdateRevealed(room);

        _hallucination.Update();
    }

    public bool IsCarried(PhysicalObject? physicalObject) => physicalObject != null && (physicalObject.grabbedBy.Any(grasp => grasp?.grabber == _body) || physicalObject == _body.slugOnBack?.slugcat);

    public void Hear(InGameNoise noise)
    {
        if (_room != null && _room == _body.room && noise.sourceObject is { room: not null } source && source != _body && !IsHeldOrReached(source) && !IsCarried(source))
        {
            _ai.noiseTracker.HeardNoise(noise);
        }
    }

    public void ResetTentacles()
    {
        foreach (var tentacle in _tentacles)
        {
            tentacle.Reset(tentacle.connectedChunk.pos);
        }
    }

    public void Hit(PhysicalObject.Appendage.Pos pos, float damage, float stunBonus)
    {
        int index = pos.appendage.appIndex;
        DaddyTentacle tentacle = _allTentacles[index];

        damage /= 2.2f;
        _tentacleHealth[index] -= damage;
        tentacle.stun = Math.Max(tentacle.stun, (int)(damage * 48f + stunBonus / 2f));
    }

    public Vector2 AppendagePosition(int appendage, int segment) => segment == 0 ? _allTentacles[appendage].connectedChunk.pos : _allTentacles[appendage].tChunks[segment - 1].pos;

    public void ApplyForceOnAppendage(PhysicalObject.Appendage.Pos pos, Vector2 momentum)
    {
        DaddyTentacle tentacle = _allTentacles[pos.appendage.appIndex];
        Vector2 push = momentum / 0.04f;

        if (pos.prevSegment > 0)
        {
            Vector2 previousPush = push * (1f - pos.distanceToNext);

            tentacle.tChunks[pos.prevSegment - 1].pos += previousPush;
            tentacle.tChunks[pos.prevSegment - 1].vel += previousPush;
        }
        else
        {
            Vector2 bodyPush = momentum / tentacle.connectedChunk.mass * (1f - pos.distanceToNext);

            tentacle.connectedChunk.pos += bodyPush;
            tentacle.connectedChunk.vel += bodyPush;
        }

        Vector2 nextPush = push * pos.distanceToNext;

        tentacle.tChunks[pos.prevSegment].pos += nextPush;
        tentacle.tChunks[pos.prevSegment].vel += nextPush;
    }

    private bool IsCurrentTentacle(int number) => number >= _firstTentacle && number < _firstTentacle + MaxTentacles;

    private void UseTentacleSet()
    {
        _firstTentacle = IsTransformed ? MaxTentacles : 0;
        _tentacles = [.. _allTentacles.Skip(_firstTentacle).Take(MaxTentacles)];
        _activeTentacleCount = TentacleCount(Stage);

        for (int i = 0; i < _allTentacles.Length; ++i)
        {
            _body.appendages[i].canBeHit = IsActiveTentacle(i);
        }

        for (int i = 0; i < MaxTentacles; ++i)
        {
            _tentacles[i].tentacleDir = i < _activeTentacleCount ? RestDirection(i, _activeTentacleCount) : RestDirection(i, MaxTentacles);
            _tentacles[i].Reset(_body.bodyChunks[1].pos);
        }
    }

    private void UpdateMoveDirection()
    {
        if (IsTentacleWalking && !IsSteering)
        {
            return;
        }

        Vector2 intent = new(_body.input[0].x, _body.input[0].y);
        Vector2 pull = IsSteering ? _steering.normalized * 0.2f
            : intent != Vector2.zero ? intent.normalized * 0.2f
            : Vector2.down * (TentaclePull / 10f);

        _moveDirection = (_moveDirection + pull).normalized;
    }

    private void UpdateRoom(Room room)
    {
        if (room == _room)
        {
            return;
        }

        _room = room;
        _voidSea = room.updateList.OfType<VoidSeaScene>().FirstOrDefault();
        _pastPositions.Clear();

        foreach (var tentacle in _allTentacles)
        {
            tentacle.NewRoom(room);
        }

        for (int i = 0; i < MaxTentacles; ++i)
        {
            CancelMotion(i);
        }

        _ai.NewRoom(room);
    }

    private void UpdateActiveTentacles()
    {
        int count = IsRotHidden ? 0 : Mathf.CeilToInt(TentacleCount(Stage) * (1f - Dissolve));

        if (count != _activeTentacleCount)
        {
            for (int i = 0; i < MaxTentacles; ++i)
            {
                DaddyTentacle tentacle = _tentacles[i];
                bool wasActive = i < _activeTentacleCount;
                bool isActive = i < count;

                if (wasActive && !isActive)
                {
                    Release(i);
                    DropStuckSpears(i);
                }

                if (isActive != wasActive)
                {
                    tentacle.Reset(tentacle.connectedChunk.pos);
                }

                if (isActive)
                {
                    tentacle.tentacleDir = RestDirection(i, count);
                }

                _body.appendages[_firstTentacle + i].canBeHit = isActive;
            }

            _activeTentacleCount = count;
        }
    }

    private void DropStuckSpears(int index)
    {
        foreach (var stick in _body.abstractPhysicalObject.stuckObjects.ToList())
        {
            if (stick is AbstractPhysicalObject.AbstractSpearAppendageStick spearStick && spearStick.LodgedIn == _body.abstractPhysicalObject && spearStick.appendage == _firstTentacle + index && spearStick.Spear.realizedObject is Weapon weapon)
            {
                weapon.ChangeMode(Weapon.Mode.Free);
            }
        }
    }

    private void UpdateTentacles()
    {
        for (int i = 0; i < _allTentacles.Length; ++i)
        {
            bool isShown = IsShownTentacle(i);

            if (isShown && !_lastShownTentacles[i] && !IsActiveTentacle(i))
            {
                _allTentacles[i].Reset(_allTentacles[i].connectedChunk.pos);
            }

            _lastShownTentacles[i] = isShown;
        }

        for (int i = 0; i < MaxTentacles; ++i)
        {
            _tentacleHealth[_firstTentacle + i] = Mathf.Min(1f, _tentacleHealth[_firstTentacle + i] + 0.0003f);

            if (!IsShownTentacle(_firstTentacle + i))
            {
                continue;
            }

            if (_tentacleControls[i].IsManual)
            {
                UpdateManualTentacle(i);
            }
            else
            {
                _tentacles[i].neededForLocomotion = true;
                _tentacles[i].Update();
            }
        }

        for (int i = 0; i < _allTentacles.Length; ++i)
        {
            if (!IsCurrentTentacle(i) && IsShownTentacle(i))
            {
                _allTentacles[i].Update();
            }
        }
    }

    private void UpdateSqueeze()
    {
        if (_system.IsTransforming)
        {
            _squeeze = Mathf.Max(_squeeze, _system.TransformingProgress);
        }
        else if (_body.enteringShortCut != null || _body.bodyMode == Player.BodyModeIndex.CorridorClimb)
        {
            _squeeze = Mathf.Min(1f, _squeeze + 0.15f);
        }
        else
        {
            _squeeze = Mathf.Max(0f, _squeeze - 1f / 30f);
        }

        for (int i = 0; i < _tentacles.Length; ++i)
        {
            DaddyTentacle tentacle = _tentacles[i];
            float tentacleSqueeze = Mathf.Max(_squeeze, RetractOf(i));

            tentacle.retractFac = tentacleSqueeze;

            if (tentacleSqueeze <= 0.8f)
            {
                continue;
            }

            foreach (var chunk in tentacle.tChunks)
            {
                chunk.pos = Vector2.Lerp(chunk.pos, _body.mainBodyChunk.pos, Custom.LerpMap(tentacleSqueeze, 0.8f, 1f, 0f, 0.5f));
            }
        }
    }

    private void UpdateEyes()
    {
        if (IsTransformed && !_body.Consious)
        {
            _eyesClosed = Math.Max(_eyesClosed, 15);
        }
        else if (_eyesClosed > 0)
        {
            --_eyesClosed;
        }
    }

    private static int TentacleCount(int stage) => stage > 0 ? stage * 2 + 1 : 0;

    private static Vector2 RestDirection(int index, int count) => Custom.DegToVec(index * 360f / count);
}
