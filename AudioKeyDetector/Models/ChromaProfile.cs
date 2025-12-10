namespace AudioKeyDetector.Models;

/// <summary>
/// Represents a chroma (pitch class) profile containing energy distribution
/// across the 12 pitch classes (C, C#, D, D#, E, F, F#, G, G#, A, A#, B).
/// 
/// This is the foundation of key detection - it shows which notes are
/// most prominent in a piece of music.
/// </summary>
public class ChromaProfile
{
    /// <summary>
    /// Energy values for each of the 12 pitch classes.
    /// Index 0 = C, 1 = C#, 2 = D, ..., 11 = B
    /// </summary>
    public double[] PitchClassEnergies { get; }

    /// <summary>
    /// Names of the 12 pitch classes using sharps
    /// </summary>
    public static readonly string[] PitchClassNames = 
    { 
        "C", "C#", "D", "D#", "E", "F", 
        "F#", "G", "G#", "A", "A#", "B" 
    };

    /// <summary>
    /// Names of the 12 pitch classes using flats (alternative notation)
    /// </summary>
    public static readonly string[] PitchClassNamesFlat = 
    { 
        "C", "Db", "D", "Eb", "E", "F", 
        "Gb", "G", "Ab", "A", "Bb", "B" 
    };

    public ChromaProfile()
    {
        PitchClassEnergies = new double[12];
    }

    public ChromaProfile(double[] energies)
    {
        if (energies.Length != 12)
            throw new ArgumentException("Chroma profile must have exactly 12 values");
        
        PitchClassEnergies = energies;
    }

    /// <summary>
    /// Normalizes the profile so all values sum to 1.0
    /// This allows comparison between profiles of different lengths/volumes.
    /// </summary>
    public void Normalize()
    {
        double sum = PitchClassEnergies.Sum();
        if (sum > 0)
        {
            for (int i = 0; i < 12; i++)
            {
                PitchClassEnergies[i] /= sum;
            }
        }
    }

    /// <summary>
    /// Gets the index of the pitch class with highest energy
    /// </summary>
    public int GetDominantPitchClass()
    {
        int maxIndex = 0;
        double maxValue = PitchClassEnergies[0];
        
        for (int i = 1; i < 12; i++)
        {
            if (PitchClassEnergies[i] > maxValue)
            {
                maxValue = PitchClassEnergies[i];
                maxIndex = i;
            }
        }
        
        return maxIndex;
    }

    /// <summary>
    /// Rotates the profile by n semitones (for key comparison)
    /// </summary>
    public ChromaProfile Rotate(int semitones)
    {
        double[] rotated = new double[12];
        for (int i = 0; i < 12; i++)
        {
            int newIndex = (i + semitones + 12) % 12;
            rotated[newIndex] = PitchClassEnergies[i];
        }
        return new ChromaProfile(rotated);
    }
}
