namespace RailworksForge.Services;

public interface IAppLifetimeService
{
    void Restart();

    void Shutdown();
}
