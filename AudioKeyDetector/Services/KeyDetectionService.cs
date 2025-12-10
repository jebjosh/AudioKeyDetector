using AudioKeyDetector.Models;

namespace AudioKeyDetector.Services;

/// <summary>
/// Service for detecting the musical key of audio using multiple algorithms.
/// 
/// === AVAILABLE ALGORITHMS ===
/// 
/// 1. KRUMHANSL-SCHMUCKLER (1990)
///    - Based on cognitive psychology probe-tone experiments
///    - Classic algorithm, good baseline for classical music
///    - May struggle with modern pop/electronic music
/// 
/// 2. TEMPERLEY (1999)
///    - Modified Krumhansl profiles
///    - Often better for pop/rock music
///    - From "What's Key for Key" paper
/// 
/// 3. ALBRECHT-SHANAHAN (2013)
///    - Derived from statistical analysis of Bach chorales
///    - Excellent for classical music, especially baroque
///    - Uses corpus-based learning
/// 
/// 4. BELLMAN-BUDGE (1977/2005)
///    - Based on baroque/classical music statistics
///    - Good for traditional Western art music
/// 
/// 5. SIMPLE PITCH
///    - Binary scale membership (1 for scale tones, 0 otherwise)
///    - Works well for strongly diatonic music
///    - Simple but often effective
/// 
/// 6. EDM OPTIMIZED
///    - Custom profiles for electronic dance music
///    - Emphasizes bass and synth frequencies
///    - Strong weighting on root and fifth
/// 
/// 7. HARMONIC TEMPLATE
///    - Based on harmonic series relationships
///    - Good for music with clear harmonic structure
/// 
/// 8. ENSEMBLE (combines all)
///    - Uses weighted voting across all algorithms
///    - Most robust but slower
/// </summary>
public class KeyDetectionService
{
    private readonly ChromaService _chromaService;

    /// <summary>
    /// Represents a detected key with confidence information.
    /// </summary>
    public class KeyDetectionResult
    {
        public string Key { get; set; } = string.Empty;
        public string Mode { get; set; } = string.Empty;
        public double Correlation { get; set; }
        public double Confidence { get; set; }
        public string CamelotKey { get; set; } = string.Empty;
        public string AlgorithmUsed { get; set; } = string.Empty;
        public List<(string Key, string Mode, double Correlation)> Alternatives { get; set; } = new();
        
        // For ensemble results
        public Dictionary<string, (string Key, string Mode)>? AlgorithmResults { get; set; }
    }

    public KeyDetectionService()
    {
        _chromaService = new ChromaService();
    }

    /// <summary>
    /// Detects the musical key using the specified algorithm.
    /// </summary>
    public KeyDetectionResult DetectKey(double[] samples, int sampleRate, KeyDetectionAlgorithm algorithm = KeyDetectionAlgorithm.EdmOptimized)
    {
        if (algorithm == KeyDetectionAlgorithm.KrumhanslSchmuckler)
        {
            // Use ensemble for Krumhansl option since it's the default and often not great alone
            return DetectKeyEnsemble(samples, sampleRate);
        }
        
        return DetectKeyWithProfile(samples, sampleRate, algorithm);
    }

    /// <summary>
    /// Detects key using a specific algorithm's profiles.
    /// </summary>
    public KeyDetectionResult DetectKeyWithProfile(double[] samples, int sampleRate, KeyDetectionAlgorithm algorithm)
    {
        ChromaProfile chroma = _chromaService.ExtractChromaProfile(samples, sampleRate);
        var (majorProfile, minorProfile) = KeyProfiles.GetProfiles(algorithm);

        var correlations = ComputeAllCorrelations(chroma, majorProfile, minorProfile);
        correlations = correlations.OrderByDescending(x => x.Correlation).ToList();

        var best = correlations[0];
        double confidence = CalculateConfidence(correlations);
        string camelot = KeyProfiles.GetCamelotKey(best.Key, best.Mode);

        return new KeyDetectionResult
        {
            Key = best.Key,
            Mode = best.Mode,
            Correlation = best.Correlation,
            Confidence = confidence,
            CamelotKey = camelot,
            AlgorithmUsed = algorithm.ToString(),
            Alternatives = correlations.Skip(1).Take(3).ToList()
        };
    }

    /// <summary>
    /// Detects key using ensemble voting across all algorithms.
    /// Each algorithm votes for a key, and the key with most votes wins.
    /// Ties are broken by average correlation strength.
    /// </summary>
    public KeyDetectionResult DetectKeyEnsemble(double[] samples, int sampleRate)
    {
        ChromaProfile chroma = _chromaService.ExtractChromaProfile(samples, sampleRate);
        
        var algorithms = new[]
        {
            KeyDetectionAlgorithm.Temperley,
            KeyDetectionAlgorithm.AlbrechtShanahan,
            KeyDetectionAlgorithm.BellmanBudge,
            KeyDetectionAlgorithm.EdmOptimized,
            KeyDetectionAlgorithm.HarmonicTemplate,
            KeyDetectionAlgorithm.SimplePitch
        };

        // Collect results from each algorithm
        var allResults = new Dictionary<string, (string Key, string Mode)>();
        var votes = new Dictionary<string, (int Count, double TotalCorr)>();

        foreach (var algo in algorithms)
        {
            var (majorProfile, minorProfile) = KeyProfiles.GetProfiles(algo);
            var correlations = ComputeAllCorrelations(chroma, majorProfile, minorProfile);
            correlations = correlations.OrderByDescending(x => x.Correlation).ToList();
            
            var best = correlations[0];
            string keySignature = $"{best.Key} {best.Mode}";
            
            allResults[algo.ToString()] = (best.Key, best.Mode);
            
            if (votes.ContainsKey(keySignature))
            {
                var current = votes[keySignature];
                votes[keySignature] = (current.Count + 1, current.TotalCorr + best.Correlation);
            }
            else
            {
                votes[keySignature] = (1, best.Correlation);
            }
        }

        // Find winner (most votes, then highest average correlation)
        var winner = votes
            .OrderByDescending(v => v.Value.Count)
            .ThenByDescending(v => v.Value.TotalCorr / v.Value.Count)
            .First();

        var parts = winner.Key.Split(' ');
        string winningKey = parts[0];
        string winningMode = parts[1];
        
        // Calculate ensemble confidence based on vote agreement
        double voteAgreement = (double)winner.Value.Count / algorithms.Length;
        double avgCorrelation = winner.Value.TotalCorr / winner.Value.Count;
        double confidence = (voteAgreement * 0.7) + (Math.Min(1.0, avgCorrelation) * 0.3);

        string camelot = KeyProfiles.GetCamelotKey(winningKey, winningMode);

        // Get alternatives from non-winning votes
        var alternatives = votes
            .Where(v => v.Key != winner.Key)
            .OrderByDescending(v => v.Value.Count)
            .ThenByDescending(v => v.Value.TotalCorr)
            .Take(3)
            .Select(v =>
            {
                var p = v.Key.Split(' ');
                return (p[0], p[1], v.Value.TotalCorr / v.Value.Count);
            })
            .ToList();

        return new KeyDetectionResult
        {
            Key = winningKey,
            Mode = winningMode,
            Correlation = avgCorrelation,
            Confidence = confidence,
            CamelotKey = camelot,
            AlgorithmUsed = $"Ensemble ({winner.Value.Count}/{algorithms.Length} agree)",
            Alternatives = alternatives,
            AlgorithmResults = allResults
        };
    }

    /// <summary>
    /// Runs all algorithms and returns individual results for comparison.
    /// Useful for debugging or when user wants to see all algorithm outputs.
    /// </summary>
    public Dictionary<KeyDetectionAlgorithm, KeyDetectionResult> DetectKeyAllAlgorithms(double[] samples, int sampleRate)
    {
        var results = new Dictionary<KeyDetectionAlgorithm, KeyDetectionResult>();
        
        foreach (KeyDetectionAlgorithm algo in Enum.GetValues<KeyDetectionAlgorithm>())
        {
            if (algo == KeyDetectionAlgorithm.KrumhanslSchmuckler)
            {
                // Skip Krumhansl in individual tests since we're using it as ensemble trigger
                continue;
            }
            
            results[algo] = DetectKeyWithProfile(samples, sampleRate, algo);
        }
        
        return results;
    }

    /// <summary>
    /// Computes correlations for all 24 keys using given profiles.
    /// </summary>
    private List<(string Key, string Mode, double Correlation)> ComputeAllCorrelations(
        ChromaProfile chroma, double[] majorProfile, double[] minorProfile)
    {
        var correlations = new List<(string Key, string Mode, double Correlation)>();

        for (int tonic = 0; tonic < 12; tonic++)
        {
            string keyName = ChromaProfile.PitchClassNames[tonic];

            double majorCorr = ComputeCorrelation(chroma, majorProfile, tonic);
            correlations.Add((keyName, "Major", majorCorr));

            double minorCorr = ComputeCorrelation(chroma, minorProfile, tonic);
            correlations.Add((keyName, "Minor", minorCorr));
        }

        return correlations;
    }

    /// <summary>
    /// Computes Pearson correlation between the audio's chroma and a reference key profile.
    /// </summary>
    private double ComputeCorrelation(ChromaProfile chroma, double[] referenceProfile, int rotation)
    {
        double[] chromaValues = chroma.PitchClassEnergies;
        
        // Rotate reference profile to align with target tonic
        double[] rotatedRef = new double[12];
        for (int i = 0; i < 12; i++)
        {
            rotatedRef[(i + rotation) % 12] = referenceProfile[i];
        }

        // Calculate means
        double chromaMean = chromaValues.Average();
        double refMean = rotatedRef.Average();

        // Calculate correlation components
        double numerator = 0;
        double denomChroma = 0;
        double denomRef = 0;

        for (int i = 0; i < 12; i++)
        {
            double chromaDiff = chromaValues[i] - chromaMean;
            double refDiff = rotatedRef[i] - refMean;

            numerator += chromaDiff * refDiff;
            denomChroma += chromaDiff * chromaDiff;
            denomRef += refDiff * refDiff;
        }

        double denominator = Math.Sqrt(denomChroma * denomRef);
        
        if (denominator == 0) return 0;
        
        return numerator / denominator;
    }

    /// <summary>
    /// Calculates confidence based on the distribution of correlations.
    /// </summary>
    private double CalculateConfidence(List<(string Key, string Mode, double Correlation)> correlations)
    {
        if (correlations.Count < 2) return 1.0;

        double best = correlations[0].Correlation;
        double secondBest = correlations[1].Correlation;
        
        // Handle edge cases
        if (best <= 0) return 0.0;
        if (secondBest <= 0) secondBest = 0.001;

        // Method 1: Gap between best and second best (normalized)
        double gap = best - secondBest;
        double gapConfidence = Math.Min(1.0, gap * 3.0); // Scale gap to 0-1

        // Method 2: Absolute correlation strength
        // Good correlations are typically 0.4-0.9
        double absoluteConfidence = Math.Max(0, Math.Min(1, (best + 1) / 2.0)); // Map -1..1 to 0..1

        // Method 3: Ratio of best to average of top 5
        double topAvg = correlations.Take(5).Average(c => c.Correlation);
        double ratioConfidence = topAvg > 0 ? Math.Min(1.0, (best / topAvg - 1) * 2 + 0.5) : 0.5;

        // Combine methods with weights
        double confidence = (gapConfidence * 0.4) + (absoluteConfidence * 0.35) + (ratioConfidence * 0.25);
        
        return Math.Max(0.05, Math.Min(0.99, confidence)); // Clamp to 5%-99%
    }
}
