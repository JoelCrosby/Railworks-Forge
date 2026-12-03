using System;

namespace RailworksForge.ViewModels;

public sealed record LoadingFailure(string Message, Exception? Exception = null);
