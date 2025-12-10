using System.IO;
using NAudio.Wave;
using NAudio.Vorbis;

namespace AudioKeyDetector.Services;

/// <summary>
/// Service for loading and preprocessing audio files.
/// 
/// === AUDIO LOADING EXPLANATION ===
/// 
/// Different audio formats require different decoders:
/// - WAV: Uncompressed PCM data, easy to read directly
/// - MP3: Compressed, needs decoding (NAudio built-in)
/// - FLAC: Lossless compression, uses MediaFoundation on Windows
/// - OGG/Vorbis: Common in games, needs NAudio.Vorbis
/// - M4A/WMA: Uses Windows MediaFoundation
/// 
/// PREPROCESSING STEPS:
/// 1. Load audio using appropriate decoder
/// 2. Convert to mono (average left/right channels for stereo)
/// 3. Resample to consistent sample rate (44100 Hz is standard)
/// 4. Normalize amplitude to prevent clipping issues
/// 5. Convert to double[] for FFT processing
/// 
/// WHY MONO?
/// - Key detection doesn't need stereo separation
/// - Reduces processing by half
/// - Most harmonic content is the same in both channels
/// </summary>
public class AudioLoaderService
{
    /// <summary>
    /// Target sample rate for analysis. 44100 Hz is CD quality and works well.
    /// </summary>
    public const int TargetSampleRate = 44100;

    /// <summary>
    /// Supported audio file extensions.
    /// </summary>
    public static readonly string[] SupportedExtensions = 
    { 
        ".wav", ".mp3", ".flac", ".ogg", ".aiff", ".aif", ".m4a", ".wma"
    };

    /// <summary>
    /// Result of loading an audio file.
    /// </summary>
    public class AudioLoadResult
    {
        public double[] Samples { get; set; } = Array.Empty<double>();
        public int SampleRate { get; set; }
        public TimeSpan Duration { get; set; }
        public string Format { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
    }

    /// <summary>
    /// Loads an audio file and converts it to mono samples for analysis.
    /// </summary>
    public async Task<AudioLoadResult> LoadAudioAsync(string filePath, CancellationToken cancellationToken = default)
    {
        return await Task.Run(() => LoadAudio(filePath), cancellationToken);
    }

    /// <summary>
    /// Synchronous audio loading.
    /// </summary>
    public AudioLoadResult LoadAudio(string filePath)
    {
        var result = new AudioLoadResult();

        try
        {
            if (!File.Exists(filePath))
            {
                result.ErrorMessage = "File not found";
                return result;
            }

            string extension = Path.GetExtension(filePath).ToLowerInvariant();
            result.Format = extension;

            // Select appropriate reader based on file type
            using WaveStream reader = CreateWaveReader(filePath, extension);
            
            if (reader == null)
            {
                result.ErrorMessage = $"Unsupported format: {extension}";
                return result;
            }

            result.Duration = reader.TotalTime;
            result.SampleRate = TargetSampleRate;
            
            // Read and process samples
            result.Samples = ReadAndProcessSamples(reader);
            result.Success = true;
        }
        catch (Exception ex)
        {
            result.ErrorMessage = $"Error loading audio: {ex.Message}";
        }

        return result;
    }

    /// <summary>
    /// Creates the appropriate NAudio reader for the file type.
    /// </summary>
    private WaveStream CreateWaveReader(string filePath, string extension)
    {
        return extension switch
        {
            ".wav" => new WaveFileReader(filePath),
            ".mp3" => new Mp3FileReader(filePath),
            ".aiff" or ".aif" => new AiffFileReader(filePath),
            ".ogg" => new VorbisWaveReader(filePath),
            // For FLAC, M4A, WMA - use MediaFoundation (Windows built-in codecs)
            ".m4a" or ".wma" or ".flac" => new MediaFoundationReader(filePath),
            _ => throw new NotSupportedException($"Format {extension} is not supported")
        };
    }

    /// <summary>
    /// Reads all samples, converts to mono, resamples, and normalizes.
    /// </summary>
    private double[] ReadAndProcessSamples(WaveStream reader)
    {
        // Convert to sample provider for easier processing
        var sampleProvider = reader.ToSampleProvider();
        
        // Convert to mono if stereo
        ISampleProvider monoProvider;
        if (sampleProvider.WaveFormat.Channels == 2)
        {
            monoProvider = new StereoToMonoSampleProvider(sampleProvider);
        }
        else if (sampleProvider.WaveFormat.Channels == 1)
        {
            monoProvider = sampleProvider;
        }
        else
        {
            // For multi-channel, just take first channel
            monoProvider = new MultiChannelToMonoSampleProvider(sampleProvider);
        }

        // Read all samples
        List<float> allSamples = new();
        float[] buffer = new float[monoProvider.WaveFormat.SampleRate]; // 1 second buffer
        
        int samplesRead;
        while ((samplesRead = monoProvider.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int i = 0; i < samplesRead; i++)
            {
                allSamples.Add(buffer[i]);
            }
        }

        // Resample if needed
        double[] samples;
        int sourceSampleRate = monoProvider.WaveFormat.SampleRate;
        
        if (sourceSampleRate != TargetSampleRate)
        {
            samples = Resample(allSamples.ToArray(), sourceSampleRate, TargetSampleRate);
        }
        else
        {
            samples = allSamples.Select(f => (double)f).ToArray();
        }

        // Normalize
        NormalizeSamples(samples);
        
        return samples;
    }

    /// <summary>
    /// Simple linear interpolation resampling.
    /// For key detection, this is sufficient - we don't need perfect quality.
    /// </summary>
    private double[] Resample(float[] source, int sourceSampleRate, int targetSampleRate)
    {
        double ratio = (double)sourceSampleRate / targetSampleRate;
        int targetLength = (int)(source.Length / ratio);
        double[] result = new double[targetLength];

        for (int i = 0; i < targetLength; i++)
        {
            double sourceIndex = i * ratio;
            int index = (int)sourceIndex;
            double fraction = sourceIndex - index;

            if (index + 1 < source.Length)
            {
                // Linear interpolation
                result[i] = source[index] * (1 - fraction) + source[index + 1] * fraction;
            }
            else if (index < source.Length)
            {
                result[i] = source[index];
            }
        }

        return result;
    }

    /// <summary>
    /// Normalizes samples to use the full [-1, 1] range.
    /// Prevents issues with very quiet or very loud files.
    /// </summary>
    private void NormalizeSamples(double[] samples)
    {
        if (samples.Length == 0) return;

        // Find peak amplitude
        double maxAbs = 0;
        foreach (double sample in samples)
        {
            double abs = Math.Abs(sample);
            if (abs > maxAbs) maxAbs = abs;
        }

        // Normalize if not silent
        if (maxAbs > 0.001)
        {
            double scale = 0.99 / maxAbs; // Slight headroom
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] *= scale;
            }
        }
    }

    /// <summary>
    /// Checks if a file extension is supported.
    /// </summary>
    public static bool IsSupportedFormat(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        return SupportedExtensions.Contains(ext);
    }

    /// <summary>
    /// Formats duration as mm:ss or hh:mm:ss.
    /// </summary>
    public static string FormatDuration(TimeSpan duration)
    {
        if (duration.TotalHours >= 1)
            return duration.ToString(@"h\:mm\:ss");
        return duration.ToString(@"m\:ss");
    }
}

/// <summary>
/// Converts stereo to mono by averaging channels.
/// </summary>
public class StereoToMonoSampleProvider : ISampleProvider
{
    private readonly ISampleProvider _source;
    private float[]? _sourceBuffer;

    public WaveFormat WaveFormat { get; }

    public StereoToMonoSampleProvider(ISampleProvider source)
    {
        if (source.WaveFormat.Channels != 2)
            throw new ArgumentException("Source must be stereo");
        
        _source = source;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 1);
    }

    public int Read(float[] buffer, int offset, int count)
    {
        int sourceSamplesRequired = count * 2;
        _sourceBuffer = EnsureBuffer(_sourceBuffer, sourceSamplesRequired);
        
        int sourceSamplesRead = _source.Read(_sourceBuffer, 0, sourceSamplesRequired);
        int monoSamplesRead = sourceSamplesRead / 2;
        
        for (int i = 0; i < monoSamplesRead; i++)
        {
            // Average left and right channels
            buffer[offset + i] = (_sourceBuffer[i * 2] + _sourceBuffer[i * 2 + 1]) / 2f;
        }
        
        return monoSamplesRead;
    }

    private static float[] EnsureBuffer(float[]? buffer, int size)
    {
        if (buffer == null || buffer.Length < size)
            return new float[size];
        return buffer;
    }
}

/// <summary>
/// Converts multi-channel audio to mono by taking the first channel.
/// </summary>
public class MultiChannelToMonoSampleProvider : ISampleProvider
{
    private readonly ISampleProvider _source;
    private readonly int _channels;
    private float[]? _sourceBuffer;

    public WaveFormat WaveFormat { get; }

    public MultiChannelToMonoSampleProvider(ISampleProvider source)
    {
        _source = source;
        _channels = source.WaveFormat.Channels;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 1);
    }

    public int Read(float[] buffer, int offset, int count)
    {
        int sourceSamplesRequired = count * _channels;
        _sourceBuffer = EnsureBuffer(_sourceBuffer, sourceSamplesRequired);
        
        int sourceSamplesRead = _source.Read(_sourceBuffer, 0, sourceSamplesRequired);
        int monoSamplesRead = sourceSamplesRead / _channels;
        
        for (int i = 0; i < monoSamplesRead; i++)
        {
            // Take first channel only
            buffer[offset + i] = _sourceBuffer[i * _channels];
        }
        
        return monoSamplesRead;
    }

    private static float[] EnsureBuffer(float[]? buffer, int size)
    {
        if (buffer == null || buffer.Length < size)
            return new float[size];
        return buffer;
    }
}
