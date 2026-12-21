using Microsoft.Extensions.Logging;
using System;

namespace Soenneker.GitHub.Artifacts;

internal static class GitHubArtifactsLog
{
    internal static readonly Action<ILogger, string?, Exception?> ListOwner =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "Getting all artifacts for owner ({owner})...");

    internal static readonly Action<ILogger, string?, string?, Exception?> ListRepository =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Getting all artifacts for repo ({owner}/{repo})...");

    internal static readonly Action<ILogger, int?, Exception?> Count =
        LoggerMessage.Define<int?>(LogLevel.Debug, default, "{count} artifacts found");

    internal static readonly Action<ILogger, int, Exception?> ListOlder =
        LoggerMessage.Define<int>(LogLevel.Information, default, "Getting all artifacts older than {days} days...");

    internal static readonly Action<ILogger, string?, long?, int?, Exception?> Delete =
        LoggerMessage.Define<string?, long?, int?>(LogLevel.Information, default, "Deleting artifact {artifactName} ({artifactId}) that's {age} days old...");
}
