using CommunityToolkit.Mvvm.ComponentModel;

namespace AudioKeyDetector.Models;

/// <summary>
/// Represents an audio file with its detected musical key information.
/// </summary>
public partial class AudioFile : ObservableObject
{
    [ObservableProperty]
    private string _fileName = string.Empty;

    [ObservableProperty]
    private string _filePath = string.Empty;

    [ObservableProperty]
    private string _detectedKey = "Analyzing...";

    [ObservableProperty]
    private string _mode = string.Empty; // Major or Minor

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConfidencePercent))]
    private double _confidence;

    [ObservableProperty]
    private string _duration = string.Empty;

    [ObservableProperty]
    private AnalysisStatus _status = AnalysisStatus.Pending;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private double _bpm;

    [ObservableProperty]
    private string _camelotKey = string.Empty; // Camelot wheel notation (e.g., "8A", "11B")

    [ObservableProperty]
    private string _algorithmUsed = string.Empty;

    /// <summary>
    /// Gets the full key name with mode (e.g., "C Major", "A Minor")
    /// </summary>
    public string FullKeyName => string.IsNullOrEmpty(Mode) ? DetectedKey : $"{DetectedKey} {Mode}";

    /// <summary>
    /// Gets the confidence as a percentage string
    /// </summary>
    public string ConfidencePercent => $"{Confidence * 100:F0}%";
}

/// <summary>
/// Represents the analysis status of an audio file
/// </summary>
public enum AnalysisStatus
{
    Pending,
    Analyzing,
    Completed,
    Error
}

/// <summary>
/// Available key detection algorithms
/// </summary>
public enum KeyDetectionAlgorithm
{
    /// <summary>
    /// Krumhansl-Schmuckler: Classic algorithm based on cognitive research.
    /// Good for classical and well-tempered music.
    /// </summary>
    KrumhanslSchmuckler,

    /// <summary>
    /// Temperley: Modified profiles that often work better for pop/rock.
    /// </summary>
    Temperley,

    /// <summary>
    /// Albrecht-Shanahan: Profiles derived from a large corpus of Bach chorales.
    /// Excellent for classical music.
    /// </summary>
    AlbrechtShanahan,

    /// <summary>
    /// Simple Pitch: Uses simple binary scale membership.
    /// Works well for music with strong diatonic adherence.
    /// </summary>
    SimplePitch,

    /// <summary>
    /// Bellman-Budge: Derived from analysis of baroque/classical music.
    /// Good for traditional Western music.
    /// </summary>
    BellmanBudge,

    /// <summary>
    /// EDM Optimized: Custom profiles tuned for electronic dance music.
    /// Emphasizes bass and synth frequencies common in EDM.
    /// </summary>
    EdmOptimized,

    /// <summary>
    /// Harmonic Template Matching: Uses harmonic series weighting.
    /// Good for music with clear harmonic content.
    /// </summary>
    HarmonicTemplate
}
