using AnimeQuizTrainer.Application.DTOs.Quiz;
using AnimeQuizTrainer.Domain.Entities;
using AnimeQuizTrainer.Domain.Enums;
using AwesomeAssertions;
using NSubstitute;

namespace AnimeQuizTrainer.Application.Tests;

/// <summary>Characterization tests of QuizService.StartTestAsync (backend-refactor part 0).</summary>
public class QuizServiceStartTestTests
{
    private readonly QuizFixture _f = new();

    private void GivenFiltered(params Song[] songs) =>
        _f.Songs.GetFilteredAsync(default, default, default, default, Arg.Any<CancellationToken>())
            .ReturnsForAnyArgs(songs.AsEnumerable());

    [Fact]
    public async Task StartTest_Chorus_UsesChorusTiming()
    {
        GivenFiltered(Builders.Song(startTiming: 5, chorusTiming: 70));

        var response = await _f.Sut.StartTestAsync(new TestStartRequest(StartFrom: StartFrom.Chorus));

        response.Songs.Should().ContainSingle().Which.StartAtSeconds.Should().Be(70);
    }

    [Theory]
    [InlineData(12.5, 12.5)]
    [InlineData(null, 0)]
    public async Task StartTest_Beginning_UsesStartTimingOrZero(double? startTiming, double expected)
    {
        GivenFiltered(Builders.Song(startTiming: startTiming, chorusTiming: 70));

        var response = await _f.Sut.StartTestAsync(new TestStartRequest(StartFrom: StartFrom.Beginning));

        response.Songs.Should().ContainSingle().Which.StartAtSeconds.Should().Be(expected);
    }

    [Fact]
    public async Task StartTest_RandomWithoutStartTiming_UsesChorusTiming()
    {
        GivenFiltered(Builders.Song(startTiming: null, chorusTiming: 70));

        var response = await _f.Sut.StartTestAsync(new TestStartRequest(StartFrom: StartFrom.Random));

        response.Songs.Should().ContainSingle().Which.StartAtSeconds.Should().Be(70);
    }

    [Fact]
    public async Task StartTest_RandomWithStartTiming_ReturnsOneOfTheTwoValues()
    {
        // Randomness is not injectable (Random.Shared), so assert only the allowed set.
        GivenFiltered(Enumerable.Range(0, 30).Select(_ => Builders.Song(startTiming: 5, chorusTiming: 70)).ToArray());

        var response = await _f.Sut.StartTestAsync(new TestStartRequest(StartFrom: StartFrom.Random));

        response.Songs.Should().HaveCount(30);
        response.Songs.Should().OnlyContain(i => i.StartAtSeconds == 5 || i.StartAtSeconds == 70);
    }

    [Fact]
    public async Task StartTest_UnknownStartFrom_UsesZero()
    {
        GivenFiltered(Builders.Song(startTiming: 5, chorusTiming: 70));

        var response = await _f.Sut.StartTestAsync(new TestStartRequest(StartFrom: (StartFrom)99));

        response.Songs.Should().ContainSingle().Which.StartAtSeconds.Should().Be(0);
        response.StartFrom.Should().Be((StartFrom)99);
    }

    [Fact]
    public async Task StartTest_Filters_ArePassedToRepository()
    {
        GivenFiltered();
        var difficulties = new List<Difficulty> { Difficulty.Easy, Difficulty.VeryHard };
        var tagIds = new List<Guid> { Guid.NewGuid() };
        var songTypes = new List<SongType> { SongType.Ending };

        await _f.Sut.StartTestAsync(new TestStartRequest(
            Count: 7, Difficulties: difficulties, TagIds: tagIds, SongTypes: songTypes));

        await _f.Songs.Received(1).GetFilteredAsync(
            difficulties, tagIds, songTypes, 7, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StartTest_DefaultRequest_PassesNullFiltersAndDefaultCount()
    {
        GivenFiltered();

        await _f.Sut.StartTestAsync(new TestStartRequest());

        await _f.Songs.Received(1).GetFilteredAsync(
            null, null, null, 10, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StartTest_AnyRequest_EchoesStartFromAndSegmentSeconds()
    {
        GivenFiltered(Builders.Song());

        var response = await _f.Sut.StartTestAsync(
            new TestStartRequest(StartFrom: StartFrom.Chorus, SegmentSeconds: 45));

        response.StartFrom.Should().Be(StartFrom.Chorus);
        response.SegmentSeconds.Should().Be(45);
    }

    [Fact]
    public async Task StartTest_NoSongsMatch_ReturnsEmptyList()
    {
        GivenFiltered();

        var response = await _f.Sut.StartTestAsync(new TestStartRequest());

        response.Songs.Should().BeEmpty();
    }
}
