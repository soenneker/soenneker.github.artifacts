using Microsoft.Extensions.Logging;
using Microsoft.Kiota.Abstractions;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;
using Soenneker.GitHub.Artifacts.Abstract;
using Soenneker.GitHub.ClientUtil.Abstract;
using Soenneker.GitHub.OpenApiClient;
using Soenneker.GitHub.OpenApiClient.Models;
using Soenneker.GitHub.OpenApiClient.Repos.Item.Item.Actions.Artifacts;
using Soenneker.GitHub.Repositories.Abstract;
using Soenneker.Utils.Delay;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.GitHub.Artifacts;

/// <inheritdoc cref="IGitHubArtifactsUtil" />
public sealed class GitHubArtifactsUtil : IGitHubArtifactsUtil
{
    private readonly ILogger<GitHubArtifactsUtil> _logger;
    private readonly IGitHubOpenApiClientUtil _gitHubClientUtil;
    private const int _maximumPerPage = 100;
    private readonly IGitHubRepositoriesUtil _repositoriesUtil;

    public GitHubArtifactsUtil(ILogger<GitHubArtifactsUtil> logger, IGitHubOpenApiClientUtil gitHubClientUtil, IGitHubRepositoriesUtil repositoriesUtil)
    {
        _logger = logger;
        _gitHubClientUtil = gitHubClientUtil;
        _repositoriesUtil = repositoriesUtil;
    }

    public async ValueTask<List<Artifact>> GetAllForOwner(string owner, DateTimeOffset? startAt = null, DateTimeOffset? endAt = null,
        CancellationToken cancellationToken = default)
    {
        GitHubArtifactsLog.ListOwner(_logger, owner, null);

        List<MinimalRepository> allRepos = await _repositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken)
                                                        .NoSync();

        List<Artifact>? result = null;

        for (var i = 0; i < allRepos.Count; i++)
        {
            MinimalRepository repo = allRepos[i];

            if (repo.Name is not { Length: > 0 } repoName)
            {
                _logger.LogWarning("Skipping a repository without a name while retrieving artifacts for {owner}", owner);
                continue;
            }

            List<Artifact> artifacts = await GetAllForRepo(owner, repoName, cancellationToken)
                .NoSync();
            if (result == null) result = artifacts;
            else result.AddRange(artifacts);
        }

        return result ?? [];
    }

    public async ValueTask<List<Artifact>> GetAllForRepo(string owner, string repo, CancellationToken cancellationToken = default)
    {
        GitHubArtifactsLog.ListRepository(_logger, owner, repo, null);

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken)
                                                            .NoSync();

        List<Artifact>? result = null;
        var page = 1;

        var endpoint = client.Repos[owner][repo].Actions.Artifacts;
        Action<RequestConfiguration<ArtifactsRequestBuilder.ArtifactsRequestBuilderGetQueryParameters>> configurePage = config =>
        {
            config.QueryParameters.Page = page;
            config.QueryParameters.PerPage = _maximumPerPage;
        };

        while (true)
        {
            ActionsListArtifactsForRepo200Response? artifactsResponse = await endpoint.GetAsync(configurePage, cancellationToken)
                                                                  .NoSync();

            if (artifactsResponse?.Artifacts is not { Count: > 0 } artifacts || artifactsResponse.TotalCount == 0)
                break;

            if (_logger.IsEnabled(LogLevel.Debug))
                GitHubArtifactsLog.Count(_logger, artifactsResponse.TotalCount, null);

            if (result == null) result = artifacts;
            else result.AddRange(artifacts);

            if (artifacts.Count < _maximumPerPage || result.Count == artifactsResponse.TotalCount)
                break;

            page++;
        }

        return result ?? [];
    }

    public async ValueTask<List<Artifact>> GetAllOlderThan(string owner, string repo, int olderThanDays = 3, CancellationToken cancellationToken = default)
    {
        GitHubArtifactsLog.ListOlder(_logger, olderThanDays, null);

        List<Artifact> allArtifacts = await GetAllForRepo(owner, repo, cancellationToken)
            .NoSync();

        DateTimeOffset now = DateTimeOffset.UtcNow;
        int kept = 0;
        for (int i = 0; i < allArtifacts.Count; i++)
        {
            Artifact artifact = allArtifacts[i];
            if (artifact.CreatedAt is { } createdAt && (int)(now - createdAt).TotalDays > olderThanDays)
                allArtifacts[kept++] = artifact;
        }

        allArtifacts.RemoveRange(kept, allArtifacts.Count - kept);
        return allArtifacts;
    }

    public async ValueTask DeleteOldArtifacts(string owner, string repo, int keepWithinDays = 3, CancellationToken cancellationToken = default)
    {
        List<Artifact> artifacts = await GetAllOlderThan(owner, repo, keepWithinDays, cancellationToken)
            .NoSync();

        await DeleteArtifacts(owner, repo, artifacts, cancellationToken)
            .NoSync();
    }

    public async ValueTask DeleteArtifacts(string owner, string repositoryName, List<Artifact> artifacts, CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("Deleting {count} artifacts...", artifacts.Count);

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken)
                                                            .NoSync();

        ArtifactsRequestBuilder? endpoint = null;
        for (var i = 0; i < artifacts.Count; i++)
        {
            Artifact artifact = artifacts[i];
            if (artifact.Id == null)
                continue;

            int? ageDays = artifact.CreatedAt is { } createdAt
                ? (int)(DateTimeOffset.UtcNow - createdAt).TotalDays
                : null;

            GitHubArtifactsLog.Delete(_logger, artifact.Name, artifact.Id, ageDays, null);

            endpoint ??= client.Repos[owner][repositoryName].Actions.Artifacts;
            await endpoint[artifact.Id.Value]
                        .DeleteAsync(cancellationToken: cancellationToken)
                        .NoSync();

            await DelayUtil.Delay(500, _logger, cancellationToken)
                           .NoSync();
        }
    }
}
