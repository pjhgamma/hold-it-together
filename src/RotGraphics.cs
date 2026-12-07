using System.Runtime.CompilerServices;
using RWCustom;
using UnityEngine;
using Watcher;
using Random = UnityEngine.Random;

namespace HoldItTogether;

internal class RotGraphics : DaddyGraphics.IHaveRotGraphics
{
    private const int SmallEyeCount = 3;

    private static readonly ConditionalWeakTable<GraphicsModule, RotGraphics> _graphicsOf = new();

    private readonly PlayerGraphics _graphics;

    private readonly RotModule _module;

    private readonly DaddyGraphics.DaddyLegGraphic[] _tentacleGraphics;

    private readonly int _spriteCount;

    private readonly DaddyGraphics.DaddyDeadLeg[] _deadLegs;

    private readonly DaddyGraphics.DaddyDangleTube[] _danglers;

    private readonly DaddyGraphics.DaddyTubeGraphic[] _allTubes;

    private readonly bool[] _lastShownTubes;

    private readonly DaddyGraphics.Eye[] _eyes;

    private readonly Vector2[] _eyePositions;

    private readonly float[] _eyeRadii;

    private readonly bool[] _isEyeBehind;

    private readonly Vector2[] _morphSpots;

    private int _firstSprite;

    private RoomCamera.SpriteLeaser? _sLeaser;

    private Color _bodyColor = Color.white;

    private bool _isBothSides;

    private float _side;

    private float _lastSide;

    private int _feelSomethingReactionDelay;

    private bool _isEyeCamouflaging;

    private StaticSoundLoop? _digestLoop;

    private bool _lastMorphing;

    private RotGraphics(PlayerGraphics graphics, RotModule module)
    {
        Random.State state = Random.state;

        Random.InitState(module.GraphicsSeed);

        _graphics = graphics;
        _module = module;

        _tentacleGraphics = new DaddyGraphics.DaddyLegGraphic[module.RotTentacles.Length];

        for (int i = 0; i < RotModule.MaxTentacles; ++i)
        {
            _tentacleGraphics[i] = new DaddyGraphics.DaddyLegGraphic(graphics, this, i, 0);
        }

        _eyePositions = new Vector2[SmallEyeCount];
        _eyeRadii = new float[SmallEyeCount];
        _eyes = new DaddyGraphics.Eye[SmallEyeCount];

        for (int i = 0; i < SmallEyeCount; ++i)
        {
            _eyePositions[i] = new Vector2(Mathf.Pow(Random.value, 2f) * 0.95f, Random.value);
            _eyeRadii[i] = EyeRadius(i);
            _eyes[i] = new DaddyGraphics.Eye(graphics, this, i, _eyeRadii[i], false, 0);
        }

        Random.InitState(module.GameSeed);

        for (int i = RotModule.MaxTentacles; i < _tentacleGraphics.Length; ++i)
        {
            _tentacleGraphics[i] = new DaddyGraphics.DaddyLegGraphic(graphics, this, i, 0);
        }

        BodyChunk[] chunks = graphics.player.bodyChunks;
        List<int> freeChunks = [];
        int partCount = Random.Range(5, 15);

        _deadLegs = new DaddyGraphics.DaddyDeadLeg[Random.Range(2, Random.Range(2, partCount))];

        for (int i = 0; i < _deadLegs.Length; ++i)
        {
            if (freeChunks.Count == 0)
            {
                freeChunks.AddRange(Enumerable.Range(0, chunks.Length));
            }

            _deadLegs[i] = new DaddyGraphics.DaddyDeadLeg(graphics, this, i, Random.Range(4, Random.Range(8, 17)), 0, chunks[freeChunks[Random.Range(0, freeChunks.Count)]], chunks[Random.Range(0, chunks.Length)]);
            freeChunks.Remove(_deadLegs[i].bodyParts[0].connection.index);
        }

        _danglers = Danglers(partCount - _deadLegs.Length);
        _allTubes = [.. _tentacleGraphics, .. _deadLegs, .. _danglers];
        _lastShownTubes = new bool[_allTubes.Length];

        int eyeCount = SmallEyeCount + Random.Range(4, 8);

        Array.Resize(ref _eyePositions, eyeCount);
        Array.Resize(ref _eyeRadii, eyeCount);
        Array.Resize(ref _eyes, eyeCount);
        _isEyeBehind = new bool[eyeCount];
        _morphSpots = [.. Enumerable.Range(0, eyeCount).Select(_ => new Vector2(Mathf.Pow(Random.value, 2f) * 0.3f + 0.06f, Random.Range(-0.6f, 0.6f)))];

        LayOutBodyEyes();

        for (int i = SmallEyeCount; i < eyeCount; ++i)
        {
            _eyes[i] = new DaddyGraphics.Eye(graphics, this, i, _eyeRadii[i], false, 0);
        }

        _spriteCount = _allTubes.Sum(tube => tube.sprites) + _eyes.Sum(eye => eye.sprites);

        Random.state = state;
    }

    public DaddyLongLegs.IHaveRotParts RotPartsOwner => _module;

    public bool ApplyPaletteInDraw => true;

    public float BumpSize => 1f;

    public float Digesting => _module.Digesting;

    public DaddyTentacle[] Tentacles => _module.RotTentacles;

    public DaddyGraphics.Eye[] Eyes => _eyes;

    private static FShader BothSidesShader => RainWorld.TryGetRippleMaskedShaderVariant(-1, "RippleBasic");

    private float Camo => _module.IsTransformed ? 0f : _graphics.player.camoProgress;

    private bool IsCamoMasked => _graphics.player.SlugCatClass == WatcherEnums.SlugcatStatsName.Watcher && !_graphics.useSimpleCamo;

    private bool IsCamouflaging => IsCamoMasked && Camo > 0f;

    private bool HasSprites => _sLeaser != null && _sLeaser.sprites.Length >= _firstSprite + _spriteCount;

    private int StageEyeCount => SystemState.FronterOf(_module.Stage) switch
    {
        Alter.Slugcat => 1,
        Alter.Rot => 3,
        _ => 2
    };

    private bool ShowsHangingParts => _module.IsTransformed && !_module.IsMorphing && !_module.IsRotHidden;

    private WatchermorphBody? MorphingBody => _graphics.player.watchermorphBody is { watcherMorph: > 0f } morph ? morph : null;

    public static void Attach(PlayerGraphics graphics, RotModule module) => _graphicsOf.Add(graphics, new RotGraphics(graphics, module));

    public static RotGraphics? Of(GraphicsModule? graphics)
    {
        if (graphics == null)
        {
            return null;
        }

        return _graphicsOf.TryGetValue(graphics, out RotGraphics rotGraphics) ? rotGraphics : null;
    }

    public static RotGraphics? Of(GraphicsModule graphics, RoomCamera.SpriteLeaser sLeaser)
    {
        RotGraphics? rotGraphics = Of(graphics);

        return rotGraphics?._sLeaser == sLeaser ? rotGraphics : null;
    }

    public void InitiateSprites(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam)
    {
        _firstSprite = sLeaser.sprites.Length;
        Array.Resize(ref sLeaser.sprites, _firstSprite + _spriteCount);

        int nextSprite = _firstSprite;

        foreach (var tube in _allTubes)
        {
            tube.firstSprite = nextSprite;
            tube.InitiateSprites(sLeaser, rCam);
            nextSprite += tube.sprites;
        }

        foreach (var eye in _eyes)
        {
            eye.firstSprite = nextSprite;
            eye.InitiateSprites(sLeaser, rCam);
            nextSprite += eye.sprites;
        }

        _isBothSides = sLeaser.sprites[1].shader == BothSidesShader;

        if (_isBothSides)
        {
            UseBothSides(sLeaser);
        }

        Reset();

        _sLeaser = sLeaser;
        AddToContainer(sLeaser);
    }

    public void AddToContainer(RoomCamera.SpriteLeaser sLeaser)
    {
        if (!HasSprites)
        {
            return;
        }

        FSprite bodySprite = sLeaser.sprites[0];

        foreach (var tube in _allTubes)
        {
            MoveSprites(sLeaser, tube.firstSprite, tube.sprites, bodySprite.container, bodySprite, isBehind: true);
        }

        ArrangeEyes(sLeaser, 1f);
    }

    public void Update()
    {
        if (!HasSprites)
        {
            return;
        }

        _lastSide = _side;
        _side = Custom.LerpAndTick(_side, _graphics.player.flipDirection, 0.07f, 0.1f);

        if (_feelSomethingReactionDelay > 0)
        {
            --_feelSomethingReactionDelay;
        }

        for (int i = 0; i < _allTubes.Length; ++i)
        {
            bool isShown = i < _tentacleGraphics.Length ? _module.IsShownTentacle(i) : ShowsHangingParts;

            if (isShown && !_lastShownTubes[i])
            {
                _allTubes[i].Reset(_graphics.player.mainBodyChunk.pos);
            }

            _lastShownTubes[i] = isShown;

            if (isShown)
            {
                _allTubes[i].Update();
            }
        }

        for (int i = 0; i < _eyes.Length; ++i)
        {
            float growth = IsStageEye(i) ? 1f : _module.RotGrowth;
            float radius = _eyeRadii[i] * growth * (1f - _module.Dissolve);

            if (MorphingBody is { } morph)
            {
                radius = Mathf.Lerp(radius, Mathf.Min(radius, MorphHalfWidth(morph, i) * 0.6f), MorphShare(morph, 1f));
            }

            _eyes[i].rad = radius;
            _eyes[i].Update();
        }

        UpdateDigestLoop();
    }

    public void Reset()
    {
        Player body = _graphics.player;

        _side = body.flipDirection;
        _lastSide = _side;

        foreach (var deadLeg in _deadLegs)
        {
            foreach (var part in deadLeg.bodyParts)
            {
                part.Reset(body.firstChunk.pos);
            }
        }

        foreach (var dangler in _danglers)
        {
            foreach (var part in dangler.bodyParts)
            {
                part.Reset(body.firstChunk.pos);
            }
        }

        foreach (var tube in _allTubes)
        {
            tube.Reset(body.mainBodyChunk.pos);
        }
    }

    public void DrawSprites(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        if (!HasSprites)
        {
            return;
        }

        if (_module.IsTransformed)
        {
            _bodyColor = Config.CustomRotBodyColor ?? rCam.currentPalette.blackColor;

            for (int i = 0; i < _firstSprite; ++i)
            {
                sLeaser.sprites[i].isVisible = false;
            }
        }
        else
        {
            _bodyColor = sLeaser.sprites[0].color;
        }

        if (ShouldArrangeEyes(timeStacker))
        {
            ArrangeEyes(sLeaser, timeStacker);
        }

        DrawTentacles(sLeaser, rCam, timeStacker, camPos);
        DrawHangingParts(sLeaser, rCam, timeStacker, camPos);
        DrawEyes(sLeaser, rCam, timeStacker, camPos);

        if (_module.IsMorphing)
        {
            MoveRotToFront(sLeaser);
        }
        else if (_lastMorphing)
        {
            AddToContainer(sLeaser);
        }

        _lastMorphing = _module.IsMorphing;
    }

    public void TentOwnerFeelSomethingWithTentacle(Tracker.CreatureRepresentation? creatureRep, Vector2 feelPos)
    {
        if (_feelSomethingReactionDelay > 0 || _module.IsCarried(creatureRep?.representedCreature.realizedCreature))
        {
            return;
        }

        int index = FindEyeToward(feelPos);

        if (index >= 0)
        {
            _eyes[index].ReactToCreature(creatureRep);
            _graphics.player.room.PlaySound(SoundID.Daddy_React_To_Tentacle_Touch, _graphics.player.mainBodyChunk.pos, _graphics.player.abstractPhysicalObject);

            _feelSomethingReactionDelay = Random.Range(10, 40);
        }
    }

    public float TubeRadius(DaddyGraphics.DaddyTubeGraphic tube) => 2f;

    public Color TubeEffectColor(DaddyGraphics.DaddyTubeGraphic tube) => _module.RotEyeColor;

    public Color TubeBumpColor(DaddyGraphics.DaddyTubeGraphic tube) => tube is DaddyGraphics.DaddyDeadLeg deadLeg ? _module.RotEyeColor * Mathf.Lerp(0.5f, 0.2f, deadLeg.deadness) : _module.RotEyeColor;

    public Color RotBodyColor() => _bodyColor;

    public Vector2 TubeDeadLegPushOutFromPos(DaddyGraphics.DaddyTubeGraphic tube) => _graphics.player.mainBodyChunk.pos;

    public Color EyeBulbColor(int index) => _bodyColor;

    public Vector2 EyePosition(int index, float timeStacker)
    {
        Vector2 position = StageEyePosition(index, timeStacker);

        return MorphingBody is { } morph ? Vector2.Lerp(position, MorphSpot(morph, index, timeStacker), MorphShare(morph, timeStacker)) : position;
    }

    public Vector2 EyePushOutFromPos(int index, float timeStacker)
    {
        Vector2 position = StageEyePushOutFromPos(index, timeStacker);

        return MorphingBody is { } morph ? Vector2.Lerp(position, MorphAxis(morph, index, timeStacker).Axis, MorphShare(morph, timeStacker)) : position;
    }

    public int FindEyeToward(Vector2 target)
    {
        Vector2 position = _graphics.player.mainBodyChunk.pos;
        int index = -1;
        float best = float.MinValue;

        for (int i = 0; i < _eyes.Length; ++i)
        {
            if (!IsShown(i))
            {
                continue;
            }

            float score = Vector2.Dot((EyePosition(i, 1f) - position).normalized, (target - position).normalized)
                - (_eyes[i].soundSource != null ? 1f : 0f)
                - (_eyes[i].creatureRep != null ? 2f : 0f);

            if (score > best)
            {
                best = score;
                index = i;
            }
        }

        return index;
    }

    private float EyeRadius(int index) => Random.value * SpinePosition(_eyePositions[index].x, 1f).Radius * 1.1f + 2f;

    private (Vector2 Point, Vector2 Perpendicular, float Radius) SpinePosition(float share, float timeStacker)
    {
        float bodyLength = _graphics.player.bodyChunkConnections[0].distance;
        float tailLength = _graphics.tail.Sum(segment => segment.connectionRad);
        float bodyShare = bodyLength / (bodyLength + tailLength);
        int from = 0;
        float along = share / bodyShare;

        if (share >= bodyShare)
        {
            float tailAlong = Mathf.InverseLerp(bodyShare, 1f, share) * _graphics.tail.Length;

            from = Math.Min(Mathf.FloorToInt(tailAlong), _graphics.tail.Length - 1) + 1;
            along = tailAlong - (from - 1);
        }

        Vector2 start = SpinePoint(from, timeStacker);
        Vector2 end = SpinePoint(from + 1, timeStacker);
        Vector2 next = SpinePoint(Math.Min(from + 2, _graphics.tail.Length + 1), timeStacker);
        Vector2 direction = Vector2.Lerp(start - end, end - next, along).normalized;

        return (Vector2.Lerp(start, end, along), new Vector2(-direction.y, direction.x), Mathf.Lerp(SpinePointRadius(from), SpinePointRadius(from + 1), along));
    }

    private Vector2 SpinePoint(int index, float timeStacker)
    {
        return index < 2
            ? Vector2.Lerp(_graphics.player.bodyChunks[index].lastPos, _graphics.player.bodyChunks[index].pos, timeStacker)
            : Vector2.Lerp(_graphics.tail[index - 2].lastPos, _graphics.tail[index - 2].pos, timeStacker);
    }

    private float SpinePointRadius(int index) => index < 2 ? _graphics.player.bodyChunks[index].rad : _graphics.tail[index - 2].StretchedRad;

    private DaddyGraphics.DaddyDangleTube[] Danglers(int count)
    {
        DaddyGraphics.DaddyDangleTube[] danglers = new DaddyGraphics.DaddyDangleTube[count];
        DaddyGraphics.DaddyDangleTube.Connection first = DangleConnection(Random.value < 0.5f);
        DaddyGraphics.DaddyDangleTube.Connection second = DangleConnection(first.chunk != null);
        bool changesFirst = Random.value < 0.5f;

        for (int i = 0; i < count; ++i)
        {
            if (Random.value < 0.2f)
            {
                first = DangleConnection(Random.value < 0.5f);
                second = DangleConnection(first.chunk != null);
            }
            else
            {
                if (changesFirst)
                {
                    first = DangleConnection(second.chunk != null || Random.value < 0.2f);
                }
                else
                {
                    second = DangleConnection(first.chunk != null || Random.value < 0.2f);
                }

                changesFirst = !changesFirst;
            }

            SetLegPos(first);
            SetLegPos(second);
            danglers[i] = new DaddyGraphics.DaddyDangleTube(_graphics, this, i, Random.Range(2, 25), 0, first, second);
        }

        return danglers;
    }

    private DaddyGraphics.DaddyDangleTube.Connection DangleConnection(bool otherIsBodyChunk)
    {
        return otherIsBodyChunk
            ? new DaddyGraphics.DaddyDangleTube.Connection { daddyLeg = _tentacleGraphics[RotModule.MaxTentacles + Random.Range(0, RotModule.MaxTentacles)] }
            : new DaddyGraphics.DaddyDangleTube.Connection { chunk = _graphics.player.bodyChunks[Random.Range(0, _graphics.player.bodyChunks.Length)] };
    }

    private static void SetLegPos(DaddyGraphics.DaddyDangleTube.Connection connection)
    {
        if (connection.daddyLeg != null)
        {
            connection.legPos = Mathf.Lerp(0.1f, Mathf.Min(0.7f, 20f / connection.daddyLeg.segments.Length), Mathf.Pow(Random.value, 1.2f));
        }
    }

    private void LayOutBodyEyes()
    {
        int count = _eyePositions.Length - SmallEyeCount;
        float mass = 12f;

        for (int i = 0; i < count; ++i)
        {
            float order = (float)i / (count - 1);
            float chunkMass = Mathf.Lerp(mass * 0.2f, mass * Mathf.Lerp(0.3f, 1f, order), Mathf.Pow(Random.value, 1f - order));

            mass -= chunkMass;
            _eyeRadii[SmallEyeCount + i] = chunkMass * 3.5f + 3.5f;
            _eyePositions[SmallEyeCount + i] = Custom.RNV() * _eyeRadii[SmallEyeCount + i];
        }

        for (int pass = 0; pass < 5; ++pass)
        {
            for (int i = SmallEyeCount; i < _eyePositions.Length; ++i)
            {
                for (int j = SmallEyeCount; j < _eyePositions.Length; ++j)
                {
                    float spacing = (_eyeRadii[i] + _eyeRadii[j]) * 0.85f;
                    float distance = Vector2.Distance(_eyePositions[i], _eyePositions[j]);

                    if (i != j && distance < spacing)
                    {
                        _eyePositions[j] -= (_eyePositions[i] - _eyePositions[j]).normalized * (spacing - distance);
                    }
                }
            }

            for (int i = SmallEyeCount; i < _eyePositions.Length; ++i)
            {
                _eyePositions[i] *= 0.9f;
            }
        }

        Vector2 center = Vector2.zero;

        for (int i = SmallEyeCount; i < _eyePositions.Length; ++i)
        {
            center += _eyePositions[i] / count;
        }

        for (int i = SmallEyeCount; i < _eyePositions.Length; ++i)
        {
            _eyePositions[i] -= center;
        }
    }

    private void UseBothSides(RoomCamera.SpriteLeaser sLeaser)
    {
        FShader bothSidesCircle = RainWorld.TryGetRippleMaskedShaderVariant(-1, "JaggedCircle");

        foreach (var tube in _allTubes)
        {
            for (int i = tube.firstSprite; i < tube.firstSprite + tube.sprites; ++i)
            {
                sLeaser.sprites[i].shader = BothSidesShader;
            }
        }

        foreach (var eye in _eyes)
        {
            sLeaser.sprites[eye.firstSprite].shader = bothSidesCircle;

            for (int i = eye.firstSprite + 1; i < eye.firstSprite + eye.sprites; ++i)
            {
                sLeaser.sprites[i].shader = BothSidesShader;
            }
        }
    }

    private static FSprite MoveSprites(RoomCamera.SpriteLeaser sLeaser, int first, int count, FContainer container, FSprite anchor, bool isBehind)
    {
        for (int i = first; i < first + count; ++i)
        {
            FSprite sprite = sLeaser.sprites[i];

            sprite.RemoveFromContainer();
            container.AddChild(sprite);

            if (anchor.container == container)
            {
                if (isBehind)
                {
                    sprite.MoveBehindOtherNode(anchor);
                }
                else
                {
                    sprite.MoveInFrontOfOtherNode(anchor);
                }
            }

            if (!isBehind)
            {
                anchor = sprite;
            }
        }

        return anchor;
    }

    private void ArrangeEyes(RoomCamera.SpriteLeaser sLeaser, float timeStacker)
    {
        FSprite bodySprite = sLeaser.sprites[0];
        FSprite frontBulbSprite = sLeaser.sprites[4];
        FSprite frontSlitSprite = sLeaser.sprites[9];

        _isEyeCamouflaging = IsCamouflaging;

        for (int i = 0; i < _eyes.Length; ++i)
        {
            DaddyGraphics.Eye eye = _eyes[i];

            _isEyeBehind[i] = IsBehindBody(i, timeStacker);

            if (_isEyeBehind[i])
            {
                MoveSprites(sLeaser, eye.firstSprite, eye.sprites, bodySprite.container, bodySprite, isBehind: true);
            }
            else if (_isEyeCamouflaging)
            {
                frontBulbSprite = MoveSprites(sLeaser, eye.firstSprite, 1, bodySprite.container, frontBulbSprite, isBehind: false);
                frontSlitSprite = MoveSprites(sLeaser, eye.firstSprite + 1, eye.sprites - 1, bodySprite.container, frontSlitSprite, isBehind: false);
            }
            else
            {
                frontBulbSprite = MoveSprites(sLeaser, eye.firstSprite, eye.sprites, bodySprite.container, frontBulbSprite, isBehind: false);
            }
        }
    }

    private bool IsBehindBody(int index, float timeStacker)
    {
        if (index >= SmallEyeCount)
        {
            return false;
        }

        float side = Mathf.Abs(SideAt(_eyePositions[index].x, timeStacker));
        float radius = SpinePosition(_eyePositions[index].x, timeStacker).Radius;
        float eyeRadius = _eyeRadii[index];

        return side < 1f && !IsCamouflaging && side * Mathf.Abs(radius + 2f - eyeRadius) * _eyePositions[index].y + eyeRadius <= radius;
    }

    private float SideAt(float share, float timeStacker)
    {
        float side = Side(timeStacker);

        return Mathf.Pow(Mathf.Abs(side), Mathf.Lerp(1.2f, 0.3f, Mathf.Pow(share, 0.5f))) * Mathf.Sign(side);
    }

    private float Side(float timeStacker) => Mathf.Lerp(_lastSide, _side, timeStacker);

    private bool IsStageEye(int index) => _module.IsTransformed ? index >= SmallEyeCount : index < StageEyeCount;

    private bool IsMorphEye(int index) => _module.IsMorphing && !_module.IsTransformed && index >= StageEyeCount && index < StageEyeCount + Mathf.RoundToInt(_module.VoidSeaRot * (_eyes.Length - StageEyeCount));

    private float MorphHalfWidth(WatchermorphBody morph, int index) => morph.width * (1f - _morphSpots[index].x);

    private static float MorphShare(WatchermorphBody morph, float timeStacker) => Mathf.InverseLerp(0f, 0.5f, Mathf.Lerp(morph.lastWatcherMorph, morph.watcherMorph, timeStacker));

    private Vector2 MorphSpot(WatchermorphBody morph, int index, float timeStacker)
    {
        (Vector2 axis, Vector2 direction) = MorphAxis(morph, index, timeStacker);
        float sideways = _morphSpots[index].y * Mathf.Max(0f, MorphHalfWidth(morph, index) - DrawnRadius(_eyes[index]));

        return axis + new Vector2(-direction.y, direction.x) * sideways;
    }

    private (Vector2 Axis, Vector2 Direction) MorphAxis(WatchermorphBody morph, int index, float timeStacker)
    {
        float along = _morphSpots[index].x * (morph.bodyMovement.Length - 1);
        int segment = Mathf.Min((int)along, morph.bodyMovement.Length - 2);
        Vector2 from = MorphPoint(morph, segment, timeStacker);
        Vector2 to = MorphPoint(morph, segment + 1, timeStacker);

        return (Vector2.Lerp(from, to, along - segment), (to - from).normalized);
    }

    private static Vector2 MorphPoint(WatchermorphBody morph, int index, float timeStacker) => Vector2.Lerp(morph.lastBodyMovement[index], morph.bodyMovement[index], timeStacker);

    private void UpdateDigestLoop()
    {
        Room room = _graphics.player.room;

        if (_digestLoop == null || _digestLoop.room != room)
        {
            _digestLoop = new StaticSoundLoop(SoundID.Daddy_Digestion_LOOP, _module.MiddleOfBody, room, 0f, 1f);
        }

        _digestLoop.Update();

        if (_digestLoop.volume > 0f)
        {
            _digestLoop.pos = _module.MiddleOfBody;
        }

        _digestLoop.volume = Mathf.Lerp(_digestLoop.volume, Mathf.Pow(_module.Digesting, 0.8f), 0.2f);
    }

    private bool ShouldArrangeEyes(float timeStacker)
    {
        if (IsCamouflaging != _isEyeCamouflaging)
        {
            return true;
        }

        for (int i = 0; i < _isEyeBehind.Length; ++i)
        {
            if (IsBehindBody(i, timeStacker) != _isEyeBehind[i])
            {
                return true;
            }
        }

        return false;
    }

    private void DrawTentacles(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        FShader tentacleShader = Camo > 0f
            ? Custom.rainWorld.Shaders["PlayerSimpleCamo"]
            : _isBothSides
                ? BothSidesShader
                : RainWorld.TryGetRippleMaskedShaderVariant(_graphics.player.abstractPhysicalObject, "RippleBasic");

        for (int i = 0; i < _tentacleGraphics.Length; ++i)
        {
            DaddyGraphics.DaddyLegGraphic tentacleGraphic = _tentacleGraphics[i];
            bool isShown = _module.IsShownTentacle(i);

            if (isShown)
            {
                tentacleGraphic.DrawSprite(sLeaser, rCam, timeStacker, camPos);
            }

            for (int j = tentacleGraphic.firstSprite; j < tentacleGraphic.firstSprite + tentacleGraphic.sprites; ++j)
            {
                FSprite sprite = sLeaser.sprites[j];

                if (j < tentacleGraphic.firstSprite + tentacleGraphic.bumps.Length + 1)
                {
                    sprite.shader = tentacleShader;
                    sprite.alpha = 1f - Camo;
                    sprite.isVisible = isShown && Camo < 1f;
                }
                else
                {
                    sprite.isVisible = isShown;
                }
            }
        }
    }

    private void DrawHangingParts(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        for (int i = _tentacleGraphics.Length; i < _allTubes.Length; ++i)
        {
            DaddyGraphics.DaddyTubeGraphic tube = _allTubes[i];

            if (ShowsHangingParts)
            {
                tube.DrawSprite(sLeaser, rCam, timeStacker, camPos);
            }

            for (int j = tube.firstSprite; j < tube.firstSprite + tube.sprites; ++j)
            {
                sLeaser.sprites[j].isVisible = ShowsHangingParts;
            }
        }
    }

    private void DrawEyes(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        for (int i = 0; i < _eyes.Length; ++i)
        {
            DaddyGraphics.Eye eye = _eyes[i];
            bool isShown = IsShown(i);

            if (isShown)
            {
                eye.DrawSprite(sLeaser, rCam, timeStacker, camPos);
                sLeaser.sprites[eye.firstSprite].scale = DrawnRadius(eye) / 8f;
            }

            for (int j = eye.firstSprite; j < eye.firstSprite + eye.sprites; ++j)
            {
                sLeaser.sprites[j].isVisible = isShown;
            }

            if (!IsCamoMasked)
            {
                sLeaser.sprites[eye.firstSprite].isVisible &= Camo < 0.5f;
            }
        }
    }

    private bool IsShown(int index) => (IsStageEye(index) || IsMorphEye(index)) && _module.Dissolve < 1f && !_module.IsRotHidden;

    private static float DrawnRadius(DaddyGraphics.Eye eye) => eye.rad * 1.1f + 2f;

    private void MoveRotToFront(RoomCamera.SpriteLeaser sLeaser)
    {
        foreach (var eye in _eyes)
        {
            for (int i = eye.firstSprite; i < eye.firstSprite + eye.sprites; ++i)
            {
                sLeaser.sprites[i].MoveToFront();
            }
        }

        foreach (var tube in _allTubes)
        {
            for (int i = tube.firstSprite; i < tube.firstSprite + tube.sprites; ++i)
            {
                sLeaser.sprites[i].MoveToFront();
            }
        }
    }

    private Vector2 StageEyePosition(int index, float timeStacker)
    {
        (Vector2 hips, Vector2 head) = Spine(timeStacker);
        Vector2 position = _eyePositions[index];

        if (index >= SmallEyeCount)
        {
            Vector2 direction = (head - SpinePoint(3, timeStacker)).normalized;

            return Vector2.Lerp(hips, head, 0.5f) + (direction * position.x + new Vector2(-direction.y, direction.x) * position.y) * (1f - _module.Squeeze);
        }

        (Vector2 point, Vector2 perpendicular, float radius) = SpinePosition(position.x, timeStacker);

        return point + perpendicular * (Mathf.Abs(radius + 2f - _eyeRadii[index]) * SideAt(position.x, timeStacker) * position.y);
    }

    private Vector2 StageEyePushOutFromPos(int index, float timeStacker)
    {
        (Vector2 hips, Vector2 head) = Spine(timeStacker);
        Vector2 position = _eyePositions[index];

        if (index >= SmallEyeCount)
        {
            return Vector2.Lerp(hips, head, 0.5f);
        }

        (Vector2 point, Vector2 perpendicular, _) = SpinePosition(position.x, timeStacker);

        return point - perpendicular * (SideAt(position.x, timeStacker) * position.y * 200f);
    }

    private (Vector2 Hips, Vector2 Head) Spine(float timeStacker) => (SpinePoint(1, timeStacker), SpinePoint(0, timeStacker));
}
