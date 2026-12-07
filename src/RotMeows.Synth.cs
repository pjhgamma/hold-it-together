namespace HoldItTogether;

internal static partial class RotMeows
{
    private const int Rate = 44100;

    private const int FrameSize = 1024;

    private const int Hop = 256;

    private const int Bins = FrameSize / 2 + 1;

    private static readonly double[] _window = Hanning(FrameSize);

    private static readonly double[] _smooth = Normalized(Hanning(31));

    private static double[] Hanning(int size) => [.. Enumerable.Range(0, size).Select(i => 0.5 - Math.Cos(Math.PI * 2 * i / (size - 1)) * 0.5)];

    private static double[] Normalized(double[] values)
    {
        double sum = values.Sum();

        return [.. values.Select(value => value / sum)];
    }

    private static float[] Rot(float[] meow, int stage, float[] rotClip, int seed)
    {
        double strength = SystemState.RotLevelOf(stage);
        double size = Math.Pow(4 / 3.0, strength);
        double stretch = stage;
        double[] voice = Resampled(meow, 1 / size);
        Spectra spectra = Stft(voice);
        int frames = (int)Math.Ceiling((spectra.Count - 1 - FrameSize / Hop) * stretch + FrameSize / Hop);
        Spectra fill = Stft(LoudestStretch(rotClip, frames * Hop));
        double fuse = strength * 0.85;
        double formant = 1 / Math.Sqrt(size);
        double[] lowPass = LowPassGains(12000 / Math.Pow(size, 4));
        double[][] magnitudes = [.. Enumerable.Range(0, spectra.Count).Select(f => Magnitudes(spectra.Re[f], spectra.Im[f]))];
        double[][] angles = [.. Enumerable.Range(0, spectra.Count).Select(f => Angles(spectra.Re[f], spectra.Im[f]))];
        double[] phase = (double[])angles[0].Clone();
        double[] logMagnitude = new double[Bins];
        double[] logFill = new double[Bins];
        double[] logEnvelope = new double[Bins];
        double[] logFillEnvelope = new double[Bins];
        double[] envelope = new double[Bins];
        double[][] re = new double[frames][];
        double[][] im = new double[frames][];
        Random random = new(seed);

        for (int f = 0; f < frames; ++f)
        {
            double position = (f - FrameSize / Hop) / stretch + FrameSize / Hop;
            int index = (int)position;
            double[] fillRe = fill.Re[f];
            double[] fillIm = fill.Im[f];

            for (int k = 0; k < Bins; ++k)
            {
                logMagnitude[k] = Math.Log(Lerp(magnitudes[index][k], magnitudes[index + 1][k], position - index) + 1e-9);
                logFill[k] = Math.Log(Magnitude(fillRe[k], fillIm[k]) + 1e-9);
            }

            Smooth(logMagnitude, logEnvelope);
            Smooth(logFill, logFillEnvelope);

            for (int k = 0; k < Bins; ++k)
            {
                envelope[k] = Math.Exp(logEnvelope[k]);
            }

            re[f] = new double[Bins];
            im[f] = new double[Bins];

            for (int k = 0; k < Bins; ++k)
            {
                double source = k / formant;
                double warped = source >= Bins - 1 ? envelope[Bins - 1] : Lerp(envelope[(int)source], envelope[(int)source + 1], source - (int)source);
                double fused = warped * Math.Exp((logMagnitude[k] - logEnvelope[k]) * (1 - fuse) + (logFill[k] - logFillEnvelope[k]) * fuse) * lowPass[k];
                double voicePhase = random.NextDouble() < fuse ? Math.Atan2(fillIm[k], fillRe[k]) : phase[k];
                double expected = Math.PI * 2 * Hop * k / FrameSize;
                double delta = angles[index + 1][k] - angles[index][k] - expected;

                re[f][k] = fused * Math.Cos(voicePhase);
                im[f][k] = fused * Math.Sin(voicePhase);
                phase[k] += expected + delta - Math.Round(delta / (Math.PI * 2)) * Math.PI * 2;
            }
        }

        double[] rotted = Istft(new Spectra(re, im), (int)(voice.Length * stretch));

        Scale(rotted, Rms(voice) / (Rms(rotted) + 1e-9));

        double peak = rotted.Max(sample => Math.Abs(sample));

        if (peak > 1)
        {
            Scale(rotted, 1 / peak);
        }

        return Array.ConvertAll(rotted, sample => (float)sample);
    }

    private static double[] Resampled(float[] signal, double ratio)
    {
        double[] result = new double[Math.Max(2, (int)Math.Round(signal.Length / ratio))];
        double step = (signal.Length - 1) / (double)(result.Length - 1);

        for (int i = 0; i < result.Length; ++i)
        {
            double position = i * step;
            int index = Math.Min((int)position, signal.Length - 2);

            result[i] = Lerp(signal[index], signal[index + 1], position - index);
        }

        return result;
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static Spectra Stft(double[] signal)
    {
        double[] padded = new double[signal.Length + FrameSize * 2];

        Array.Copy(signal, 0, padded, FrameSize, signal.Length);

        int count = (padded.Length - FrameSize) / Hop + 1;
        double[][] re = new double[count][];
        double[][] im = new double[count][];
        double[] frameRe = new double[FrameSize];
        double[] frameIm = new double[FrameSize];

        for (int f = 0; f < count; ++f)
        {
            for (int i = 0; i < FrameSize; ++i)
            {
                frameRe[i] = padded[f * Hop + i] * _window[i];
                frameIm[i] = 0;
            }

            Fft(frameRe, frameIm, false);
            re[f] = new double[Bins];
            im[f] = new double[Bins];
            Array.Copy(frameRe, re[f], Bins);
            Array.Copy(frameIm, im[f], Bins);
        }

        return new Spectra(re, im);
    }

    private static double[] Istft(Spectra spectra, int length)
    {
        double[] output = new double[spectra.Count * Hop + FrameSize];
        double[] norm = new double[output.Length];
        double[] re = new double[FrameSize];
        double[] im = new double[FrameSize];

        for (int f = 0; f < spectra.Count; ++f)
        {
            for (int k = 0; k < Bins; ++k)
            {
                re[k] = spectra.Re[f][k];
                im[k] = spectra.Im[f][k];

                if (k > 0 && k < Bins - 1)
                {
                    re[FrameSize - k] = spectra.Re[f][k];
                    im[FrameSize - k] = -spectra.Im[f][k];
                }
            }

            Fft(re, im, true);

            for (int i = 0; i < FrameSize; ++i)
            {
                output[f * Hop + i] += re[i] * _window[i];
                norm[f * Hop + i] += _window[i] * _window[i];
            }
        }

        double[] result = new double[length];

        for (int i = 0; i < length && i + FrameSize < output.Length; ++i)
        {
            result[i] = output[i + FrameSize] / Math.Max(norm[i + FrameSize], 1e-6);
        }

        return result;
    }

    private static void Fft(double[] re, double[] im, bool inverse)
    {
        int n = re.Length;

        for (int i = 1, j = 0; i < n; ++i)
        {
            int bit = n >> 1;

            while (((j ^= bit) & bit) == 0)
            {
                bit >>= 1;
            }

            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }

        for (int half = 1; half < n; half <<= 1)
        {
            double angle = (inverse ? Math.PI : -Math.PI) / half;
            double stepRe = Math.Cos(angle);
            double stepIm = Math.Sin(angle);

            for (int i = 0; i < n; i += half << 1)
            {
                double wRe = 1;
                double wIm = 0;

                for (int j = 0; j < half; ++j)
                {
                    double oddRe = re[i | j | half] * wRe - im[i | j | half] * wIm;
                    double oddIm = re[i | j | half] * wIm + im[i | j | half] * wRe;

                    re[i | j | half] = re[i | j] - oddRe;
                    im[i | j | half] = im[i | j] - oddIm;
                    re[i | j] += oddRe;
                    im[i | j] += oddIm;

                    double nextRe = wRe * stepRe - wIm * stepIm;

                    wIm = wRe * stepIm + wIm * stepRe;
                    wRe = nextRe;
                }
            }
        }

        if (inverse)
        {
            for (int i = 0; i < n; ++i)
            {
                re[i] /= n;
                im[i] /= n;
            }
        }
    }

    private static double[] LoudestStretch(float[] clip, int length)
    {
        float[] source = Tiled(clip, length);
        double[] sums = new double[source.Length + 1];

        for (int i = 0; i < source.Length; ++i)
        {
            sums[i + 1] = sums[i] + source[i] * (double)source[i];
        }

        int best = 0;

        for (int start = 1; start + length <= source.Length; ++start)
        {
            if (sums[start + length] - sums[start] > sums[best + length] - sums[best])
            {
                best = start;
            }
        }

        double[] result = new double[length];

        for (int i = 0; i < length; ++i)
        {
            result[i] = source[best + i];
        }

        return result;
    }

    private static float[] Tiled(float[] source, int length)
    {
        if (source.Length > length)
        {
            return source;
        }

        int copies = length / source.Length + 2;
        float[] tiled = new float[source.Length * copies];

        for (int i = 0; i < copies; ++i)
        {
            Array.Copy(source, 0, tiled, i * source.Length, source.Length);
        }

        return tiled;
    }

    private static double[] LowPassGains(double cutoff)
    {
        double[] gains = new double[Bins];

        for (int k = 0; k < Bins; ++k)
        {
            gains[k] = 1 / (Math.Pow(k * (double)Rate / FrameSize / cutoff, 2) + 1);
        }

        return gains;
    }

    private static double[] Magnitudes(double[] re, double[] im)
    {
        double[] magnitudes = new double[Bins];

        for (int k = 0; k < Bins; ++k)
        {
            magnitudes[k] = Magnitude(re[k], im[k]);
        }

        return magnitudes;
    }

    private static double Magnitude(double re, double im) => Math.Sqrt(re * re + im * im);

    private static double[] Angles(double[] re, double[] im)
    {
        double[] angles = new double[Bins];

        for (int k = 0; k < Bins; ++k)
        {
            angles[k] = Math.Atan2(im[k], re[k]);
        }

        return angles;
    }

    private static void Smooth(double[] values, double[] smoothed)
    {
        int half = _smooth.Length / 2;

        for (int k = 0; k < Bins; ++k)
        {
            double sum = 0;

            for (int j = Math.Max(0, half - k); j < _smooth.Length && k + j - half < Bins; ++j)
            {
                sum += values[k + j - half] * _smooth[j];
            }

            smoothed[k] = sum;
        }
    }

    private static double Rms(double[] signal)
    {
        double sum = 0;

        foreach (var sample in signal)
        {
            sum += sample * sample;
        }

        return signal.Length == 0 ? 0 : Math.Sqrt(sum / signal.Length);
    }

    private static void Scale(double[] signal, double factor)
    {
        for (int i = 0; i < signal.Length; ++i)
        {
            signal[i] *= factor;
        }
    }

    private readonly struct Spectra(double[][] re, double[][] im)
    {
        public double[][] Re { get; } = re;

        public double[][] Im { get; } = im;

        public int Count => Re.Length;
    }
}
