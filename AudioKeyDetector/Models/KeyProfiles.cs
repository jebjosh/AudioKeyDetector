namespace AudioKeyDetector.Models;

/// <summary>
/// Contains reference key profiles used for key detection.
/// 
/// These profiles represent the "ideal" distribution of pitch classes for each key
/// according to different research methodologies and musical contexts.
/// </summary>
public static class KeyProfiles
{
    #region Krumhansl-Kessler Profiles (1990)
    /// <summary>
    /// Krumhansl-Kessler Major key profile.
    /// Derived from psychological probe-tone experiments.
    /// Classic algorithm - works well for classical music.
    /// </summary>
    public static readonly double[] KrumhanslMajor = new double[]
    {
        6.35,   // C  - Tonic (I) - most stable
        2.23,   // C# 
        3.48,   // D  - Supertonic (II)
        2.33,   // D# 
        4.38,   // E  - Mediant (III)
        4.09,   // F  - Subdominant (IV)
        2.52,   // F# 
        5.19,   // G  - Dominant (V) - second most stable
        2.39,   // G# 
        3.66,   // A  - Submediant (VI)
        2.29,   // A# 
        2.88    // B  - Leading tone (VII)
    };

    public static readonly double[] KrumhanslMinor = new double[]
    {
        6.33,   // C  - Tonic (i)
        2.68,   // C# 
        3.52,   // D  - Supertonic (ii)
        5.38,   // D# - Minor third (♭III)
        2.60,   // E  
        3.53,   // F  - Subdominant (iv)
        2.54,   // F# 
        4.75,   // G  - Dominant (v)
        3.98,   // G# - Submediant (♭VI)
        2.69,   // A  
        3.34,   // A# - Subtonic (♭VII)
        3.17    // B  
    };
    #endregion

    #region Temperley Profiles (1999)
    /// <summary>
    /// Temperley profiles from "What's Key for Key" paper.
    /// Often performs better on pop/rock music than Krumhansl.
    /// </summary>
    public static readonly double[] TemperleyMajor = new double[]
    {
        5.0, 2.0, 3.5, 2.0, 4.5, 4.0, 2.0, 4.5, 2.0, 3.5, 1.5, 4.0
    };

    public static readonly double[] TemperleyMinor = new double[]
    {
        5.0, 2.0, 3.5, 4.5, 2.0, 4.0, 2.0, 4.5, 3.5, 2.0, 1.5, 4.0
    };
    #endregion

    #region Albrecht-Shanahan Profiles (2013)
    /// <summary>
    /// Albrecht-Shanahan profiles derived from analysis of Bach chorales.
    /// Excellent for classical music, especially baroque.
    /// From "The Use of Large Corpora to Train a New Type of Key-Finding Algorithm"
    /// </summary>
    public static readonly double[] AlbrechtMajor = new double[]
    {
        0.238,  // C
        0.006,  // C#
        0.111,  // D
        0.006,  // D#
        0.137,  // E
        0.094,  // F
        0.016,  // F#
        0.214,  // G
        0.009,  // G#
        0.080,  // A
        0.008,  // A#
        0.081   // B
    };

    public static readonly double[] AlbrechtMinor = new double[]
    {
        0.220,  // C
        0.006,  // C#
        0.104,  // D
        0.123,  // D#
        0.019,  // E
        0.103,  // F
        0.012,  // F#
        0.214,  // G
        0.062,  // G#
        0.022,  // A
        0.061,  // A#
        0.052   // B
    };
    #endregion

    #region Bellman-Budge Profiles (1977/2005)
    /// <summary>
    /// Bellman-Budge profiles based on statistical analysis of baroque/classical music.
    /// Good for traditional Western art music.
    /// </summary>
    public static readonly double[] BellmanMajor = new double[]
    {
        16.80,  // C
        0.86,   // C#
        12.95,  // D
        1.41,   // D#
        13.49,  // E
        11.93,  // F
        1.25,   // F#
        20.28,  // G
        1.80,   // G#
        8.04,   // A
        0.62,   // A#
        10.57   // B
    };

    public static readonly double[] BellmanMinor = new double[]
    {
        18.16,  // C
        0.69,   // C#
        12.99,  // D
        13.34,  // D#
        1.07,   // E
        11.15,  // F
        1.38,   // F#
        21.07,  // G
        7.49,   // G#
        1.53,   // A
        0.92,   // A#
        10.21   // B
    };
    #endregion

    #region Simple Pitch Profiles
    /// <summary>
    /// Simple binary diatonic profile.
    /// 1.0 for scale tones, 0.0 for non-scale tones.
    /// Works surprisingly well for music with strong scale adherence.
    /// </summary>
    public static readonly double[] SimpleMajor = new double[]
    {
        1.0, 0.0, 1.0, 0.0, 1.0, 1.0, 0.0, 1.0, 0.0, 1.0, 0.0, 1.0
    };

    public static readonly double[] SimpleMinor = new double[]
    {
        1.0, 0.0, 1.0, 1.0, 0.0, 1.0, 0.0, 1.0, 1.0, 0.0, 1.0, 0.0
    };
    #endregion

    #region EDM Optimized Profiles
    /// <summary>
    /// Custom profiles optimized for Electronic Dance Music.
    /// Emphasizes tonic, fifth, and common synth/bass notes.
    /// Strong weighting on root and fifth (common in EDM basslines).
    /// </summary>
    public static readonly double[] EdmMajor = new double[]
    {
        10.0,   // C  - Root (heavily weighted for bass)
        1.0,    // C# 
        4.0,    // D  - Second
        1.0,    // D# 
        6.0,    // E  - Major third
        5.0,    // F  - Fourth
        1.5,    // F# 
        8.0,    // G  - Fifth (strong for EDM)
        1.0,    // G# 
        4.5,    // A  - Sixth
        2.0,    // A# 
        3.5     // B  - Seventh
    };

    public static readonly double[] EdmMinor = new double[]
    {
        10.0,   // C  - Root
        1.0,    // C# 
        4.0,    // D  - Second
        7.0,    // D# - Minor third (very important in minor EDM)
        1.0,    // E  
        5.0,    // F  - Fourth
        1.5,    // F# 
        8.0,    // G  - Fifth
        5.0,    // G# - Minor sixth
        1.5,    // A  
        4.0,    // A# - Minor seventh
        2.0     // B  
    };
    #endregion

    #region Harmonic Template Profiles
    /// <summary>
    /// Profiles based on harmonic series weighting.
    /// Strong emphasis on tonic triad with natural harmonic decay.
    /// Good for music with clear harmonic structure.
    /// </summary>
    public static readonly double[] HarmonicMajor = new double[]
    {
        8.0,    // C  - Root (fundamental)
        0.5,    // C# 
        3.0,    // D  - 9th partial (far)
        0.5,    // D# 
        5.0,    // E  - 5th partial (major third)
        3.0,    // F  - 4th partial region
        0.5,    // F# 
        6.0,    // G  - 3rd partial (fifth)
        0.5,    // G# 
        2.5,    // A  - 6th partial region
        0.5,    // A# 
        4.0     // B  - 7th partial (leading tone)
    };

    public static readonly double[] HarmonicMinor = new double[]
    {
        8.0,    // C  - Root
        0.5,    // C# 
        3.0,    // D  
        5.0,    // D# - Minor third
        0.5,    // E  
        3.0,    // F  - Fourth
        0.5,    // F# 
        6.0,    // G  - Fifth
        4.0,    // G# - Minor sixth
        0.5,    // A  
        3.5,    // A# - Minor seventh  
        1.5     // B  - Leading tone (less important in natural minor)
    };
    #endregion

    #region Camelot Wheel Mapping
    /// <summary>
    /// Camelot wheel mapping for DJ mixing compatibility.
    /// Maps musical keys to Camelot notation (used in DJ software like Rekordbox, Traktor).
    /// </summary>
    public static readonly Dictionary<(string Key, string Mode), string> CamelotWheel = new()
    {
        // Major keys (B suffix)
        { ("C", "Major"), "8B" },
        { ("G", "Major"), "9B" },
        { ("D", "Major"), "10B" },
        { ("A", "Major"), "11B" },
        { ("E", "Major"), "12B" },
        { ("B", "Major"), "1B" },
        { ("F#", "Major"), "2B" },
        { ("Db", "Major"), "3B" },
        { ("Ab", "Major"), "4B" },
        { ("Eb", "Major"), "5B" },
        { ("Bb", "Major"), "6B" },
        { ("F", "Major"), "7B" },
        
        // Minor keys (A suffix)
        { ("A", "Minor"), "8A" },
        { ("E", "Minor"), "9A" },
        { ("B", "Minor"), "10A" },
        { ("F#", "Minor"), "11A" },
        { ("C#", "Minor"), "12A" },
        { ("G#", "Minor"), "1A" },
        { ("D#", "Minor"), "2A" },
        { ("Bb", "Minor"), "3A" },
        { ("F", "Minor"), "4A" },
        { ("C", "Minor"), "5A" },
        { ("G", "Minor"), "6A" },
        { ("D", "Minor"), "7A" }
    };
    #endregion

    /// <summary>
    /// Gets the Camelot notation for a key
    /// </summary>
    public static string GetCamelotKey(string key, string mode)
    {
        string normalizedKey = NormalizeKeyName(key);
        
        if (CamelotWheel.TryGetValue((normalizedKey, mode), out string? camelot))
            return camelot;
        
        return "?";
    }

    /// <summary>
    /// Gets the appropriate profile pair for an algorithm
    /// </summary>
    public static (double[] Major, double[] Minor) GetProfiles(KeyDetectionAlgorithm algorithm)
    {
        return algorithm switch
        {
            KeyDetectionAlgorithm.KrumhanslSchmuckler => (KrumhanslMajor, KrumhanslMinor),
            KeyDetectionAlgorithm.Temperley => (TemperleyMajor, TemperleyMinor),
            KeyDetectionAlgorithm.AlbrechtShanahan => (AlbrechtMajor, AlbrechtMinor),
            KeyDetectionAlgorithm.SimplePitch => (SimpleMajor, SimpleMinor),
            KeyDetectionAlgorithm.BellmanBudge => (BellmanMajor, BellmanMinor),
            KeyDetectionAlgorithm.EdmOptimized => (EdmMajor, EdmMinor),
            KeyDetectionAlgorithm.HarmonicTemplate => (HarmonicMajor, HarmonicMinor),
            _ => (KrumhanslMajor, KrumhanslMinor)
        };
    }

    /// <summary>
    /// Gets a description of an algorithm
    /// </summary>
    public static string GetAlgorithmDescription(KeyDetectionAlgorithm algorithm)
    {
        return algorithm switch
        {
            KeyDetectionAlgorithm.KrumhanslSchmuckler => "Classic cognitive-based algorithm. Good for classical music.",
            KeyDetectionAlgorithm.Temperley => "Modified profiles optimized for pop/rock music.",
            KeyDetectionAlgorithm.AlbrechtShanahan => "Corpus-based profiles from Bach chorales. Excellent for classical.",
            KeyDetectionAlgorithm.SimplePitch => "Binary scale membership. Good for strongly diatonic music.",
            KeyDetectionAlgorithm.BellmanBudge => "Statistical analysis of baroque/classical. Traditional Western music.",
            KeyDetectionAlgorithm.EdmOptimized => "Custom profiles for electronic dance music. Emphasizes bass.",
            KeyDetectionAlgorithm.HarmonicTemplate => "Based on harmonic series. Good for clear harmonic content.",
            _ => "Unknown algorithm"
        };
    }

    private static string NormalizeKeyName(string key)
    {
        return key switch
        {
            "C#" => "Db",
            "D#" => "Eb", 
            "F#" => "F#",
            "G#" => "Ab",
            "A#" => "Bb",
            _ => key
        };
    }
}
