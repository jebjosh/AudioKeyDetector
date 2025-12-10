using System;
using System.Linq;
using AudioKeyDetector.Models;
using MathNet.Numerics;
using MathNet.Numerics.IntegralTransforms;

namespace AudioKeyDetector.Services;

/// <summary>
/// Advanced key detection using HPCP (Harmonic Pitch Class Profile).
/// 
/// This implements a similar approach to Essentia's key detection but in pure C#.
/// It's more accurate than simple chroma because it:
/// 1. Uses spectral peak detection instead of raw bin magnitudes
/// 2. Applies harmonic weighting to reduce octave errors
/// 3. Uses multiple key profiles and ensemble voting
/// 
/// Based on research from:
/// - Gómez, E. (2006). "Tonal Description of Music Audio Signals"
/// - Müller, M. (2015). "Fundamentals of Music Processing"
/// </summary>
public class HpcpKeyDetectionService
{
    private const int FFT_SIZE = 8192;      // Larger FFT for better frequency resolution
    private const int HOP_SIZE = 4096;      // 50% overlap
    private const double MIN_FREQ = 40.0;   // ~E1
    private const double MAX_FREQ = 5000.0; // High enough for harmonics
    private const int NUM_HARMONICS = 4;    // Number of harmonics to consider
    private const double HARMONIC_DECAY = 0.6; // Decay factor per harmonic
    private const double PEAK_THRESHOLD = 0.001; // Minimum peak magnitude

    /// <summary>
    /// Reference frequency for A4 (concert pitch).
    /// </summary>
    private const double A4_FREQ = 440.0;

    /// <summary>
    /// Key profiles for major keys (Temperley's 1999 profiles - good for pop/rock).
    /// </summary>
    private static readonly double[] TemperleyMajor = { 5.0, 2.0, 3.5, 2.0, 4.5, 4.0, 2.0, 4.5, 2.0, 3.5, 1.5, 4.0 };
    private static readonly double[] TemperleyMinor = { 5.0, 2.0, 3.5, 4.5, 2.0, 4.0, 2.0, 4.5, 3.5, 2.0, 1.5, 4.0 };

    /// <summary>
    /// Krumhansl profiles (cognitive studies - good baseline).
    /// </summary>
    private static readonly double[] KrumhanslMajor = { 6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88 };
    private static readonly double[] KrumhanslMinor = { 6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17 };

    /// <summary>
    /// EDM-optimized profiles (emphasis on root, fifth, bass frequencies).
    /// </summary>
    private static readonly double[] EdmMajor = { 10.0, 1.0, 3.0, 1.5, 6.0, 4.0, 1.5, 8.0, 1.5, 3.5, 1.0, 3.0 };
    private static readonly double[] EdmMinor = { 10.0, 1.0, 3.5, 7.0, 1.5, 4.0, 1.5, 8.0, 4.0, 2.0, 1.0, 3.5 };

    /// <summary>
    /// Sha'ath profiles (optimized for electronic music).
    /// </summary>
    private static readonly double[] ShaathMajor = { 6.6, 2.0, 3.5, 2.3, 4.6, 4.0, 2.5, 5.2, 2.4, 3.7, 2.3, 3.4 };
    private static readonly double[] ShaathMinor = { 6.5, 2.8, 3.5, 5.4, 2.7, 3.5, 2.5, 5.2, 4.0, 2.7, 4.3, 3.2 };

    /// <summary>
    /// Detects the key using HPCP features and multiple profiles.
    /// </summary>
    public KeyDetectionService.KeyDetectionResult DetectKey(double[] samples, int sampleRate)
    {
        // Step 1: Compute HPCP (Harmonic Pitch Class Profile)
        var hpcp = ComputeHPCP(samples, sampleRate);
        
        if (hpcp == null || hpcp.All(v => v == 0))
        {
            return new KeyDetectionService.KeyDetectionResult
            {
                Key = "?",
                Mode = "Unknown",
                Confidence = 0,
                AlgorithmUsed = "HPCP (no signal)"
            };
        }

        // Step 2: Try multiple profiles and vote
        var results = new[]
        {
            MatchProfile(hpcp, TemperleyMajor, TemperleyMinor, "Temperley"),
            MatchProfile(hpcp, KrumhanslMajor, KrumhanslMinor, "Krumhansl"),
            MatchProfile(hpcp, EdmMajor, EdmMinor, "EDM"),
            MatchProfile(hpcp, ShaathMajor, ShaathMinor, "Shaath")
        };

        // Step 3: Ensemble voting
        var votes = new Dictionary<string, (int count, double totalCorr)>();
        foreach (var result in results)
        {
            var keyStr = $"{result.Key} {result.Mode}";
            if (!votes.ContainsKey(keyStr))
                votes[keyStr] = (0, 0);
            var current = votes[keyStr];
            votes[keyStr] = (current.count + 1, current.totalCorr + result.Correlation);
        }

        // Find winner
        var winner = votes.OrderByDescending(v => v.Value.count)
                          .ThenByDescending(v => v.Value.totalCorr)
                          .First();

        var parts = winner.Key.Split(' ');
        var key = parts[0];
        var mode = parts[1];
        var avgCorr = winner.Value.totalCorr / winner.Value.count;
        var voteRatio = winner.Value.count / (double)results.Length;

        // Confidence based on vote agreement and correlation strength
        var confidence = (voteRatio * 0.5) + (Math.Min(1.0, avgCorr) * 0.5);

        return new KeyDetectionService.KeyDetectionResult
        {
            Key = key,
            Mode = mode,
            Confidence = Math.Clamp(confidence, 0.05, 0.99),
            Correlation = avgCorr,
            CamelotKey = KeyProfiles.GetCamelotKey(key, mode),
            AlgorithmUsed = $"HPCP-Ensemble ({winner.Value.count}/4 votes)"
        };
    }

    /// <summary>
    /// Computes HPCP (Harmonic Pitch Class Profile) from audio samples.
    /// 
    /// HPCP is superior to simple chroma because it:
    /// 1. Detects spectral peaks (not just bin magnitudes)
    /// 2. Maps peaks to pitch classes with sub-semitone accuracy
    /// 3. Weights harmonics to reduce octave errors
    /// </summary>
    private double[]? ComputeHPCP(double[] samples, int sampleRate)
    {
        var hpcp = new double[12];
        int frameCount = 0;

        // Apply Hann window
        var window = Window.Hann(FFT_SIZE);

        for (int i = 0; i <= samples.Length - FFT_SIZE; i += HOP_SIZE)
        {
            // Extract and window frame
            var frame = new Complex32[FFT_SIZE];
            for (int j = 0; j < FFT_SIZE; j++)
            {
                frame[j] = new Complex32((float)(samples[i + j] * window[j]), 0);
            }

            // FFT
            Fourier.Forward(frame, FourierOptions.Matlab);

            // Compute magnitude spectrum
            var magnitudes = new double[FFT_SIZE / 2];
            for (int j = 0; j < FFT_SIZE / 2; j++)
            {
                magnitudes[j] = frame[j].Magnitude;
            }

            // Find spectral peaks
            var peaks = FindSpectralPeaks(magnitudes, sampleRate);

            // Map peaks to pitch classes with harmonic weighting
            foreach (var (freq, mag) in peaks)
            {
                // Skip frequencies outside our range
                if (freq < MIN_FREQ || freq > MAX_FREQ)
                    continue;

                // Calculate pitch class (0-11, C=0)
                double pitchClass = FrequencyToPitchClass(freq);
                int bin = (int)Math.Round(pitchClass) % 12;

                // Add contribution with magnitude weighting
                hpcp[bin] += mag;

                // Also consider sub-harmonics (to reduce octave errors)
                // If we detect a note, its sub-harmonics should also contribute
                for (int h = 2; h <= NUM_HARMONICS; h++)
                {
                    double subFreq = freq / h;
                    if (subFreq >= MIN_FREQ)
                    {
                        double subPitchClass = FrequencyToPitchClass(subFreq);
                        int subBin = (int)Math.Round(subPitchClass) % 12;
                        hpcp[subBin] += mag * Math.Pow(HARMONIC_DECAY, h - 1);
                    }
                }
            }

            frameCount++;
        }

        if (frameCount == 0)
            return null;

        // Normalize
        double max = hpcp.Max();
        if (max > 0)
        {
            for (int i = 0; i < 12; i++)
                hpcp[i] /= max;
        }

        return hpcp;
    }

    /// <summary>
    /// Finds spectral peaks using parabolic interpolation.
    /// </summary>
    private List<(double freq, double mag)> FindSpectralPeaks(double[] magnitudes, int sampleRate)
    {
        var peaks = new List<(double freq, double mag)>();
        double freqResolution = sampleRate / (double)FFT_SIZE;

        for (int i = 1; i < magnitudes.Length - 1; i++)
        {
            // Is this a local maximum?
            if (magnitudes[i] > magnitudes[i - 1] && 
                magnitudes[i] > magnitudes[i + 1] &&
                magnitudes[i] > PEAK_THRESHOLD)
            {
                // Parabolic interpolation for sub-bin accuracy
                double alpha = magnitudes[i - 1];
                double beta = magnitudes[i];
                double gamma = magnitudes[i + 1];

                double p = 0.5 * (alpha - gamma) / (alpha - 2 * beta + gamma);
                double interpolatedBin = i + p;
                double interpolatedMag = beta - 0.25 * (alpha - gamma) * p;

                double freq = interpolatedBin * freqResolution;
                peaks.Add((freq, interpolatedMag));
            }
        }

        // Sort by magnitude and take top peaks
        return peaks.OrderByDescending(p => p.mag).Take(50).ToList();
    }

    /// <summary>
    /// Converts frequency to pitch class (0-11, C=0).
    /// </summary>
    private double FrequencyToPitchClass(double freq)
    {
        // MIDI note number formula, then mod 12
        // Note: A4 = 440 Hz = MIDI 69
        // C0 = MIDI 12
        double midiNote = 12.0 * Math.Log2(freq / A4_FREQ) + 69;
        return ((midiNote % 12) + 12 + 3) % 12; // +3 to shift from A=0 to C=0
    }

    /// <summary>
    /// Matches HPCP against key profiles using Pearson correlation.
    /// </summary>
    private KeyDetectionService.KeyDetectionResult MatchProfile(
        double[] hpcp, 
        double[] majorProfile, 
        double[] minorProfile, 
        string profileName)
    {
        var results = new List<(string key, string mode, double corr)>();
        string[] keyNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        for (int shift = 0; shift < 12; shift++)
        {
            // Rotate profile to match different keys
            var rotatedMajor = RotateProfile(majorProfile, shift);
            var rotatedMinor = RotateProfile(minorProfile, shift);

            double corrMajor = PearsonCorrelation(hpcp, rotatedMajor);
            double corrMinor = PearsonCorrelation(hpcp, rotatedMinor);

            results.Add((keyNames[shift], "Major", corrMajor));
            results.Add((keyNames[shift], "Minor", corrMinor));
        }

        var best = results.OrderByDescending(r => r.corr).First();

        return new KeyDetectionService.KeyDetectionResult
        {
            Key = best.key,
            Mode = best.mode,
            Correlation = best.corr,
            Confidence = Math.Clamp((best.corr + 1) / 2, 0.05, 0.99),
            CamelotKey = KeyProfiles.GetCamelotKey(best.key, best.mode),
            AlgorithmUsed = $"HPCP-{profileName}"
        };
    }

    /// <summary>
    /// Rotates a profile by the specified number of semitones.
    /// </summary>
    private double[] RotateProfile(double[] profile, int shift)
    {
        var rotated = new double[12];
        for (int i = 0; i < 12; i++)
        {
            rotated[i] = profile[(i - shift + 12) % 12];
        }
        return rotated;
    }

    /// <summary>
    /// Computes Pearson correlation between two arrays.
    /// </summary>
    private double PearsonCorrelation(double[] x, double[] y)
    {
        if (x.Length != y.Length || x.Length == 0)
            return 0;

        double meanX = x.Average();
        double meanY = y.Average();

        double sumXY = 0, sumX2 = 0, sumY2 = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double dx = x[i] - meanX;
            double dy = y[i] - meanY;
            sumXY += dx * dy;
            sumX2 += dx * dx;
            sumY2 += dy * dy;
        }

        double denom = Math.Sqrt(sumX2 * sumY2);
        return denom > 0 ? sumXY / denom : 0;
    }
}
