namespace RailworksForge.Core.Exceptions;

public class GameDirectoryException(string path) : Exception($"'{path}' is not a RailWorks installation.");
