using System.Diagnostics;
using System.Text.Json;
using AudioKeyDetector.Models;
using System.IO;

namespace AudioKeyDetector.Services;

/// <summary>
/// Service for detecting musical keys using external tools like Essentia (Python) or LibKeyFinder.
/// 
/// === WHY USE EXTERNAL TOOLS? ===
/// 
/// The correlation-based algorithms (Krumhansl, Temperley, etc.) have fundamental limitations:
/// - They assume a single global key for the entire piece
/// - They're sensitive to non-harmonic content (percussion, noise)
/// - They don't account for harmonic context or chord progressions
/// 
/// Deep learning and advanced DSP approaches like those in Essentia provide:
/// - HPCP (Harmonic Pitch Class Profile) features that are more robust
/// - Multiple key profiles optimized for different genres
/// - Better handling of non-harmonic content
/// - State-of-the-art accuracy (typically 70-80%+ vs 50-60% for basic correlation)
/// 
/// === SUPPORTED BACKENDS ===
/// 
/// 1. ESSENTIA (Python) - Best accuracy, requires Python + essentia package
/// 2. LIBKEYFINDER - Good accuracy, can be compiled as native DLL
/// 3. BUILT-IN - Fallback correlation-based methods
/// </summary>
public class ExternalKeyDetectionService
{
    private readonly string _pythonPath;
    private readonly string _scriptPath;
    private readonly KeyDetectionService _fallbackService;
    private readonly ChromaService _chromaService;
    
    public enum Backend
    {
        Essentia,       // Python + Essentia library (best accuracy)
        EssentiaEdma,   // Essentia with EDM-optimized profiles
        BuiltIn         // Fallback to built-in correlation methods
    }

    public ExternalKeyDetectionService()
    {
        // Try to find Python
        _pythonPath = FindPython();
        
        // Script path (relative to executable)
        _scriptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scripts", "detect_key.py");
        
        _fallbackService = new KeyDetectionService();
        _chromaService = new ChromaService();
    }

    /// <summary>
    /// Checks if Essentia is available.
    /// </summary>
    public async Task<bool> IsEssentiaAvailableAsync()
    {
        if (string.IsNullOrEmpty(_pythonPath))
            return false;
            
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = _pythonPath,
                Arguments = "-c \"import essentia; print('ok')\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            
            using var process = Process.Start(psi);
            if (process == null) return false;
            
            string output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            
            return output.Trim() == "ok";
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Detects key using Essentia (Python).
    /// </summary>
    public async Task<KeyDetectionService.KeyDetectionResult> DetectKeyEssentiaAsync(
        string audioPath, 
        string algorithm = "ensemble",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(_pythonPath))
        {
            return new KeyDetectionService.KeyDetectionResult
            {
                Key = "?",
                Mode = "Unknown",
                Confidence = 0,
                AlgorithmUsed = "Error: Python not found"
            };
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = _pythonPath,
                Arguments = $"\"{_scriptPath}\" \"{audioPath}\" {algorithm}",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null)
            {
                throw new Exception("Failed to start Python process");
            }

            string output = await process.StandardOutput.ReadToEndAsync();
            string error = await process.StandardError.ReadToEndAsync();
            
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output))
            {
                throw new Exception($"Python script failed: {error}");
            }

            // Parse JSON output
            var json = JsonDocument.Parse(output);
            var root = json.RootElement;

            if (root.TryGetProperty("error", out var errorProp))
            {
                throw new Exception(errorProp.GetString());
            }

            string key = root.GetProperty("key").GetString() ?? "?";
            string scale = root.GetProperty("scale").GetString() ?? "unknown";
            double strength = root.GetProperty("strength").GetDouble();
            string algo = root.GetProperty("algorithm").GetString() ?? "essentia";

            // Convert scale to Mode
            string mode = scale.ToLower() switch
            {
                "major" => "Major",
                "minor" => "Minor",
                _ => scale
            };

            return new KeyDetectionService.KeyDetectionResult
            {
                Key = key,
                Mode = mode,
                Confidence = Math.Min(1.0, strength), // Essentia strength can exceed 1
                Correlation = strength,
                CamelotKey = KeyProfiles.GetCamelotKey(key, mode),
                AlgorithmUsed = algo
            };
        }
        catch (Exception ex)
        {
            return new KeyDetectionService.KeyDetectionResult
            {
                Key = "?",
                Mode = "Error",
                Confidence = 0,
                AlgorithmUsed = $"Error: {ex.Message}"
            };
        }
    }

    /// <summary>
    /// Detects key using the best available method.
    /// </summary>
    public async Task<KeyDetectionService.KeyDetectionResult> DetectKeyAsync(
        string audioPath,
        double[] samples,
        int sampleRate,
        Backend preferredBackend = Backend.Essentia,
        CancellationToken cancellationToken = default)
    {
        // Try Essentia first if requested and available
        if (preferredBackend == Backend.Essentia || preferredBackend == Backend.EssentiaEdma)
        {
            bool essentiaAvailable = await IsEssentiaAvailableAsync();
            
            if (essentiaAvailable && File.Exists(_scriptPath))
            {
                string algorithm = preferredBackend == Backend.EssentiaEdma ? "edma" : "ensemble";
                var result = await DetectKeyEssentiaAsync(audioPath, algorithm, cancellationToken);
                
                if (result.Key != "?")
                {
                    return result;
                }
            }
        }

        // Fallback to built-in methods
        return _fallbackService.DetectKeyEnsemble(samples, sampleRate);
    }

    /// <summary>
    /// Finds Python executable on the system.
    /// </summary>
    private static string FindPython()
    {
        // Common Python executable names
        string[] pythonNames = { "python3", "python", "py" };
        
        foreach (var name in pythonNames)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = name,
                    Arguments = "--version",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                if (process != null)
                {
                    process.WaitForExit(3000);
                    if (process.ExitCode == 0)
                    {
                        return name;
                    }
                }
            }
            catch
            {
                // Try next
            }
        }

        // Try common Windows paths
        string[] windowsPaths = {
            @"C:\Python312\python.exe",
            @"C:\Python311\python.exe",
            @"C:\Python310\python.exe",
            @"C:\Python39\python.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), 
                @"Programs\Python\Python312\python.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), 
                @"Programs\Python\Python311\python.exe"),
        };

        foreach (var path in windowsPaths)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        return string.Empty;
    }
}

/// <summary>
/// Result from Essentia key detection (JSON deserialization helper).
/// </summary>
public class EssentiaKeyResult
{
    public string Key { get; set; } = string.Empty;
    public string Scale { get; set; } = string.Empty;
    public double Strength { get; set; }
    public string Algorithm { get; set; } = string.Empty;
    public string? Error { get; set; }
    public Dictionary<string, string>? AllProfiles { get; set; }
}
