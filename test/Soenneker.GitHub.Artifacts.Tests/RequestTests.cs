using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using System.Linq;
using System.Text.Json;

namespace Soenneker.GitHub.Artifacts.Tests;

public sealed class RequestTests
{
    [Test]
    public async Task Age_filter_preserves_order_and_stops_at_the_total(CancellationToken cancellationToken)
    {
        var artifacts = Enumerable.Range(1, 100).Select(id => new { id, created_at = id % 2 == 0 ? "2020-01-01T00:00:00Z" : null });
        string page = JsonSerializer.Serialize(new { total_count = 100, artifacts });
        using var client = new LocalGitHubClient(_ => page);
        var util = new GitHubArtifactsUtil(NullLogger<GitHubArtifactsUtil>.Instance, client, null!);
        var result = await util.GetAllOlderThan("owner", "repo", 3, cancellationToken);
        if (client.Calls != 1 || result.Count != 50 || result[0].Id != 2 || result[^1].Id != 100)
            throw new InvalidOperationException("Unexpected age filter or page count.");
    }
}
