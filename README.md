# Audio Key Detector

A modern WPF application for detecting musical keys in audio files using advanced signal processing. Features batch processing, drag-and-drop support, and a beautiful dark-themed UI.

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4)
![WPF](https://img.shields.io/badge/WPF-Windows-blue)
![License](https://img.shields.io/badge/License-MIT-green)

## Features

- 🎵 **Advanced HPCP Algorithm** - Harmonic Pitch Class Profile for better accuracy
- 📁 **Batch Processing** - Analyze hundreds of files at once
- 🎯 **Drag & Drop** - Simply drop files or folders onto the window
- 🎨 **Modern UI** - Material Design dark theme
- 🎹 **Camelot Wheel** - Shows DJ-friendly key notation
- 📊 **Confidence Scores** - Know how reliable each detection is
- 💾 **CSV Export** - Export results for use in other applications
- 🪟 **Pure Windows/.NET** - No Python or external dependencies required

## Supported Formats

- WAV, MP3, FLAC, OGG, AIFF, M4A, WMA

---

## 🚀 Quick Start

```bash
cd AudioKeyDetector
dotnet restore
dotnet run --project AudioKeyDetector
```

That's it! No Python, no external tools - just .NET 8.

---

## Algorithm Comparison

| Algorithm | Method | Best For |
|-----------|--------|----------|
| **HPCP Ensemble (Best)** | Spectral peaks + 4 profile voting | All genres |
| **HPCP EDM** | HPCP with EDM-optimized profiles | Electronic/Dance |
| Temperley | Chroma correlation | Pop/Rock |
| Albrecht-Shanahan | Bach chorale profiles | Classical |
| Bellman-Budge | Statistical profiles | Traditional Western |
| Harmonic Template | Harmonic series based | Clear harmonic content |
| Simple Pitch | Binary scale matching | Strongly diatonic |

---

## Why HPCP is Better Than Basic Chroma

The **HPCP (Harmonic Pitch Class Profile)** algorithm is significantly more accurate than simple chroma-based methods:

### Basic Chroma Problems:
- Uses raw FFT bin magnitudes → noisy
- Percussion bleeds into pitch detection
- Octave errors are common
- Single profile matching → genre-dependent

### HPCP Improvements:
1. **Spectral Peak Detection** - Only considers actual pitched content, ignoring noise
2. **Parabolic Interpolation** - Sub-bin frequency accuracy
3. **Harmonic Weighting** - Reduces octave errors by considering sub-harmonics
4. **Multi-Profile Ensemble** - Votes across 4 different key profiles:
   - Temperley (pop/rock)
   - Krumhansl (cognitive/general)
   - EDM (electronic)
   - Sha'ath (electronic)

### The Math Behind HPCP:

```
Audio → FFT (8192 samples) → Peak Detection → Frequency → Pitch Class → Profile Correlation → Vote
```

1. **Peak Detection**: Find local maxima in spectrum above threshold
2. **Parabolic Interpolation**: `p = 0.5 * (α - γ) / (α - 2β + γ)` for sub-bin accuracy
3. **Frequency to Pitch Class**: `PC = (12 * log₂(f/440) + 69 + 3) mod 12`
4. **Harmonic Weighting**: Sub-harmonics contribute with decay factor 0.6^n
5. **Correlation**: Pearson correlation against each rotated key profile
6. **Ensemble**: Majority vote across all profiles, ties broken by correlation strength

### Step 1: Audio Loading & Preprocessing

Before analysis, audio is converted to a standard format:

1. **Decode** the audio file (MP3, FLAC, etc.) to raw PCM samples
2. **Convert to Mono** by averaging stereo channels (key detection doesn't need stereo)
3. **Resample to 44.1kHz** for consistent frequency resolution
4. **Normalize** amplitude to prevent issues with quiet/loud files

```csharp
// Stereo to Mono: Average left and right channels
monoSample[i] = (leftChannel[i] + rightChannel[i]) / 2.0f;
```

### Step 2: Fast Fourier Transform (FFT)

The FFT converts audio from the **time domain** (amplitude over time) to the **frequency domain** (energy at each frequency).

**Why FFT?**
- Raw audio is just amplitude values: `[0.1, 0.3, -0.2, 0.4, ...]`
- To detect notes, we need to know which *frequencies* are present
- FFT reveals the frequency content: "lots of energy at 440 Hz (A4), some at 880 Hz (A5)"

**How it works:**
```
Input:  4096 audio samples (≈93ms at 44.1kHz)
Output: 2048 frequency bins

Frequency resolution = Sample Rate / Window Size
                     = 44100 / 4096 
                     = 10.77 Hz per bin
```

**Windowing:**
The FFT assumes the input signal repeats forever. Sudden starts/stops cause "spectral leakage" (false frequencies). We apply a **Hann window** to smoothly taper the edges:

```csharp
// Hann window: smooth taper from 0 to 1 and back
window[i] = 0.5 * (1.0 - cos(2π * i / (N - 1)))
windowedSample[i] = sample[i] * window[i]
```

### Step 3: Chroma Feature Extraction

**Chroma** (also called "pitch class profile") collapses all octaves into 12 bins representing the musical notes C, C#, D, D#, E, F, F#, G, G#, A, A#, B.

**Why collapse octaves?**
- A C note at 262 Hz (C4) and 524 Hz (C5) are both "C"
- For key detection, we care about *which notes*, not *which octave*
- Reduces complexity from thousands of frequency bins to just 12

**Mapping frequencies to pitch classes:**
```
Pitch Class = round(12 × log₂(frequency / C0)) mod 12

Where C0 = 16.352 Hz (lowest C in MIDI)

Example:
- 440 Hz (A4) → 12 × log₂(440/16.352) mod 12 = 9 (A)
- 880 Hz (A5) → 12 × log₂(880/16.352) mod 12 = 9 (A) ← same!
```

**The process:**
1. Take the magnitude spectrum from FFT
2. For each frequency bin, calculate its pitch class (0-11)
3. Sum the energy of all bins belonging to each pitch class
4. Result: 12 values showing energy distribution

```csharp
for each frequencyBin in spectrum:
    frequency = bin * sampleRate / fftSize
    pitchClass = frequencyToPitchClass(frequency)  // 0-11
    chroma[pitchClass] += spectrum[bin]²           // sum energy
```

### Step 4: Key Detection with Krumhansl-Schmuckler

This is the core algorithm. It compares the audio's chroma profile against "ideal" profiles for each of the 24 possible keys.

**The Theory (Krumhansl's Research):**
Carol Krumhansl conducted psychology experiments where listeners rated how well each note "fit" with a given key. This created characteristic profiles:

```
C Major Profile:    [6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88]
                      C     C#    D     D#    E     F     F#    G     G#    A     A#    B

High values at C (tonic), E (mediant), G (dominant) - the C major triad!
Low values at non-scale tones (C#, D#, F#, G#, A#)
```

**The Algorithm:**

1. For each of the 24 keys (12 major + 12 minor):
   - Rotate the reference profile to align with that key's tonic
   - Calculate **Pearson correlation** between audio chroma and reference

2. The key with highest correlation wins

**Pearson Correlation:**
```
r = Σ[(xᵢ - x̄)(yᵢ - ȳ)] / √[Σ(xᵢ - x̄)² × Σ(yᵢ - ȳ)²]

Where:
- xᵢ = audio's chroma energy at pitch class i
- yᵢ = reference profile value at pitch class i
- x̄, ȳ = means

r ranges from -1 to +1
+1 = perfect match
0  = no correlation
-1 = inverse correlation
```

**Example:**
```
Audio Chroma (normalized):  [0.20, 0.02, 0.08, 0.02, 0.15, 0.10, 0.02, 0.18, 0.02, 0.10, 0.02, 0.09]
                              C                       E                   G
                              ↑                       ↑                   ↑
                           High energy at C, E, G = C Major triad!

Correlation with C Major profile: 0.85 (high!)
Correlation with A Minor profile: 0.42 (lower)
Correlation with F# Major profile: 0.15 (low)

Result: C Major detected with high confidence
```

### Step 5: Confidence Calculation

Confidence tells you how reliable the detection is:

```
High Confidence: One key scores much higher than others (clear tonality)
Low Confidence: Multiple keys score similarly (ambiguous, possibly atonal)
```

We calculate confidence based on:
1. **Separation** - How much better is the best match vs. second-best?
2. **Absolute strength** - How high is the correlation overall?

```csharp
separationConfidence = (bestCorrelation / secondBestCorrelation - 1) × 2
absoluteConfidence = (bestCorrelation - 0.2) / 0.6
finalConfidence = 0.6 × separationConfidence + 0.4 × absoluteConfidence
```

### Camelot Wheel

The Camelot Wheel is a DJ tool that shows which keys mix well together. Keys that are adjacent on the wheel (same number, or ±1) will sound harmonically compatible.

```
Major keys get "B" suffix: C Major = 8B
Minor keys get "A" suffix: A Minor = 8A

Moving around the wheel follows the Circle of Fifths:
8B (C) → 9B (G) → 10B (D) → 11B (A) → 12B (E) → 1B (B) → ...
```

---

## Setup & Build Instructions

### Prerequisites

- **Windows 10/11** (WPF requires Windows)
- **Visual Studio 2022** (version 17.8 or later recommended)
- **.NET 8.0 SDK**

### Option 1: Build with Visual Studio

1. **Clone or download** the project folder

2. **Open the solution** in Visual Studio:
   ```
   AudioKeyDetector.sln
   ```

3. **Restore NuGet packages** (should happen automatically, or right-click solution → "Restore NuGet Packages")

4. **Build** (Ctrl+Shift+B or Build → Build Solution)

5. **Run** (F5 or Debug → Start Debugging)

### Option 2: Build with .NET CLI

```bash
# Navigate to project folder
cd AudioKeyDetector

# Restore packages
dotnet restore

# Build
dotnet build

# Run
dotnet run --project AudioKeyDetector
```

### Option 3: Create Standalone Executable

```bash
# Create self-contained executable (no .NET runtime required)
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

# Output will be in:
# AudioKeyDetector/bin/Release/net8.0-windows/win-x64/publish/
```

---

## Project Structure

```
AudioKeyDetector/
├── AudioKeyDetector.sln           # Visual Studio solution
└── AudioKeyDetector/
    ├── AudioKeyDetector.csproj    # Project file with dependencies
    ├── App.xaml                   # Application resources & theme
    ├── App.xaml.cs
    │
    ├── Models/
    │   ├── AudioFile.cs           # Audio file data model
    │   ├── ChromaProfile.cs       # Pitch class energy container
    │   └── KeyProfiles.cs         # Krumhansl reference profiles
    │
    ├── Services/
    │   ├── AudioLoaderService.cs  # Multi-format audio loading
    │   ├── FftService.cs          # Fast Fourier Transform
    │   ├── ChromaService.cs       # Chroma feature extraction
    │   └── KeyDetectionService.cs # Krumhansl-Schmuckler algorithm
    │
    ├── ViewModels/
    │   └── MainViewModel.cs       # UI logic and commands
    │
    ├── Views/
    │   ├── MainWindow.xaml        # Main UI layout
    │   └── MainWindow.xaml.cs     # Drag-drop handlers
    │
    └── Converters/
        └── Converters.cs          # XAML value converters
```

---

## Dependencies (NuGet Packages)

| Package | Version | Purpose |
|---------|---------|---------|
| MaterialDesignThemes | 5.1.0 | Modern UI components |
| MaterialDesignColors | 3.1.0 | Color schemes |
| NAudio | 2.2.1 | Core audio processing |
| NAudio.Vorbis | 1.5.0 | OGG/Vorbis support |
| NAudio.Flac | 1.1.0 | FLAC support |
| MathNet.Numerics | 5.0.0 | FFT implementation |
| CommunityToolkit.Mvvm | 8.2.2 | MVVM framework |

---

## Usage Tips

### Best Results

- **Longer samples** (30+ seconds) give more accurate results
- **Instrumental sections** work better than vocals-only
- **Clear harmonic content** (chords, bass) improves accuracy
- **Single-key songs** are easier than modulating pieces

### Understanding Confidence

| Confidence | Meaning |
|------------|---------|
| 80-100% | Very confident, clear key |
| 60-80% | Good detection, possibly some ambiguity |
| 40-60% | Moderate confidence, song may modulate or be modal |
| <40% | Low confidence, possibly atonal or very ambiguous |

### Limitations

- **Modal music** (Dorian, Mixolydian, etc.) may be detected as relative major/minor
- **Modulating songs** will show the dominant key, not all keys
- **Atonal/chromatic music** will have low confidence
- **Very short samples** (<10 seconds) may be unreliable

---

## License

MIT License - feel free to use, modify, and distribute.

---

## References

- Krumhansl, C. L. (1990). *Cognitive Foundations of Musical Pitch*
- Temperley, D. (1999). "What's Key for Key? The Krumhansl-Schmuckler Key-Finding Algorithm Reconsidered"
- Müller, M. (2015). *Fundamentals of Music Processing* - Chapter on Chroma Features
