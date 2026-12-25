using System;
using System.Collections.Generic;

namespace SceneSpeak.Core
{
    /// <summary>
    /// Decides whether a short block of sound contains speech. It compares each block with the quietest recent level
    /// instead of a fixed loudness, so it also works with microphones that record very quietly.
    /// </summary>
    public sealed class SpeechGate
    {
        float floor = 1; int blocks;

        /// <summary>Level above the room's noise, 0 to 1, for the meter.</summary>
        public float Level { get; private set; }
        public float Peak { get; private set; }
        /// <summary>True once anyone has spoken since the last reset.</summary>
        public bool Heard { get; private set; }

        public void Reset() { floor = 1; blocks = 0; Level = Peak = 0; Heard = false; }

        /// <summary>Takes 20 ms of samples and returns true while they are speech.</summary>
        public bool Feed(float[] block)
        {
            float sum = 0; foreach (var x in block) { sum += x * x; Peak = Math.Max(Peak, Math.Abs(x)); }
            float rms = (float)Math.Sqrt(sum / block.Length); blocks++;
            if (rms > 1e-6f) floor = rms < floor ? floor + (rms - floor) * 0.5f : Math.Min(floor * 1.004f, 0.05f);
            double above = 20 * Math.Log10(Math.Max(rms, 1e-6f) / Math.Max(floor, 1e-5f));
            Level = Math.Max(Level * 0.85f, (float)Math.Max(0, Math.Min(1, (above - 3) / 32)));
            // The first quarter of a second only measures the room.
            bool speech = blocks > 12 && rms > Math.Max(floor * 3.2f, 0.0003f);
            Heard |= speech; return speech;
        }

        /// <summary>
        /// Cuts the recording down to the spoken part and silences the noise around it. Without this the recogniser
        /// turns the hiss before and after a sentence into extra words.
        /// </summary>
        public static List<float> Trim(List<float> data, int rate)
        {
            int n = rate / 50, first = -1, last = 0; var gate = new SpeechGate(); var block = new float[n];
            for (int i = 0; i + n <= data.Count; i += n) { data.CopyTo(i, block, 0, n); if (gate.Feed(block)) { if (first < 0) first = i; last = i + n; } }
            if (first < 0) return data;
            int from = Math.Max(0, first - rate * 3 / 10), to = Math.Min(data.Count, last + rate * 3 / 10), fade = rate / 10, pad = rate / 4;
            var cut = new List<float>(to - from + 2 * pad); cut.AddRange(new float[pad]);
            for (int i = from; i < to; i++) cut.Add(data[i] * Math.Min(1, Math.Min(i - from, to - 1 - i) / (float)fade));
            cut.AddRange(new float[pad]); return cut;
        }

        /// <summary>
        /// Spectral subtraction: the noise spectrum is measured on the quietest frames and taken away from every frame
        /// (512-sample Hann windows, 75% overlap).
        /// </summary>
        public static List<float> Denoise(List<float> data)
        {
            const int n = 512, hop = 128; int frames = (data.Count - n) / hop; if (frames < 20) return data;
            var window = new double[n]; for (int i = 0; i < n; i++) window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / n);
            var re = new double[frames][]; var im = new double[frames][]; var energy = new double[frames]; var order = new int[frames];
            for (int f = 0; f < frames; f++)
            {
                re[f] = new double[n]; im[f] = new double[n]; order[f] = f;
                for (int i = 0; i < n; i++) { re[f][i] = data[f * hop + i] * window[i]; energy[f] += re[f][i] * re[f][i]; }
                Fft(re[f], im[f], false);
            }
            Array.Sort((double[])energy.Clone(), order);
            int quiet = Math.Max(8, frames / 10); var noise = new double[n];
            for (int k = 0; k < quiet; k++) for (int i = 0; i < n; i++) noise[i] += (re[order[k]][i] * re[order[k]][i] + im[order[k]][i] * im[order[k]][i]) / quiet;
            var sum = new double[data.Count]; var last = new double[n]; for (int i = 0; i < n; i++) last[i] = 1;
            for (int f = 0; f < frames; f++)
            {
                for (int i = 0; i < n; i++)
                {
                    double p = re[f][i] * re[f][i] + im[f][i] * im[f][i], gain = Math.Sqrt(Math.Max(0.01, 1 - 2.0 * noise[i] / Math.Max(p, 1e-20)));
                    last[i] = gain = Math.Max(gain, last[i] * 0.6); re[f][i] *= gain; im[f][i] *= gain; // falling gains are smoothed, or the rest of the noise "chirps"
                }
                Fft(re[f], im[f], true);
                for (int i = 0; i < n; i++) sum[f * hop + i] += re[f][i] * window[i] / 1.5;
            }
            var clean = new List<float>(data.Count); foreach (var x in sum) clean.Add((float)x); return clean;
        }

        /// <summary>In-place radix-2 fast Fourier transform.</summary>
        static void Fft(double[] re, double[] im, bool inverse)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++) { int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); } }
            for (int len = 2; len <= n; len <<= 1)
            {
                double a = 2 * Math.PI / len * (inverse ? 1 : -1);
                for (int k = 0; k < len / 2; k++)
                {
                    double c = Math.Cos(a * k), s = Math.Sin(a * k);
                    for (int i = k; i < n; i += len) { int j = i + len / 2; double x = re[j] * c - im[j] * s, y = re[j] * s + im[j] * c; re[j] = re[i] - x; im[j] = im[i] - y; re[i] += x; im[i] += y; }
                }
            }
            if (inverse) for (int i = 0; i < n; i++) { re[i] /= n; im[i] /= n; }
        }
    }
}
