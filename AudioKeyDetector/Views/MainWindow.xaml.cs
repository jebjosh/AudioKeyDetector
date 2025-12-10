using System.Windows;
using AudioKeyDetector.ViewModels;

namespace AudioKeyDetector.Views;

/// <summary>
/// Main window for the Audio Key Detector application.
/// Handles drag-and-drop operations and binds to MainViewModel.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
    }

    /// <summary>
    /// Handles files dropped onto the window.
    /// </summary>
    private void Window_Drop(object sender, DragEventArgs e)
    {
        _viewModel.IsDragOver = false;

        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            string[]? files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0)
            {
                _viewModel.HandleDrop(files);
            }
        }
    }

    /// <summary>
    /// Highlights drop zone when dragging files over.
    /// </summary>
    private void Window_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            _viewModel.IsDragOver = true;
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    /// <summary>
    /// Removes highlight when drag leaves.
    /// </summary>
    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        _viewModel.IsDragOver = false;
    }
}
