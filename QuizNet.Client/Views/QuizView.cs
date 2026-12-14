using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuizNet.Client.Views;

public class QuizView : UserControl
{
    internal MainWindow Shell { get; set; } = null!;

    protected void Back(object? sender, RoutedEventArgs args) => Shell.ReturnToMenu();
}
