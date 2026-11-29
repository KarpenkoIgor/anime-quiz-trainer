using System.Net;
using System.Net.Http.Json;
using AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;
using AnimeQuizTrainer.Application.DTOs.Anime;
using AnimeQuizTrainer.Application.DTOs.AnimeEntry;
using AnimeQuizTrainer.Application.DTOs.Artist;
using AnimeQuizTrainer.Application.DTOs.Common;
using AnimeQuizTrainer.Application.DTOs.Franchise;
using AnimeQuizTrainer.Application.DTOs.Song;
using AnimeQuizTrainer.Application.DTOs.Tag;
using AnimeQuizTrainer.Domain.Enums;
using AwesomeAssertions;

namespace AnimeQuizTrainer.Api.IntegrationTests;

/// <summary>
/// Characterization of the catalog endpoints (backend-refactor part 0).
/// IMPORTANT: today ANY authenticated user (not only admin) can create/update/delete catalog data.
/// Tests with Trait Category=KnownSecurityHole pin that authorization hole (non-admin create/update/delete);
/// part 4 (AdminOnly) must flip them to 403 deliberately. They are NOT approved behavior.
/// </summary>
public class CatalogEndpointsTests(PostgresFixture fixture) : ApiTestBase(fixture)
{
    private static readonly Guid UnknownId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    // ── seed helpers (use the API with an admin client) ──────────────────────

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<FranchiseDto> SeedFranchiseAsync(HttpClient c, string name = "Franchise") =>
        await ReadAsync<FranchiseDto>(await c.PostAsJsonAsync("/api/franchise", new CreateFranchiseRequest(name, null)));

    private static async Task<AnimeDto> SeedAnimeAsync(HttpClient c, string title = "Anime", Guid? franchiseId = null) =>
        await ReadAsync<AnimeDto>(await c.PostAsJsonAsync("/api/anime", new CreateAnimeRequest(title, null, franchiseId, null)));

    private static async Task<AnimeEntryDto> SeedEntryAsync(HttpClient c, Guid animeId, string title = "Entry") =>
        await ReadAsync<AnimeEntryDto>(await c.PostAsJsonAsync("/api/animeentry", new CreateAnimeEntryRequest(title, null, AnimeType.TV, animeId)));

    private static async Task<ArtistDto> SeedArtistAsync(HttpClient c, string name = "Artist") =>
        await ReadAsync<ArtistDto>(await c.PostAsJsonAsync("/api/artist", new CreateArtistRequest(name)));

    private static async Task<TagDto> SeedTagAsync(HttpClient c, string name = "Tag") =>
        await ReadAsync<TagDto>(await c.PostAsJsonAsync("/api/tag", new CreateTagRequest(name)));

    private static CreateSongRequest NewSong(Guid entryId, Guid artistId, string title = "Song") =>
        new(entryId, artistId, title, "https://www.youtube.com/watch?v=abc", SongType.Opening, 1, Difficulty.Easy, null, 30);

    private static async Task<SongDto> SeedSongAsync(HttpClient c, string title = "Song")
    {
        var anime = await SeedAnimeAsync(c);
        var entry = await SeedEntryAsync(c, anime.Id);
        var artist = await SeedArtistAsync(c);
        return await ReadAsync<SongDto>(await c.PostAsJsonAsync("/api/song", NewSong(entry.Id, artist.Id, title)));
    }

    // ── public reads: list 200 for every catalog resource ───────────────────

    [DockerTheory]
    [InlineData("/api/anime")]
    [InlineData("/api/animeentry")]
    [InlineData("/api/artist")]
    [InlineData("/api/franchise")]
    [InlineData("/api/song")]
    [InlineData("/api/tag")]
    public async Task GetList_AnonymousOnEmptyCatalog_Returns200WithEmptyPage(string route)
    {
        using var client = CreateAnonymousClient();

        var response = await client.GetAsync(route);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<PagedResult<System.Text.Json.JsonElement>>();
        body!.TotalCount.Should().Be(0);
        body.Items.Should().BeEmpty();
    }

    // Tag has no GetById endpoint.
    [DockerTheory]
    [InlineData("/api/anime")]
    [InlineData("/api/animeentry")]
    [InlineData("/api/artist")]
    [InlineData("/api/franchise")]
    [InlineData("/api/song")]
    public async Task GetById_UnknownId_Returns404(string route)
    {
        using var client = CreateAnonymousClient();

        var response = await client.GetAsync($"{route}/{UnknownId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── anonymous mutations are rejected ────────────────────────────────────

    [DockerTheory]
    [InlineData("/api/anime", """{"title":"A"}""")]
    [InlineData("/api/animeentry", """{"title":"E","type":1,"animeId":"11111111-1111-1111-1111-111111111111"}""")]
    [InlineData("/api/artist", """{"name":"A"}""")]
    [InlineData("/api/franchise", """{"name":"F"}""")]
    [InlineData("/api/song", """{"title":"S"}""")]
    [InlineData("/api/tag", """{"name":"T"}""")]
    public async Task Post_Anonymous_Returns401(string route, string json)
    {
        using var client = CreateAnonymousClient();
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var response = await client.PostAsync(route, content);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerTheory]
    [InlineData("/api/anime")]
    [InlineData("/api/animeentry")]
    [InlineData("/api/artist")]
    [InlineData("/api/franchise")]
    [InlineData("/api/song")]
    [InlineData("/api/tag")]
    public async Task PutAndDelete_Anonymous_Return401(string route)
    {
        using var client = CreateAnonymousClient();
        using var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var put = await client.PutAsync($"{route}/{UnknownId}", content);
        var delete = await client.DeleteAsync($"{route}/{UnknownId}");

        put.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        delete.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── authorization hole: non-admin can mutate the catalog (CURRENT behavior) ──
    // Every test below pins today's behavior and is meant to FLIP to 403 in part 4 (AdminOnly).

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task CreateFranchise_NonAdminUser_Returns201()
    {
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/franchise", new CreateFranchiseRequest("F", null));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task CreateAnime_NonAdminUser_Returns201()
    {
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/anime", new CreateAnimeRequest("A", null, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task CreateAnimeEntry_NonAdminUser_Returns201()
    {
        using var admin = await CreateAdminClientAsync();
        var anime = await SeedAnimeAsync(admin);
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/animeentry", new CreateAnimeEntryRequest("E", null, AnimeType.TV, anime.Id));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task CreateArtist_NonAdminUser_Returns201()
    {
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/artist", new CreateArtistRequest("A"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task CreateTag_NonAdminUser_Returns201()
    {
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/tag", new CreateTagRequest("T"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task CreateSong_NonAdminUser_Returns201()
    {
        using var admin = await CreateAdminClientAsync();
        var entry = await SeedEntryAsync(admin, (await SeedAnimeAsync(admin)).Id);
        var artist = await SeedArtistAsync(admin);
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/song", NewSong(entry.Id, artist.Id));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task UpdateFranchise_NonAdminUser_Returns200()
    {
        using var admin = await CreateAdminClientAsync();
        var id = (await SeedFranchiseAsync(admin)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync($"/api/franchise/{id}", new CreateFranchiseRequest("Hacked", null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task UpdateAnime_NonAdminUser_Returns200()
    {
        using var admin = await CreateAdminClientAsync();
        var id = (await SeedAnimeAsync(admin)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync($"/api/anime/{id}", new UpdateAnimeRequest("Hacked", null, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task UpdateAnimeEntry_NonAdminUser_Returns200()
    {
        using var admin = await CreateAdminClientAsync();
        var animeId = (await SeedAnimeAsync(admin)).Id;
        var id = (await SeedEntryAsync(admin, animeId)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync($"/api/animeentry/{id}", new UpdateAnimeEntryRequest("Hacked", null, AnimeType.TV, animeId));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task UpdateArtist_NonAdminUser_Returns200()
    {
        using var admin = await CreateAdminClientAsync();
        var id = (await SeedArtistAsync(admin)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync($"/api/artist/{id}", new CreateArtistRequest("Hacked"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task UpdateTag_NonAdminUser_Returns200()
    {
        using var admin = await CreateAdminClientAsync();
        var id = (await SeedTagAsync(admin)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync($"/api/tag/{id}", new CreateTagRequest("Hacked"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task UpdateSong_NonAdminUser_Returns200()
    {
        using var admin = await CreateAdminClientAsync();
        var song = await SeedSongAsync(admin);
        var id = song.Id;
        var artistId = song.Artist.Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync($"/api/song/{id}", new UpdateSongRequest(artistId, "Hacked", "https://www.youtube.com/watch?v=xyz", SongType.Opening, 1, Difficulty.Easy, null, 30));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task DeleteFranchise_NonAdminUser_Returns204()
    {
        using var admin = await CreateAdminClientAsync();
        var id = (await SeedFranchiseAsync(admin)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/api/franchise/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task DeleteAnime_NonAdminUser_Returns204()
    {
        using var admin = await CreateAdminClientAsync();
        var id = (await SeedAnimeAsync(admin)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/api/anime/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task DeleteAnimeEntry_NonAdminUser_Returns204()
    {
        using var admin = await CreateAdminClientAsync();
        var animeId = (await SeedAnimeAsync(admin)).Id;
        var id = (await SeedEntryAsync(admin, animeId)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/api/animeentry/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task DeleteArtist_NonAdminUser_Returns204()
    {
        using var admin = await CreateAdminClientAsync();
        var id = (await SeedArtistAsync(admin)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/api/artist/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task DeleteTag_NonAdminUser_Returns204()
    {
        using var admin = await CreateAdminClientAsync();
        var id = (await SeedTagAsync(admin)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/api/tag/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // KNOWN SECURITY HOLE pinned until part 4 (docs/specs/backend-refactor.md): expected 403 after part 4, NOT approved behavior.
    [DockerFact]
    [Trait("Category", "KnownSecurityHole")]
    public async Task DeleteSong_NonAdminUser_Returns204()
    {
        using var admin = await CreateAdminClientAsync();
        var id = (await SeedSongAsync(admin)).Id;
        using var client = await CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/api/song/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // ── happy paths (admin client) ───────────────────────────────────────────

    [DockerFact]
    public async Task Franchise_CreateGetUpdateDelete_FollowsHappyPath()
    {
        using var admin = await CreateAdminClientAsync();

        var created = await SeedFranchiseAsync(admin, "Fate");
        var fetched = await ReadAsync<FranchiseDto>(await admin.GetAsync($"/api/franchise/{created.Id}"));
        var updated = await ReadAsync<FranchiseDto>(
            await admin.PutAsJsonAsync($"/api/franchise/{created.Id}", new CreateFranchiseRequest("Fate/Zero", "Fate Zero")));
        var delete = await admin.DeleteAsync($"/api/franchise/{created.Id}");
        var afterDelete = await admin.GetAsync($"/api/franchise/{created.Id}");

        fetched.Name.Should().Be("Fate");
        updated.Name.Should().Be("Fate/Zero");
        updated.NameEn.Should().Be("Fate Zero");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        afterDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [DockerFact]
    public async Task Anime_CreateGetUpdateDelete_FollowsHappyPath()
    {
        using var admin = await CreateAdminClientAsync();
        var franchise = await SeedFranchiseAsync(admin, "Fate");
        var tag = await SeedTagAsync(admin, "action");

        var createResponse = await admin.PostAsJsonAsync("/api/anime", new CreateAnimeRequest("Fate/Zero", "Fate Zero", franchise.Id, [tag.Id]));
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        createResponse.Headers.Location.Should().NotBeNull();
        var created = await ReadAsync<AnimeDto>(createResponse);
        var fetched = await ReadAsync<AnimeDto>(await admin.GetAsync($"/api/anime/{created.Id}"));
        var updated = await ReadAsync<AnimeDto>(
            await admin.PutAsJsonAsync($"/api/anime/{created.Id}", new UpdateAnimeRequest("Renamed", null, null, null)));
        var delete = await admin.DeleteAsync($"/api/anime/{created.Id}");
        var afterDelete = await admin.GetAsync($"/api/anime/{created.Id}");

        fetched.Title.Should().Be("Fate/Zero");
        fetched.FranchiseName.Should().Be("Fate");
        fetched.Tags.Should().ContainSingle(t => t.Name == "action");
        updated.Title.Should().Be("Renamed");
        updated.FranchiseId.Should().BeNull();
        updated.Tags.Should().BeEmpty();
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        afterDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [DockerFact]
    public async Task Anime_CreateWithUnknownFranchise_Returns404()
    {
        using var admin = await CreateAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/anime", new CreateAnimeRequest("A", null, UnknownId, null));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [DockerFact]
    public async Task AnimeEntry_CreateGetUpdateDelete_FollowsHappyPath()
    {
        using var admin = await CreateAdminClientAsync();
        var anime = await SeedAnimeAsync(admin, "Naruto");

        var created = await SeedEntryAsync(admin, anime.Id, "Naruto TV");
        var fetched = await ReadAsync<AnimeEntryDto>(await admin.GetAsync($"/api/animeentry/{created.Id}"));
        var updated = await ReadAsync<AnimeEntryDto>(
            await admin.PutAsJsonAsync($"/api/animeentry/{created.Id}", new UpdateAnimeEntryRequest("Naruto Movie", null, AnimeType.Movie, anime.Id)));
        var delete = await admin.DeleteAsync($"/api/animeentry/{created.Id}");
        var afterDelete = await admin.GetAsync($"/api/animeentry/{created.Id}");

        fetched.AnimeTitle.Should().Be("Naruto");
        fetched.Type.Should().Be(AnimeType.TV);
        updated.Title.Should().Be("Naruto Movie");
        updated.Type.Should().Be(AnimeType.Movie);
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        afterDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [DockerFact]
    public async Task AnimeEntry_CreateWithUnknownAnime_Returns404()
    {
        using var admin = await CreateAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/animeentry", new CreateAnimeEntryRequest("E", null, AnimeType.TV, UnknownId));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [DockerFact]
    public async Task Artist_CreateGetUpdateDelete_FollowsHappyPath()
    {
        using var admin = await CreateAdminClientAsync();

        var created = await SeedArtistAsync(admin, "LiSA");
        var fetched = await ReadAsync<ArtistDto>(await admin.GetAsync($"/api/artist/{created.Id}"));
        var updated = await ReadAsync<ArtistDto>(await admin.PutAsJsonAsync($"/api/artist/{created.Id}", new CreateArtistRequest("Aimer")));
        var delete = await admin.DeleteAsync($"/api/artist/{created.Id}");
        var afterDelete = await admin.GetAsync($"/api/artist/{created.Id}");

        fetched.Name.Should().Be("LiSA");
        updated.Name.Should().Be("Aimer");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        afterDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [DockerFact]
    public async Task Song_CreateGetUpdateDelete_FollowsHappyPath()
    {
        using var admin = await CreateAdminClientAsync();
        var created = await SeedSongAsync(admin, "Gurenge");
        var otherArtist = await SeedArtistAsync(admin, "Other");

        var fetched = await ReadAsync<SongDto>(await admin.GetAsync($"/api/song/{created.Id}"));
        var updated = await ReadAsync<SongDto>(await admin.PutAsJsonAsync($"/api/song/{created.Id}",
            new UpdateSongRequest(otherArtist.Id, "Renamed", "https://www.youtube.com/watch?v=xyz", SongType.Ending, 2, Difficulty.Hard, 5, 45)));
        var delete = await admin.DeleteAsync($"/api/song/{created.Id}");
        var afterDelete = await admin.GetAsync($"/api/song/{created.Id}");

        fetched.SongTitle.Should().Be("Gurenge");
        fetched.Type.Should().Be(SongType.Opening);
        updated.SongTitle.Should().Be("Renamed");
        updated.Artist.Id.Should().Be(otherArtist.Id);
        updated.Type.Should().Be(SongType.Ending);
        updated.Difficulty.Should().Be(Difficulty.Hard);
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        afterDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [DockerFact]
    public async Task Song_ListByAnimeEntry_ReturnsOnlySongsOfThatEntry()
    {
        using var admin = await CreateAdminClientAsync();
        var anime = await SeedAnimeAsync(admin);
        var entryA = await SeedEntryAsync(admin, anime.Id, "A");
        var entryB = await SeedEntryAsync(admin, anime.Id, "B");
        var artist = await SeedArtistAsync(admin);
        await admin.PostAsJsonAsync("/api/song", NewSong(entryA.Id, artist.Id, "In A"));
        await admin.PostAsJsonAsync("/api/song", NewSong(entryB.Id, artist.Id, "In B"));

        var page = await ReadAsync<PagedResult<SongDto>>(await admin.GetAsync($"/api/song/by-anime-entry/{entryA.Id}"));

        page.TotalCount.Should().Be(1);
        page.Items.Should().ContainSingle(s => s.SongTitle == "In A");
    }

    [DockerFact]
    public async Task Tag_CreateUpdateDelete_FollowsHappyPath()
    {
        using var admin = await CreateAdminClientAsync();

        var created = await SeedTagAsync(admin, "action");
        var updated = await ReadAsync<TagDto>(await admin.PutAsJsonAsync($"/api/tag/{created.Id}", new CreateTagRequest("drama")));
        var listAfterUpdate = await ReadAsync<PagedResult<TagDto>>(await admin.GetAsync("/api/tag"));
        var delete = await admin.DeleteAsync($"/api/tag/{created.Id}");
        var listAfterDelete = await ReadAsync<PagedResult<TagDto>>(await admin.GetAsync("/api/tag"));

        updated.Name.Should().Be("drama");
        listAfterUpdate.Items.Should().ContainSingle(t => t.Name == "drama");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        listAfterDelete.TotalCount.Should().Be(0);
    }

    [DockerTheory]
    [InlineData("/api/anime")]
    [InlineData("/api/animeentry")]
    [InlineData("/api/artist")]
    [InlineData("/api/franchise")]
    [InlineData("/api/song")]
    [InlineData("/api/tag")]
    public async Task Delete_UnknownId_Returns404(string route)
    {
        using var admin = await CreateAdminClientAsync();

        var response = await admin.DeleteAsync($"{route}/{UnknownId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── Anime paging / filter / sorting smoke ────────────────────────────────

    [DockerFact]
    public async Task AnimeList_Paging_ReturnsPageAndTotalCountSortedByTitle()
    {
        using var admin = await CreateAdminClientAsync();
        foreach (var title in new[] { "Naruto", "Bleach", "One Piece" })
            await SeedAnimeAsync(admin, title);

        var first = await ReadAsync<PagedResult<AnimeDto>>(await admin.GetAsync("/api/anime?skipCount=0&maxResultCount=2"));
        var second = await ReadAsync<PagedResult<AnimeDto>>(await admin.GetAsync("/api/anime?skipCount=2&maxResultCount=2"));

        first.TotalCount.Should().Be(3);
        first.Items.Select(a => a.Title).Should().Equal("Bleach", "Naruto");
        second.TotalCount.Should().Be(3);
        second.Items.Select(a => a.Title).Should().Equal("One Piece");
    }

    [DockerFact]
    public async Task AnimeList_SortingTitleDesc_ReturnsDescendingOrder()
    {
        using var admin = await CreateAdminClientAsync();
        foreach (var title in new[] { "Naruto", "Bleach", "One Piece" })
            await SeedAnimeAsync(admin, title);

        var page = await ReadAsync<PagedResult<AnimeDto>>(await admin.GetAsync("/api/anime?sorting=title%20desc"));

        page.Items.Select(a => a.Title).Should().Equal("One Piece", "Naruto", "Bleach");
    }

    [DockerFact]
    public async Task AnimeList_FilterText_ReturnsOnlyMatchingTitles()
    {
        using var admin = await CreateAdminClientAsync();
        foreach (var title in new[] { "Naruto", "Bleach", "One Piece" })
            await SeedAnimeAsync(admin, title);

        var page = await ReadAsync<PagedResult<AnimeDto>>(await admin.GetAsync("/api/anime?filterText=Naru"));

        page.TotalCount.Should().Be(1);
        page.Items.Should().ContainSingle(a => a.Title == "Naruto");
    }

    [DockerFact]
    public async Task AnimeList_FranchiseFilter_ReturnsOnlyAnimeOfThatFranchise()
    {
        using var admin = await CreateAdminClientAsync();
        var franchise = await SeedFranchiseAsync(admin);
        await SeedAnimeAsync(admin, "In franchise", franchise.Id);
        await SeedAnimeAsync(admin, "Standalone");

        var page = await ReadAsync<PagedResult<AnimeDto>>(await admin.GetAsync($"/api/anime?franchiseId={franchise.Id}"));

        page.TotalCount.Should().Be(1);
        page.Items.Should().ContainSingle(a => a.Title == "In franchise");
    }
}
