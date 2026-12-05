using RailworksForge.Translations;

namespace RailworksForge.Util;

public static class FileSizeText
{
    private const double Kilobyte = 1024;
    private const double Megabyte = Kilobyte * 1024;
    private const double Gigabyte = Megabyte * 1024;

    public static string Format(long bytes)
    {
        if (bytes < Kilobyte)
        {
            return string.Format(Strings.export_size_bytes.CurrentValue, bytes);
        }

        if (bytes < Megabyte)
        {
            return string.Format(Strings.export_size_kb.CurrentValue, bytes / Kilobyte);
        }

        if (bytes < Gigabyte)
        {
            return string.Format(Strings.backup_size_mb.CurrentValue, bytes / Megabyte);
        }

        return string.Format(Strings.size_gb.CurrentValue, bytes / Gigabyte);
    }
}
