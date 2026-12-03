using System.Net;
using System.Net.Http.Json;
using AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;
using AnimeQuizTrainer.Application.DTOs.Auth;
using AnimeQuizTrainer.Application.DTOs.Progress;
using AnimeQuizTrainer.Application.DTOs.Quiz;
using AnimeQuizTrainer.Domain.Entities;
using AnimeQuizTrainer.Domain.Enums;
using AnimeQuizTrainer.Infrastructure.Data;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnimeQuizTrainer.Api.IntegrationTests;

/// <summary>Characterization of /api/quiz and /api/progress against real PostgreSQL. Pins CURRENT behavior.</summary>
public class QuizEndpointsTests(PostgresFixture fixture) : ApiTestBase(fixture)
{
    private sealed record Catalog(Song First, Song Second, Song Third, Guid ActionTagId, Guid DramaTagId);

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>
    /// First: anime A (action), Opening, Easy, start 12, chorus 40.
    /// Second: anime B (drama), Ending, Hard, no start, chorus 50.
    /// Third: anime C (no tags), Opening, Hard, start 5, chorus 60.
    /// </summary>
    private Task<Catalog> SeedCatalogAsync() => WithDbAsync(async db =>
    {
        var artist = new Artist { Name = "Artist" };
        var action = new Tag { Name = "action" };
        var drama = new Tag { Name = "drama" };

        Song NewSong(int idOrder, string title, SongType type, Difficulty difficulty, double? start, double chorus, params Tag[] tags)
        {
            // Ids and insertion order are B, A, C: neither that order nor its reverse starts with the first title.
            var id = new Guid(idOrder, 0, 0, new byte[8]);
            var anime = new Anime { Id = id, Title = title };
            anime.AnimeTags.AddRange(tags.Select(t => new AnimeTag { Tag = t }));
            return new Song
            {
                Id = id,
                AnimeEntry = new AnimeEntry { Id = id, Title = title, Type = AnimeType.TV, Anime = anime },
                Artist = artist,
                SongTitle = title,
                YoutubeUrl = "https://www.youtube.com/watch?v=abc",
                Type = type,
                OrderNumber = 1,
                Difficulty = difficulty,
                StartTiming = start,
                ChorusTiming = chorus
            };
        }

        var first = NewSong(2, "A", SongType.Opening, Difficulty.Easy, 12, 40, action);
        var second = NewSong(1, "B", SongType.Ending, Difficulty.Hard, null, 50, drama);
        var third = NewSong(3, "C", SongType.Opening, Difficulty.Hard, 5, 60);
        foreach (var song in new[] { second, first, third })
        {
            db.Add(song);
            await db.SaveChangesAsync();
        }
        return new Catalog(first, second, third, action.Id, drama.Id);
    });

    private async Task<(HttpClient Client, AuthResponse Auth)> SignInAsync()
    {
        var auth = await RegisterAsync();
        return (CreateClientWithToken(auth.AccessToken), auth);
    }

    private static async Task<TestStartResponse> StartTestAsync(HttpClient client, TestStartRequest request)
    {
        var response = await client.PostAsJsonAsync("/api/quiz/test/start", request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<TestStartResponse>())!;
    }

    private static async Task<LearnNextResponse> NextAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/quiz/learn/next");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<LearnNextResponse>())!;
    }

    private static async Task<ReviewResponse> ReviewAsync(HttpClient client, Guid songId, ReviewQuality quality)
    {
        var response = await client.PostAsJsonAsync("/api/quiz/learn/review", new ReviewRequest(songId, quality));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<ReviewResponse>())!;
    }

    private Task<long> QuizPositionAsync(Guid userId) =>
        WithDbAsync(db => db.Users.Where(u => u.Id == userId).Select(u => u.QuizPosition).SingleAsync());

    private Task<int> SeedProgressAsync(Guid userId, Guid songId, double ease, long? nextShow, int reviews) =>
        WithDbAsync(db =>
        {
            db.UserSongProgresses.Add(new UserSongProgress
            {
                UserId = userId,
                SongId = songId,
                EaseFactor = ease,
                NextShowPosition = nextShow,
                ReviewCount = reviews
            });
            return db.SaveChangesAsync();
        });

    // ── authorization ────────────────────────────────────────────────────────

    [DockerTheory]
    [InlineData("GET", "/api/quiz/learn/next")]
    [InlineData("POST", "/api/quiz/learn/review")]
    [InlineData("POST", "/api/quiz/test/start")]
    [InlineData("GET", "/api/progress/summary")]
    [InlineData("GET", "/api/progress/songs")]
    public async Task Endpoint_Anonymous_Returns401(string method, string route)
    {
        using var client = CreateAnonymousClient();

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), route));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── test/start ───────────────────────────────────────────────────────────

    [DockerFact]
    public async Task StartTest_NoFilters_ReturnsEverySongWithAnimeAndArtist()
    {
        var catalog = await SeedCatalogAsync();
        var (client, _) = await SignInAsync();

        var result = await StartTestAsync(client, new TestStartRequest());

        result.Songs.Select(s => s.Song.Id).Should().BeEquivalentTo([catalog.First.Id, catalog.Second.Id, catalog.Third.Id]);
        result.Songs.Should().OnlyContain(s => s.Song.AnimeTitle != "" && s.Song.Artist.Name == "Artist");
        result.SegmentSeconds.Should().Be(30);
        result.StartFrom.Should().Be(StartFrom.Beginning);
    }

    [DockerFact]
    public async Task StartTest_EmptyFilterLists_ReturnsEverySong()
    {
        await SeedCatalogAsync();
        var (client, _) = await SignInAsync();

        var result = await StartTestAsync(client, new TestStartRequest(Difficulties: [], TagIds: [], SongTypes: []));

        result.Songs.Should().HaveCount(3);
    }

    [DockerFact]
    public async Task StartTest_Count_LimitsNumberOfSongs()
    {
        await SeedCatalogAsync();
        var (client, _) = await SignInAsync();

        var result = await StartTestAsync(client, new TestStartRequest(Count: 2));

        result.Songs.Select(s => s.Song.Id).Should().HaveCount(2).And.OnlyHaveUniqueItems();
    }

    [DockerFact]
    public async Task StartTest_DifficultyFilter_ReturnsMatchingSongs()
    {
        var catalog = await SeedCatalogAsync();
        var (client, _) = await SignInAsync();

        var result = await StartTestAsync(client, new TestStartRequest(Difficulties: [Difficulty.Hard]));

        result.Songs.Select(s => s.Song.Id).Should().BeEquivalentTo([catalog.Second.Id, catalog.Third.Id]);
    }

    [DockerFact]
    public async Task StartTest_SongTypeFilter_ReturnsMatchingSongs()
    {
        var catalog = await SeedCatalogAsync();
        var (client, _) = await SignInAsync();

        var result = await StartTestAsync(client, new TestStartRequest(SongTypes: [SongType.Ending]));

        result.Songs.Select(s => s.Song.Id).Should().Equal(catalog.Second.Id);
    }

    [DockerFact]
    public async Task StartTest_TagFilter_ReturnsSongsHavingAnyOfTheTags()
    {
        var catalog = await SeedCatalogAsync();
        var (client, _) = await SignInAsync();

        var result = await StartTestAsync(client, new TestStartRequest(TagIds: [catalog.ActionTagId, catalog.DramaTagId]));

        result.Songs.Select(s => s.Song.Id).Should().BeEquivalentTo([catalog.First.Id, catalog.Second.Id]);
    }

    [DockerFact]
    public async Task StartTest_SeveralFilters_AreCombinedWithAnd()
    {
        var catalog = await SeedCatalogAsync();
        var (client, _) = await SignInAsync();

        var result = await StartTestAsync(client,
            new TestStartRequest(Difficulties: [Difficulty.Hard], SongTypes: [SongType.Opening]));

        result.Songs.Select(s => s.Song.Id).Should().Equal(catalog.Third.Id);
    }

    [DockerFact]
    public async Task StartTest_UnknownTag_ReturnsEmptyList()
    {
        await SeedCatalogAsync();
        var (client, _) = await SignInAsync();

        var result = await StartTestAsync(client, new TestStartRequest(TagIds: [Guid.NewGuid()]));

        result.Songs.Should().BeEmpty();
    }

    [DockerTheory]
    [InlineData(StartFrom.Beginning, 12, 0, 5)]
    [InlineData(StartFrom.Chorus, 40, 50, 60)]
    public async Task StartTest_StartFrom_SetsStartSeconds(StartFrom startFrom, double first, double second, double third)
    {
        var catalog = await SeedCatalogAsync();
        var (client, _) = await SignInAsync();

        var result = await StartTestAsync(client, new TestStartRequest(StartFrom: startFrom));

        result.Songs.ToDictionary(s => s.Song.Id, s => s.StartAtSeconds).Should().BeEquivalentTo(
            new Dictionary<Guid, double>
            {
                [catalog.First.Id] = first,
                [catalog.Second.Id] = second,
                [catalog.Third.Id] = third
            });
    }

    // ── learn ────────────────────────────────────────────────────────────────

    [DockerFact]
    public async Task LearnNext_EmptyCatalog_Returns204AndKeepsPosition()
    {
        var (client, auth) = await SignInAsync();

        var response = await client.GetAsync("/api/quiz/learn/next");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await QuizPositionAsync(auth.User.Id)).Should().Be(0);
    }

    [DockerFact]
    public async Task LearnNext_NewUser_ReturnsFirstSongByAnimeTitleAndAdvancesPosition()
    {
        var catalog = await SeedCatalogAsync();
        var (client, auth) = await SignInAsync();

        var next = await NextAsync(client);

        next.Song.Id.Should().Be(catalog.First.Id);
        next.IsNew.Should().BeTrue();
        next.ReviewCount.Should().Be(0);
        (await QuizPositionAsync(auth.User.Id)).Should().Be(1);
    }

    [DockerFact]
    public async Task LearnReview_FirstReview_StoresProgressAndNextReturnsAnotherNewSong()
    {
        var catalog = await SeedCatalogAsync();
        var (client, auth) = await SignInAsync();
        await NextAsync(client);

        var review = await ReviewAsync(client, catalog.First.Id, ReviewQuality.Easy);
        var next = await NextAsync(client);

        review.Should().Be(new ReviewResponse(catalog.First.Id, 20, 21));
        next.Song.Id.Should().Be(catalog.Second.Id);
        next.IsNew.Should().BeTrue();
        var stored = await WithDbAsync(db => db.UserSongProgresses.SingleAsync(p => p.UserId == auth.User.Id));
        stored.EaseFactor.Should().BeApproximately(2.6, 0.0001);
        stored.ReviewCount.Should().Be(1);
        stored.NextShowPosition.Should().Be(21);
    }

    [DockerFact]
    public async Task LearnReview_SameSongTwice_UpdatesTheSameRecord()
    {
        var catalog = await SeedCatalogAsync();
        var (client, auth) = await SignInAsync();

        await ReviewAsync(client, catalog.First.Id, ReviewQuality.Forgot);
        await ReviewAsync(client, catalog.First.Id, ReviewQuality.Forgot);

        var stored = await WithDbAsync(db => db.UserSongProgresses.SingleAsync(p => p.UserId == auth.User.Id));
        stored.ReviewCount.Should().Be(2);
        stored.GapSize.Should().Be(3);
        stored.EaseFactor.Should().BeApproximately(1.9, 0.0001);
    }

    [DockerFact]
    public async Task LearnNext_SeveralDueSongs_ReturnsLowestEaseFactor()
    {
        var catalog = await SeedCatalogAsync();
        var (client, auth) = await SignInAsync();
        await SeedProgressAsync(auth.User.Id, catalog.First.Id, ease: 2.5, nextShow: 0, reviews: 1);
        await SeedProgressAsync(auth.User.Id, catalog.Second.Id, ease: 1.5, nextShow: 0, reviews: 4);

        var next = await NextAsync(client);

        next.Song.Id.Should().Be(catalog.Second.Id);
        next.IsNew.Should().BeFalse();
        next.ReviewCount.Should().Be(4);
        (await QuizPositionAsync(auth.User.Id)).Should().Be(1);
    }

    [DockerFact]
    public async Task LearnNext_EverythingOnCooldown_ReturnsSoonestAvailable()
    {
        var catalog = await SeedCatalogAsync();
        var (client, auth) = await SignInAsync();
        await SeedProgressAsync(auth.User.Id, catalog.First.Id, ease: 1.5, nextShow: 30, reviews: 1);
        await SeedProgressAsync(auth.User.Id, catalog.Second.Id, ease: 2.5, nextShow: 10, reviews: 1);
        await SeedProgressAsync(auth.User.Id, catalog.Third.Id, ease: 2.5, nextShow: 20, reviews: 1);

        var next = await NextAsync(client);

        next.Song.Id.Should().Be(catalog.Second.Id);
        next.IsNew.Should().BeFalse();
        (await QuizPositionAsync(auth.User.Id)).Should().Be(1);
    }

    // ── progress ─────────────────────────────────────────────────────────────

    [DockerFact]
    public async Task Progress_NewUser_ReturnsZeroSummaryAndNoSongs()
    {
        await SeedCatalogAsync();
        var (client, _) = await SignInAsync();

        var summary = await client.GetFromJsonAsync<UserProgressSummaryDto>("/api/progress/summary");
        var songs = await client.GetFromJsonAsync<List<SongProgressDto>>("/api/progress/songs");

        summary.Should().Be(new UserProgressSummaryDto(0, 0, 0));
        songs.Should().BeEmpty();
    }

    [DockerFact]
    public async Task Progress_TrackedSongs_ReturnsOnlyTheCallersData()
    {
        var catalog = await SeedCatalogAsync();
        var (client, auth) = await SignInAsync();
        var (_, other) = await SignInAsync();
        await SeedProgressAsync(auth.User.Id, catalog.First.Id, ease: 2.0, nextShow: 0, reviews: 2);
        await SeedProgressAsync(auth.User.Id, catalog.Second.Id, ease: 2.5, nextShow: 50, reviews: 1);
        await SeedProgressAsync(auth.User.Id, catalog.Third.Id, ease: 2.5, nextShow: null, reviews: 0);
        await SeedProgressAsync(other.User.Id, catalog.First.Id, ease: 2.5, nextShow: 0, reviews: 7);

        var summary = await client.GetFromJsonAsync<UserProgressSummaryDto>("/api/progress/summary");
        var songs = await client.GetFromJsonAsync<List<SongProgressDto>>("/api/progress/songs");

        // A null NextShowPosition does not count as available now.
        summary.Should().Be(new UserProgressSummaryDto(3, 1, 1));
        songs!.Select(s => (s.Song.Id, s.Song.AnimeTitle, s.GapSize, s.EaseFactor, s.ReviewCount, s.NextShowPosition, s.IsNew))
            .Should().BeEquivalentTo(new (Guid, string, int, double, int, long?, bool)[]
            {
                (catalog.First.Id, "A", 5, 2.0, 2, 0L, false),
                (catalog.Second.Id, "B", 5, 2.5, 1, 50L, false),
                (catalog.Third.Id, "C", 5, 2.5, 0, null, true)
            });
    }
}
