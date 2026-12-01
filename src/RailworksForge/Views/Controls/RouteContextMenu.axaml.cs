using System;

using Avalonia.Controls;

namespace RailworksForge.Views.Controls;

public partial class RouteContextMenu : ContextMenu
{
    protected override Type StyleKeyOverride => typeof(ContextMenu);

    public RouteContextMenu()
    {
        InitializeComponent();
    }
}
