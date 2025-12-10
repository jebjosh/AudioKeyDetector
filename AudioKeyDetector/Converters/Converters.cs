using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using AudioKeyDetector.Models;

namespace AudioKeyDetector.Converters;

/// <summary>
/// Converts AnalysisStatus to visibility for progress indicators.
/// </summary>
public class StatusToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is AnalysisStatus status && parameter is string targetStatus)
        {
            return status.ToString() == targetStatus ? Visibility.Visible : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts mode (Major/Minor) to color for visual distinction.
/// </summary>
public class ModeToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string mode)
        {
            return mode switch
            {
                "Major" => new SolidColorBrush(Color.FromRgb(16, 185, 129)),  // Green
                "Minor" => new SolidColorBrush(Color.FromRgb(245, 158, 11)), // Amber
                _ => new SolidColorBrush(Color.FromRgb(107, 114, 128))       // Gray
            };
        }
        return new SolidColorBrush(Colors.Gray);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts confidence value (0-1) to color gradient (red -> yellow -> green).
/// </summary>
public class ConfidenceToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double confidence)
        {
            // Red (low) -> Yellow (medium) -> Green (high)
            byte r, g;
            
            if (confidence < 0.5)
            {
                // Red to Yellow
                r = 255;
                g = (byte)(confidence * 2 * 255);
            }
            else
            {
                // Yellow to Green
                r = (byte)((1 - (confidence - 0.5) * 2) * 255);
                g = 255;
            }

            return new SolidColorBrush(Color.FromRgb(r, g, 100));
        }
        return new SolidColorBrush(Colors.Gray);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts confidence to width for progress-bar style display.
/// </summary>
public class ConfidenceToWidthConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double confidence)
        {
            // Max width from parameter, default 100
            double maxWidth = 100;
            if (parameter is string strParam && double.TryParse(strParam, out double parsed))
                maxWidth = parsed;
            
            return confidence * maxWidth;
        }
        return 0.0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts AnalysisStatus to background color.
/// </summary>
public class StatusToBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is AnalysisStatus status)
        {
            return status switch
            {
                AnalysisStatus.Completed => new SolidColorBrush(Color.FromArgb(30, 16, 185, 129)),   // Green tint
                AnalysisStatus.Analyzing => new SolidColorBrush(Color.FromArgb(30, 59, 130, 246)),  // Blue tint
                AnalysisStatus.Error => new SolidColorBrush(Color.FromArgb(30, 239, 68, 68)),       // Red tint
                _ => new SolidColorBrush(Colors.Transparent)
            };
        }
        return new SolidColorBrush(Colors.Transparent);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Inverts boolean values.
/// </summary>
public class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b)
            return !b;
        return false;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b)
            return !b;
        return false;
    }
}

/// <summary>
/// Converts boolean to visibility.
/// </summary>
public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b)
        {
            bool invert = parameter?.ToString() == "Invert";
            return (b ^ invert) ? Visibility.Visible : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converts Camelot key to appropriate color (alternating hues around the wheel).
/// </summary>
public class CamelotToColorConverter : IValueConverter
{
    private static readonly Dictionary<int, Color> CamelotColors = new()
    {
        { 1, Color.FromRgb(147, 51, 234) },   // Purple
        { 2, Color.FromRgb(168, 85, 247) },   // Purple-ish
        { 3, Color.FromRgb(236, 72, 153) },   // Pink
        { 4, Color.FromRgb(244, 63, 94) },    // Rose
        { 5, Color.FromRgb(239, 68, 68) },    // Red
        { 6, Color.FromRgb(249, 115, 22) },   // Orange
        { 7, Color.FromRgb(245, 158, 11) },   // Amber
        { 8, Color.FromRgb(234, 179, 8) },    // Yellow
        { 9, Color.FromRgb(132, 204, 22) },   // Lime
        { 10, Color.FromRgb(34, 197, 94) },   // Green
        { 11, Color.FromRgb(20, 184, 166) },  // Teal
        { 12, Color.FromRgb(6, 182, 212) },   // Cyan
    };

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string camelot && !string.IsNullOrEmpty(camelot) && camelot != "?")
        {
            // Parse number from camelot (e.g., "8A" -> 8)
            if (int.TryParse(camelot.TrimEnd('A', 'B'), out int num) && CamelotColors.TryGetValue(num, out Color color))
            {
                return new SolidColorBrush(color);
            }
        }
        return new SolidColorBrush(Color.FromRgb(107, 114, 128)); // Gray default
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
