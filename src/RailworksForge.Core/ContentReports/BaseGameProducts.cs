using RailworksForge.Core.Assets;

namespace RailworksForge.Core.ContentReports;

// The game's Steam DLC list names no blueprint sets under Assets/Kuju, so the core sets every copy of Train Simulator
// installs there are listed here.
public static class BaseGameProducts
{
    private static readonly HashSet<ProductId> Products =
    [
        new() { Provider = "Kuju", Product = "RailSimulator" },
        new() { Provider = "Kuju", Product = "RailSimulatorCore" },
        new() { Provider = "Kuju", Product = "RailSimulatorUS" },
    ];

    public static bool Contains(ProductId product)
    {
        return Products.Contains(product);
    }
}
