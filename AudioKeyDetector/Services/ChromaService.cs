using AudioKeyDetector.Models;

namespace AudioKeyDetector.Services;

/// <summary>
/// Service for extracting chroma (pitch class) features from audio.
/// 
/// === ALGORITHM EXPLANATION: CHROMA FEATURE EXTRACTION ===
/// 
/// Chroma features represent the distribution of energy across the 12 pitch classes
/// (C, C#, D, D#, E, F, F#, G, G#, A, A#, B), regardless of octave.
/// 
/// WHY CHROMA?
/// - A C note at 262 Hz and a C note at 524 Hz are both "C"
/// - For key detection, we care about which pitch classes are present, not which octave
/// - Chroma collapses all octaves into 12 bins
/// 
/// THE PROCESS:
/// 1. Compute FFT to get frequency spectrum
/// 2. For each frequency bin, calculate which pitch class it belongs to
/// 3. Sum the energy of all frequencies belonging to each pitch class
/// 4. Result: 12 values representing energy distribution across pitch classes
/// 
/// PITCH CLASS CALCULATION:
/// - Convert frequency to MIDI note: 69 + 12 * log2(freq / 440)
/// - Pitch class = MIDI note mod 12
/// - C = 0, C# = 1, D = 2, ... B = 11
/// </summary>
public class ChromaService
{
    private readonly FftService _fftService;

    // Frequency range for analysis (covers most musical content)
    private const double MinFrequency = 65.0;   // C2 (65.41 Hz) - low musical range
    private const double MaxFrequency = 2000.0; // B6 - upper useful range for harmony

    public ChromaService()
    {
        _fftService = new FftService();
    }

    /// <summary>
    /// Extracts a chroma profile from a complete audio signal.
    /// Processes multiple overlapping windows and averages the results.
    /// </summary>
    /// <param name="samples">Mono audio samples</param>
    /// <param name="sampleRate">Sample rate in Hz</param>
    /// <param name="windowSize">FFT window size (default 4096)</param>
    /// <param name="hopSize">Samples between windows (default 2048)</param>
    /// <returns>Averaged chroma profile for the entire audio</returns>
    public ChromaProfile ExtractChromaProfile(
        double[] samples, 
        int sampleRate,
        int windowSize = FftService.DefaultWindowSize,
        int hopSize = FftService.DefaultHopSize)
    {
        // Accumulator for chroma values across all frames
        double[] chromaSum = new double[12];
        int frameCount = 0;

        // Process audio in overlapping windows
        for (int start = 0; start + windowSize <= samples.Length; start += hopSize)
        {
            // Extract window
            double[] window = new double[windowSize];
            Array.Copy(samples, start, window, 0, windowSize);

            // Compute chroma for this window
            ChromaProfile frameChroma = ExtractChromaFromWindow(window, sampleRate, windowSize);

            // Accumulate
            for (int i = 0; i < 12; i++)
            {
                chromaSum[i] += frameChroma.PitchClassEnergies[i];
            }
            frameCount++;
        }

        // Average across all frames
        if (frameCount > 0)
        {
            for (int i = 0; i < 12; i++)
            {
                chromaSum[i] /= frameCount;
            }
        }

        ChromaProfile result = new ChromaProfile(chromaSum);
        result.Normalize();
        return result;
    }

    /// <summary>
    /// Extracts chroma from a single FFT window.
    /// </summary>
    private ChromaProfile ExtractChromaFromWindow(double[] samples, int sampleRate, int windowSize)
    {
        // Compute magnitude spectrum
        double[] spectrum = _fftService.ComputeMagnitudeSpectrum(samples);

        // Initialize chroma bins
        double[] chroma = new double[12];

        // Determine bin range to analyze
        int minBin = FftService.FrequencyToBin(MinFrequency, sampleRate, windowSize);
        int maxBin = Math.Min(
            FftService.FrequencyToBin(MaxFrequency, sampleRate, windowSize),
            spectrum.Length - 1
        );

        // Map each frequency bin to its pitch class
        for (int bin = minBin; bin <= maxBin; bin++)
        {
            double frequency = FftService.BinToFrequency(bin, sampleRate, windowSize);
            
            if (frequency < MinFrequency || frequency > MaxFrequency)
                continue;

            // Convert frequency to pitch class (0-11)
            int pitchClass = FrequencyToPitchClass(frequency);
            
            // Add energy to the corresponding chroma bin
            // Using squared magnitude (power) for better dynamic range
            chroma[pitchClass] += spectrum[bin] * spectrum[bin];
        }

        return new ChromaProfile(chroma);
    }

    /// <summary>
    /// Converts a frequency to its pitch class (0-11).
    /// 
    /// Uses the formula: pitchClass = round(12 * log2(freq / C0)) mod 12
    /// where C0 = 16.352 Hz (lowest C in MIDI)
    /// </summary>
    private int FrequencyToPitchClass(double frequency)
    {
        if (frequency <= 0) return 0;

        // Reference: C0 = 16.352 Hz
        const double C0 = 16.352;
        
        // Calculate pitch class
        // 12 * log2(f / C0) gives the number of semitones above C0
        // mod 12 wraps to pitch class (0 = C, 1 = C#, etc.)
        double semitones = 12.0 * Math.Log2(frequency / C0);
        int pitchClass = ((int)Math.Round(semitones) % 12 + 12) % 12;
        
        return pitchClass;
    }

    /// <summary>
    /// Extracts frame-by-frame chroma profiles (for visualization or detailed analysis).
    /// </summary>
    public List<ChromaProfile> ExtractChromaFrames(
        double[] samples,
        int sampleRate,
        int windowSize = FftService.DefaultWindowSize,
        int hopSize = FftService.DefaultHopSize)
    {
        List<ChromaProfile> frames = new();

        for (int start = 0; start + windowSize <= samples.Length; start += hopSize)
        {
            double[] window = new double[windowSize];
            Array.Copy(samples, start, window, 0, windowSize);

            ChromaProfile frameChroma = ExtractChromaFromWindow(window, sampleRate, windowSize);
            frameChroma.Normalize();
            frames.Add(frameChroma);
        }

        return frames;
    }
}
