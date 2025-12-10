using MathNet.Numerics;
using MathNet.Numerics.IntegralTransforms;
using System.Numerics;

namespace AudioKeyDetector.Services;

/// <summary>
/// Fast Fourier Transform service for converting audio from time domain to frequency domain.
/// 
/// === ALGORITHM EXPLANATION ===
/// 
/// The FFT is the foundation of spectral audio analysis. Here's how it works:
/// 
/// 1. TIME DOMAIN vs FREQUENCY DOMAIN
///    - Audio waveforms are stored as amplitude values over time (time domain)
///    - To detect musical notes, we need to know which frequencies are present (frequency domain)
///    - The FFT converts between these two representations
/// 
/// 2. HOW FFT WORKS (simplified)
///    - Takes a window of N audio samples (typically 4096 or 8192)
///    - Outputs N/2 frequency "bins", each representing energy at a specific frequency
///    - Frequency resolution = SampleRate / WindowSize
///    - Example: 44100 Hz / 4096 = 10.77 Hz per bin
/// 
/// 3. WINDOWING
///    - Raw FFT assumes the signal is periodic (repeats forever)
///    - Sudden starts/stops cause "spectral leakage" (false frequencies)
///    - Window functions (Hann, Hamming) taper the edges to reduce this
/// 
/// 4. MAGNITUDE SPECTRUM
///    - FFT outputs complex numbers (real + imaginary parts)
///    - Magnitude = sqrt(real² + imaginary²) gives the energy at each frequency
///    - Phase information (angle) is typically discarded for pitch detection
/// </summary>
public class FftService
{
    /// <summary>
    /// Default FFT window size. Must be a power of 2.
    /// 4096 samples at 44.1kHz = ~93ms window = ~10.77 Hz resolution
    /// Good balance between frequency and time resolution.
    /// </summary>
    public const int DefaultWindowSize = 4096;

    /// <summary>
    /// Hop size (how much we slide the window between FFTs).
    /// Smaller = more time resolution but more computation.
    /// 50% overlap (HopSize = WindowSize/2) is common.
    /// </summary>
    public const int DefaultHopSize = 2048;

    /// <summary>
    /// Performs FFT on a window of audio samples.
    /// </summary>
    /// <param name="samples">Audio samples (should be windowSize length)</param>
    /// <param name="applyWindow">Whether to apply a Hann window function</param>
    /// <returns>Magnitude spectrum (half the input length)</returns>
    public double[] ComputeMagnitudeSpectrum(double[] samples, bool applyWindow = true)
    {
        int n = samples.Length;
        
        // Ensure power of 2
        if ((n & (n - 1)) != 0)
        {
            throw new ArgumentException("Sample count must be a power of 2");
        }

        // Apply window function to reduce spectral leakage
        double[] windowed = applyWindow ? ApplyHannWindow(samples) : samples;

        // Convert to complex array for FFT
        Complex[] complex = new Complex[n];
        for (int i = 0; i < n; i++)
        {
            complex[i] = new Complex(windowed[i], 0);
        }

        // Perform FFT (in-place)
        Fourier.Forward(complex, FourierOptions.Matlab);

        // Extract magnitude spectrum (only first half is unique due to symmetry)
        double[] magnitudes = new double[n / 2];
        for (int i = 0; i < n / 2; i++)
        {
            magnitudes[i] = complex[i].Magnitude;
        }

        return magnitudes;
    }

    /// <summary>
    /// Computes the power spectrum (magnitude squared).
    /// Often preferred as it better represents perceived loudness.
    /// </summary>
    public double[] ComputePowerSpectrum(double[] samples, bool applyWindow = true)
    {
        double[] magnitudes = ComputeMagnitudeSpectrum(samples, applyWindow);
        
        for (int i = 0; i < magnitudes.Length; i++)
        {
            magnitudes[i] = magnitudes[i] * magnitudes[i];
        }
        
        return magnitudes;
    }

    /// <summary>
    /// Applies a Hann (raised cosine) window function.
    /// 
    /// The Hann window smoothly tapers the signal to zero at the edges:
    /// w(n) = 0.5 * (1 - cos(2πn / (N-1)))
    /// 
    /// This reduces "spectral leakage" - false frequencies that appear
    /// because the FFT assumes the signal repeats forever.
    /// </summary>
    public double[] ApplyHannWindow(double[] samples)
    {
        int n = samples.Length;
        double[] windowed = new double[n];
        
        for (int i = 0; i < n; i++)
        {
            // Hann window formula
            double windowValue = 0.5 * (1.0 - Math.Cos(2.0 * Math.PI * i / (n - 1)));
            windowed[i] = samples[i] * windowValue;
        }
        
        return windowed;
    }

    /// <summary>
    /// Converts FFT bin index to frequency in Hz.
    /// </summary>
    /// <param name="binIndex">Index in the FFT output array</param>
    /// <param name="sampleRate">Audio sample rate (e.g., 44100)</param>
    /// <param name="fftSize">FFT window size</param>
    public static double BinToFrequency(int binIndex, int sampleRate, int fftSize)
    {
        return (double)binIndex * sampleRate / fftSize;
    }

    /// <summary>
    /// Converts frequency in Hz to FFT bin index.
    /// </summary>
    public static int FrequencyToBin(double frequency, int sampleRate, int fftSize)
    {
        return (int)Math.Round(frequency * fftSize / sampleRate);
    }

    /// <summary>
    /// Converts frequency to MIDI note number.
    /// A4 = 440 Hz = MIDI note 69
    /// Each semitone is a factor of 2^(1/12) ≈ 1.0595
    /// </summary>
    public static double FrequencyToMidi(double frequency)
    {
        if (frequency <= 0) return 0;
        return 69.0 + 12.0 * Math.Log2(frequency / 440.0);
    }

    /// <summary>
    /// Converts MIDI note number to frequency.
    /// </summary>
    public static double MidiToFrequency(int midiNote)
    {
        return 440.0 * Math.Pow(2.0, (midiNote - 69.0) / 12.0);
    }
}
