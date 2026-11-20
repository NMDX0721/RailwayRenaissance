using System;
using UnityEngine;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// Offline audio levels for one moment of a clip: the same four numbers the live stage reads from the playing AudioSource
    /// (power and the low / mid / high bands), computed straight from the decoded samples so a video can be rendered faster or slower than real time.
    /// </summary>
    public sealed class MusicAudioAnalysis
    {
        const int Window = 1024;   // 1024 samples -> 512 bins of about 43 Hz at 44.1 kHz, like AudioSource.GetSpectrumData
        readonly AudioClip clip;
        readonly float[] raw, mono = new float[Window], re = new float[Window], im = new float[Window], hann = new float[Window];
        readonly float[] spectrum = new float[Window / 2];

        public MusicAudioAnalysis(AudioClip clip)
        {
            this.clip = clip;
            raw = new float[Window * Mathf.Max(1, clip.channels)];
            for (int i = 0; i < Window; i++) hann[i] = .5f - .5f * Mathf.Cos(2f * Mathf.PI * i / (Window - 1));
        }

        public bool Ready => clip != null && clip.loadState == AudioDataLoadState.Loaded && clip.loadType == AudioClipLoadType.DecompressOnLoad;

        /// <summary>Levels at `seconds`: power is the RMS of the window; bands use the live stage's own bin ranges and gains, so the look matches.</summary>
        public void Measure(double seconds, out float power, out float low, out float mid, out float high)
        {
            power = low = mid = high = 0;
            if (clip == null) return;
            int start = Mathf.Clamp((int)(seconds * clip.frequency), 0, Mathf.Max(0, clip.samples - Window));
            if (!clip.GetData(raw, start)) return;
            int channels = Mathf.Max(1, clip.channels); double sum = 0;
            for (int i = 0; i < Window; i++)
            {
                float v = 0; for (int c = 0; c < channels; c++) v += raw[i * channels + c];
                mono[i] = v / channels; sum += mono[i] * mono[i];
            }
            power = Mathf.Sqrt((float)(sum / Window));
            for (int i = 0; i < Window; i++) { re[i] = mono[i] * hann[i]; im[i] = 0; }
            Fft(re, im);
            for (int i = 0; i < spectrum.Length; i++) spectrum[i] = 4f * Mathf.Sqrt(re[i] * re[i] + im[i] * im[i]) / Window;
            double sumLow = 0, sumMid = 0, sumHigh = 0;
            for (int i = 1; i <= 6; i++) sumLow += spectrum[i] * spectrum[i];
            for (int i = 7; i <= 70; i++) sumMid += spectrum[i] * spectrum[i];
            for (int i = 71; i <= 255; i++) sumHigh += spectrum[i] * spectrum[i];
            low = Mathf.Clamp01(Mathf.Sqrt((float)(sumLow / 6)) * 9f);
            mid = Mathf.Clamp01(Mathf.Sqrt((float)(sumMid / 64)) * 22f);
            high = Mathf.Clamp01(Mathf.Sqrt((float)(sumHigh / 185)) * 60f);
            if (low + mid + high <= .0001f) low = mid = high = Mathf.Clamp01(power * 4);
        }

        // In-place radix-2 FFT; the length is a power of two.
        static void Fft(float[] re, float[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                float angle = -2f * Mathf.PI / len, wr = Mathf.Cos(angle), wi = Mathf.Sin(angle);
                for (int i = 0; i < n; i += len)
                {
                    float cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = i + k + len / 2;
                        float tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti;
                        float next = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = next;
                    }
                }
            }
        }
    }
}
