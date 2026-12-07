using System.Text;
using RWCustom;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace HoldItTogether;

internal static partial class RotMeows
{
    public const string SoundName = "HoldItTogetherRotMeow";

    private const int KeptClips = 16;

    private static readonly (string Sound, string File)[] _meowFiles =
    [
        ("SlugcatMeowNormal", "MeowNormal"),
        ("SlugcatMeowWatcher", "MeowWatcher"),
        ("SlugcatMeowFat", "MeowFat"),
        ("SlugcatMeowCoarse", "MeowCoarse"),
        ("SlugcatMeowRivuletA", "MeowRivuletA"),
        ("SlugcatMeowRivuletB", "MeowRivuletB"),
        ("SlugcatMeowSpear", "MeowSpear"),
        ("SlugcatMeowSaint", "MeowWhispery"),
        ("SlugcatMeowSofanthiel", "MeowSofanthiel"),
        ("SlugcatMeowPup", "MeowPup")
    ];

    private static readonly string[] _rotClips = ["RWTW_NewLizard_Hiss_07", "RWTW_NewLizard_Growl_05", "RWTW_NewLizard_RotScreams_12"];

    private static readonly Dictionary<string, string[]> _sourcesOf = [];

    private static readonly AudioClip?[] _clips = new AudioClip?[KeptClips];

    private static SoundID? _sound;

    private static bool _isStarted;

    private static AudioClip?[]? _loading;

    private static int _slot;

    private static int _nextClip;

    private static string CacheFolder => Path.Combine(Custom.RootFolderDirectory(), "holdittogether");

    public static void RegisterSound()
    {
        _sound = new SoundID(SoundName, true);
    }

    public static bool IsMeow(SoundID sound) => _sourcesOf.ContainsKey(sound.value);

    public static SoundID? SoundFor(SoundID meow, int stage)
    {
        if (stage == 0 || !_sourcesOf.TryGetValue(meow.value, out string[] sources))
        {
            return null;
        }

        string[] caches = [.. sources.Select(source => CachePath(source, stage)).Where(File.Exists)];

        if (caches.Length == 0)
        {
            return null;
        }

        float[] samples = ReadCache(caches[Random.Range(0, caches.Length)]);
        AudioClip clip = AudioClip.Create($"{meow.value}_Rot{stage}", samples.Length, 2, Rate, false);

        clip.SetData(Stereo(samples), 0);
        Custom.rainWorld.processManager.soundLoader.allAudio[_slot].audio = [clip];

        if (_clips[_nextClip] is { } oldClip)
        {
            Object.Destroy(oldClip);
        }

        _clips[_nextClip] = clip;
        _nextClip = (_nextClip + 1) % KeptClips;

        return _sound;
    }

    public static void Update(RainWorld rainWorld)
    {
        if (_isStarted)
        {
            return;
        }

        if (_loading == null)
        {
            if (rainWorld.processManager?.soundLoader is not { assetBundlesLoaded: true } soundLoader)
            {
                return;
            }

            if (!ModManager.Watcher)
            {
                _isStarted = true;

                return;
            }

            AssetBundle bundle = AssetBundle.GetAllLoadedAssetBundles().First(loaded => loaded.name == "loadedsoundeffects");

            _slot = Array.FindIndex(soundLoader.allAudio, data => data.name == SoundName);
            _loading = [.. _rotClips.Select(clip => bundle.LoadAsset<AudioClip>(clip))];

            foreach (var clip in _loading)
            {
                clip?.LoadAudioData();
            }

            return;
        }

        if (_loading.Any(clip => clip != null && clip.loadState is AudioDataLoadState.Loading or AudioDataLoadState.Unloaded))
        {
            return;
        }

        float[]?[] rotClips = [.. _loading.Select(clip => clip == null ? null : Samples(clip))];

        if (rotClips.Any(samples => samples == null))
        {
            _isStarted = true;

            Plugin.LogWarning("Rotted meows are off: the Watcher's rot lizard sounds could not be read");

            return;
        }

        foreach (var (sound, file) in _meowFiles)
        {
            _sourcesOf[sound] = SourcesOf(file);
            _sourcesOf[sound + "Short"] = SourcesOf(file + "Short");
        }

        _isStarted = true;
        Task.Run(() => RenderAll(rotClips!));
    }

    private static string CachePath(string source, int stage) => Path.Combine(CacheFolder, $"{Path.GetFileNameWithoutExtension(source)}_{stage}.raw");

    private static float[] ReadCache(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        float[] samples = new float[bytes.Length / sizeof(float)];

        Buffer.BlockCopy(bytes, 0, samples, 0, samples.Length * sizeof(float));

        return samples;
    }

    private static float[] Stereo(float[] mono)
    {
        float[] stereo = new float[mono.Length * 2];

        for (int i = 0; i < mono.Length; ++i)
        {
            stereo[i * 2] = mono[i];
            stereo[i * 2 + 1] = mono[i];
        }

        return stereo;
    }

    private static float[]? Samples(AudioClip clip)
    {
        float[] data = new float[clip.samples * clip.channels];

        if (clip.samples == 0 || !clip.GetData(data, 0))
        {
            return null;
        }

        return Mono(data, clip.channels);
    }

    private static float[] Mono(float[] data, int channels)
    {
        if (channels <= 1)
        {
            return data;
        }

        float[] mono = new float[data.Length / channels];

        for (int i = 0; i < mono.Length; ++i)
        {
            float sum = 0;

            for (int j = 0; j < channels; ++j)
            {
                sum += data[i * channels + j];
            }

            mono[i] = sum / channels;
        }

        return mono;
    }

    private static string[] SourcesOf(string file) => [.. Enumerable.Range(0, 9).Select(i => AssetManager.ResolveFilePath($"soundeffects/{file}{(i > 0 ? i : "")}.wav")).Where(File.Exists)];

    private static void RenderAll(float[][] rotClips)
    {
        foreach (var sources in _sourcesOf.Values)
        {
            foreach (var source in sources)
            {
                for (int stage = 1; stage <= SystemState.MaxStage; ++stage)
                {
                    try
                    {
                        Render(source, stage, rotClips);
                    }
                    catch (Exception exception)
                    {
                        Plugin.LogWarning($"Rendering {Path.GetFileName(source)} at stage {stage} failed ({exception.Message})");
                    }
                }
            }
        }
    }

    private static void Render(string source, int stage, float[][] rotClips)
    {
        string cache = CachePath(source, stage);

        if (File.Exists(cache))
        {
            return;
        }

        float[]? meow = ReadWav(source);

        if (meow == null)
        {
            Plugin.LogWarning($"{Path.GetFileName(source)} has no sound data");

            return;
        }

        float[] rotted = Rot(meow, stage, rotClips[stage - 1], Path.GetFileName(cache).GetHashCode());
        byte[] bytes = new byte[rotted.Length * sizeof(float)];

        Buffer.BlockCopy(rotted, 0, bytes, 0, bytes.Length);
        Directory.CreateDirectory(CacheFolder);
        File.WriteAllBytes(cache + ".tmp", bytes);
        File.Move(cache + ".tmp", cache);
    }

    private static float[]? ReadWav(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        int channels = 1;

        for (int index = 12; index + 8 <= bytes.Length;)
        {
            string chunk = Encoding.ASCII.GetString(bytes, index, 4);
            int size = BitConverter.ToInt32(bytes, index + 4);

            if (chunk == "fmt ")
            {
                channels = BitConverter.ToInt16(bytes, index + 10);
            }
            else if (chunk == "data")
            {
                float[] data = new float[Math.Min(size, bytes.Length - index - 8) / 2];

                for (int i = 0; i < data.Length; ++i)
                {
                    data[i] = BitConverter.ToInt16(bytes, index + 8 + i * 2) / 32768f;
                }

                return Mono(data, channels);
            }

            index += 8 + size + (size & 1);
        }

        return null;
    }
}
