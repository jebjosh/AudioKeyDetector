using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using AudioKeyDetector.Models;
using AudioKeyDetector.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AudioKeyDetector.ViewModels;

/// <summary>
/// Main ViewModel for the Audio Key Detector application.
/// Handles file management, batch processing, and UI state.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly AudioLoaderService _audioLoader;
    private readonly KeyDetectionService _keyDetector;
    private readonly HpcpKeyDetectionService _hpcpKeyDetector;
    private CancellationTokenSource? _cancellationTokenSource;

    #region Observable Properties

    /// <summary>
    /// Collection of audio files loaded for analysis.
    /// </summary>
    [ObservableProperty]
    private ObservableCollection<AudioFile> _audioFiles = new();

    /// <summary>
    /// Currently selected audio file in the list.
    /// </summary>
    [ObservableProperty]
    private AudioFile? _selectedFile;

    /// <summary>
    /// Whether batch processing is currently running.
    /// </summary>
    [ObservableProperty]
    private bool _isProcessing;

    /// <summary>
    /// Progress of batch processing (0-100).
    /// </summary>
    [ObservableProperty]
    private int _progress;

    /// <summary>
    /// Status message shown in the UI.
    /// </summary>
    [ObservableProperty]
    private string _statusMessage = "Drop audio files here or click Browse";

    /// <summary>
    /// Number of files processed.
    /// </summary>
    [ObservableProperty]
    private int _processedCount;

    /// <summary>
    /// Total number of files to process.
    /// </summary>
    [ObservableProperty]
    private int _totalCount;

    /// <summary>
    /// Whether the drop zone should be highlighted (during drag).
    /// </summary>
    [ObservableProperty]
    private bool _isDragOver;

    /// <summary>
    /// Currently selected algorithm.
    /// </summary>
    [ObservableProperty]
    private KeyDetectionAlgorithm _selectedAlgorithm = KeyDetectionAlgorithm.EdmOptimized;

    /// <summary>
    /// Available algorithms for selection.
    /// </summary>
    public ObservableCollection<AlgorithmOption> AvailableAlgorithms { get; } = new()
    {
        new AlgorithmOption(KeyDetectionAlgorithm.EdmOptimized, "HPCP Ensemble (Best)", "Spectral peaks + multi-profile voting"),
        new AlgorithmOption(KeyDetectionAlgorithm.KrumhanslSchmuckler, "HPCP EDM", "Optimized for electronic music"),
        new AlgorithmOption(KeyDetectionAlgorithm.Temperley, "Temperley", "Good for pop/rock music"),
        new AlgorithmOption(KeyDetectionAlgorithm.AlbrechtShanahan, "Albrecht-Shanahan", "Best for classical music"),
        new AlgorithmOption(KeyDetectionAlgorithm.BellmanBudge, "Bellman-Budge", "Traditional Western music"),
        new AlgorithmOption(KeyDetectionAlgorithm.HarmonicTemplate, "Harmonic Template", "Clear harmonic content"),
        new AlgorithmOption(KeyDetectionAlgorithm.SimplePitch, "Simple Pitch", "Strongly diatonic music"),
    };

    #endregion

    public MainViewModel()
    {
        _audioLoader = new AudioLoaderService();
        _keyDetector = new KeyDetectionService();
        _hpcpKeyDetector = new HpcpKeyDetectionService();
    }

    #region Commands

    /// <summary>
    /// Opens file browser to select audio files.
    /// </summary>
    [RelayCommand]
    private void BrowseFiles()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Multiselect = true,
            Filter = BuildFileFilter(),
            Title = "Select Audio Files"
        };

        if (dialog.ShowDialog() == true)
        {
            AddFiles(dialog.FileNames);
        }
    }

    /// <summary>
    /// Opens folder browser to add all audio files from a directory.
    /// </summary>
    [RelayCommand]
    private void BrowseFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Select Folder with Audio Files"
        };

        if (dialog.ShowDialog() == true)
        {
            var files = Directory.GetFiles(dialog.FolderName)
                .Where(f => AudioLoaderService.IsSupportedFormat(f))
                .ToArray();
            
            AddFiles(files);
        }
    }

    /// <summary>
    /// Starts analyzing all pending files.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanAnalyze))]
    private async Task AnalyzeAllAsync()
    {
        var pendingFiles = AudioFiles.Where(f => f.Status == AnalysisStatus.Pending).ToList();
        
        if (!pendingFiles.Any())
        {
            StatusMessage = "No pending files to analyze";
            return;
        }

        IsProcessing = true;
        _cancellationTokenSource = new CancellationTokenSource();
        
        TotalCount = pendingFiles.Count;
        ProcessedCount = 0;
        Progress = 0;

        try
        {
            foreach (var file in pendingFiles)
            {
                if (_cancellationTokenSource.Token.IsCancellationRequested)
                    break;

                await AnalyzeFileAsync(file);
                
                ProcessedCount++;
                Progress = (int)((double)ProcessedCount / TotalCount * 100);
                StatusMessage = $"Analyzed {ProcessedCount} of {TotalCount} files using {SelectedAlgorithm}";
            }

            StatusMessage = _cancellationTokenSource.Token.IsCancellationRequested 
                ? "Analysis cancelled" 
                : $"Completed! Analyzed {ProcessedCount} files";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsProcessing = false;
            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = null;
        }
    }

    private bool CanAnalyze() => AudioFiles.Any(f => f.Status == AnalysisStatus.Pending) && !IsProcessing;

    /// <summary>
    /// Cancels ongoing batch processing.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void CancelAnalysis()
    {
        _cancellationTokenSource?.Cancel();
        StatusMessage = "Cancelling...";
    }

    private bool CanCancel() => IsProcessing;

    /// <summary>
    /// Removes selected file from the list.
    /// </summary>
    [RelayCommand]
    private void RemoveSelected()
    {
        if (SelectedFile != null)
        {
            AudioFiles.Remove(SelectedFile);
            SelectedFile = null;
            UpdateStatus();
        }
    }

    /// <summary>
    /// Clears all files from the list.
    /// </summary>
    [RelayCommand]
    private void ClearAll()
    {
        AudioFiles.Clear();
        StatusMessage = "Drop audio files here or click Browse";
        Progress = 0;
        ProcessedCount = 0;
        TotalCount = 0;
    }

    /// <summary>
    /// Re-analyzes the selected file.
    /// </summary>
    [RelayCommand]
    private async Task ReanalyzeSelectedAsync()
    {
        if (SelectedFile != null)
        {
            SelectedFile.Status = AnalysisStatus.Pending;
            SelectedFile.DetectedKey = "Analyzing...";
            SelectedFile.Confidence = 0;
            await AnalyzeFileAsync(SelectedFile);
        }
    }

    /// <summary>
    /// Re-analyzes all completed files with current algorithm.
    /// </summary>
    [RelayCommand]
    private async Task ReanalyzeAllAsync()
    {
        foreach (var file in AudioFiles)
        {
            file.Status = AnalysisStatus.Pending;
            file.DetectedKey = "Pending...";
            file.Confidence = 0;
        }
        
        await AnalyzeAllAsync();
    }

    /// <summary>
    /// Exports results to CSV file.
    /// </summary>
    [RelayCommand]
    private void ExportToCsv()
    {
        var completedFiles = AudioFiles.Where(f => f.Status == AnalysisStatus.Completed).ToList();
        
        if (!completedFiles.Any())
        {
            MessageBox.Show("No completed analyses to export.", "Export", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "CSV Files (*.csv)|*.csv",
            FileName = $"KeyAnalysis_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                using var writer = new StreamWriter(dialog.FileName);
                writer.WriteLine("File Name,Path,Key,Mode,Camelot,Confidence,Duration,Algorithm");
                
                foreach (var file in completedFiles)
                {
                    writer.WriteLine($"\"{file.FileName}\",\"{file.FilePath}\",{file.DetectedKey},{file.Mode},{file.CamelotKey},{file.ConfidencePercent},{file.Duration},{file.AlgorithmUsed}");
                }
                
                StatusMessage = $"Exported {completedFiles.Count} results to CSV";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error exporting: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    #endregion

    #region Drag and Drop

    /// <summary>
    /// Handles files dropped onto the application.
    /// </summary>
    public void HandleDrop(string[] files)
    {
        var validFiles = new List<string>();

        foreach (var path in files)
        {
            if (Directory.Exists(path))
            {
                // Add all audio files from directory
                validFiles.AddRange(
                    Directory.GetFiles(path, "*.*", SearchOption.AllDirectories)
                        .Where(f => AudioLoaderService.IsSupportedFormat(f))
                );
            }
            else if (File.Exists(path) && AudioLoaderService.IsSupportedFormat(path))
            {
                validFiles.Add(path);
            }
        }

        AddFiles(validFiles.ToArray());
    }

    #endregion

    #region Private Methods

    /// <summary>
    /// Adds files to the analysis queue.
    /// </summary>
    private void AddFiles(string[] filePaths)
    {
        int added = 0;
        
        foreach (var path in filePaths)
        {
            // Skip if already in list
            if (AudioFiles.Any(f => f.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase)))
                continue;

            var audioFile = new AudioFile
            {
                FileName = Path.GetFileName(path),
                FilePath = path,
                Status = AnalysisStatus.Pending
            };

            AudioFiles.Add(audioFile);
            added++;
        }

        if (added > 0)
        {
            StatusMessage = $"Added {added} file(s). Select algorithm and click 'Analyze All'.";
        }

        AnalyzeAllCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Analyzes a single audio file using the selected algorithm.
    /// </summary>
    private async Task AnalyzeFileAsync(AudioFile file)
    {
        try
        {
            file.Status = AnalysisStatus.Analyzing;

            // Load audio
            var loadResult = await _audioLoader.LoadAudioAsync(file.FilePath);
            
            if (!loadResult.Success)
            {
                file.Status = AnalysisStatus.Error;
                file.ErrorMessage = loadResult.ErrorMessage;
                file.DetectedKey = "Error";
                return;
            }

            file.Duration = AudioLoaderService.FormatDuration(loadResult.Duration);

            KeyDetectionService.KeyDetectionResult keyResult;

            // Use HPCP for the "best" algorithms, fallback to basic for others
            if (SelectedAlgorithm == KeyDetectionAlgorithm.EdmOptimized || 
                SelectedAlgorithm == KeyDetectionAlgorithm.KrumhanslSchmuckler)
            {
                // Use advanced HPCP-based detection
                keyResult = _hpcpKeyDetector.DetectKey(loadResult.Samples, loadResult.SampleRate);
            }
            else
            {
                // Use basic correlation-based detection
                keyResult = _keyDetector.DetectKey(loadResult.Samples, loadResult.SampleRate, SelectedAlgorithm);
            }

            file.DetectedKey = keyResult.Key;
            file.Mode = keyResult.Mode;
            file.Confidence = keyResult.Confidence;
            file.CamelotKey = keyResult.CamelotKey;
            file.AlgorithmUsed = keyResult.AlgorithmUsed;
            file.Status = AnalysisStatus.Completed;
        }
        catch (Exception ex)
        {
            file.Status = AnalysisStatus.Error;
            file.ErrorMessage = ex.Message;
            file.DetectedKey = "Error";
        }
    }

    /// <summary>
    /// Updates the status message based on current state.
    /// </summary>
    private void UpdateStatus()
    {
        int pending = AudioFiles.Count(f => f.Status == AnalysisStatus.Pending);
        int completed = AudioFiles.Count(f => f.Status == AnalysisStatus.Completed);
        int errors = AudioFiles.Count(f => f.Status == AnalysisStatus.Error);

        if (AudioFiles.Count == 0)
        {
            StatusMessage = "Drop audio files here or click Browse";
        }
        else
        {
            StatusMessage = $"{AudioFiles.Count} files ({completed} analyzed, {pending} pending, {errors} errors)";
        }
    }

    /// <summary>
    /// Builds the file filter string for open dialogs.
    /// </summary>
    private static string BuildFileFilter()
    {
        var extensions = AudioLoaderService.SupportedExtensions
            .Select(ext => $"*{ext}")
            .ToArray();
        
        return $"Audio Files ({string.Join(", ", extensions)})|{string.Join(";", extensions)}|All Files (*.*)|*.*";
    }

    #endregion
}

/// <summary>
/// Represents an algorithm option for the dropdown.
/// </summary>
public class AlgorithmOption
{
    public KeyDetectionAlgorithm Algorithm { get; }
    public string Name { get; }
    public string Description { get; }
    public string DisplayName => $"{Name}";

    public AlgorithmOption(KeyDetectionAlgorithm algorithm, string name, string description)
    {
        Algorithm = algorithm;
        Name = name;
        Description = description;
    }
}
