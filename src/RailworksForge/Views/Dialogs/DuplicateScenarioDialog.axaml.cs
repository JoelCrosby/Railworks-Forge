using Avalonia.Controls;
using Avalonia.Interactivity;

namespace RailworksForge.Views.Dialogs;

public partial class DuplicateScenarioDialog : Window
{
    public DuplicateScenarioDialog()
    {
        InitializeComponent();
    }

    // The suggested name is selected, so typing replaces it.
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);

        NameBox.Focus();
        NameBox.SelectAll();
    }
}
