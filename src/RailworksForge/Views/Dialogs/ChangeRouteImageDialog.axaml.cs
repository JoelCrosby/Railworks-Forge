using System.Linq;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;

using RailworksForge.ViewModels;

namespace RailworksForge.Views.Dialogs;

public partial class ChangeRouteImageDialog : Window
{
    public ChangeRouteImageDialog()
    {
        InitializeComponent();

        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private static void OnDragOver(object? sender, DragEventArgs e)
    {
        var hasFiles = e.DataTransfer.Contains(DataFormat.File);

        e.DragEffects = hasFiles ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var path = e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath();

        if (path is null || DataContext is not ChangeRouteImageViewModel dialog)
        {
            return;
        }

        _ = dialog.Open(path);
    }
}
