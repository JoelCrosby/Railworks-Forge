using System;
using System.Collections.Generic;
using System.IO;

using RailworksForge.Core.Exceptions;
using RailworksForge.Translations;

namespace RailworksForge.Services;

// Turns the failures people meet most often into what to do about them. Anything else keeps its own message.
public static class ErrorMessages
{
    private const int SharingViolation = unchecked((int)0x80070020);
    private const int LockViolation = unchecked((int)0x80070021);
    private const int DiskFull = unchecked((int)0x80070070);
    private const int HandleDiskFull = unchecked((int)0x80070027);

    public static string Describe(Exception exception)
    {
        foreach (var cause in GetCauses(exception))
        {
            if (DescribeKnown(cause) is {} description)
            {
                return description;
            }
        }

        return exception.Message;
    }

    private static string? DescribeKnown(Exception exception)
    {
        var message = exception.Message;

        return exception switch
        {
            GameDirectoryException => Strings.error_game_directory.CurrentValue,
            SerzNotFoundException serz => WithDetail(Strings.error_serz_missing.CurrentValue, serz.Path),
            UnauthorizedAccessException => WithDetail(Strings.error_access_denied.CurrentValue, message),
            DllNotFoundException => WithDetail(Strings.error_app_files_missing.CurrentValue, message),
            IOException { HResult: SharingViolation or LockViolation } => WithDetail(Strings.error_file_in_use.CurrentValue, message),
            IOException { HResult: DiskFull or HandleDiskFull } => Strings.error_disk_full.CurrentValue,
            FileNotFoundException or DirectoryNotFoundException => WithDetail(Strings.error_file_missing.CurrentValue, message),
            _ => null,
        };
    }

    private static string WithDetail(string description, string detail)
    {
        return $"{description}{Environment.NewLine}{detail}";
    }

    private static IEnumerable<Exception> GetCauses(Exception exception)
    {
        for (var cause = exception; cause is not null; cause = cause.InnerException)
        {
            yield return cause;
        }
    }
}
