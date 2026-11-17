using AnimeQuizTrainer.Domain.Entities;
using AwesomeAssertions;
using NSubstitute;

namespace AnimeQuizTrainer.Application.Tests;

/// <summary>Characterization tests of QuizService.GetNextLearnAsync (backend-refactor part 0).</summary>
public class QuizServiceGetNextLearnTests
{
    private readonly QuizFixture _f = new();

    private async Task AssertSavedOnceAsync(User user)
    {
        _f.Users.Received(1).Update(user);
        await _f.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetNextLearn_UserNotFound_ReturnsNullWithoutSaving()
    {
        var result = await _f.Sut.GetNextLearnAsync(Guid.NewGuid());

        result.Should().BeNull();
        await _f.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetNextLearn_NextShowPositionEqualsQuizPosition_SongIsAvailable()
    {
        var user = _f.GivenUser(10);
        var song = Builders.Song("due");
        _f.GivenProgress(user, Builders.Progress(song, nextShowPosition: 10, reviewCount: 4));

        var result = await _f.Sut.GetNextLearnAsync(user.Id);

        result.Should().NotBeNull();
        result!.Song.SongTitle.Should().Be("due");
        result.IsNew.Should().BeFalse();
        result.ReviewCount.Should().Be(4);
        user.QuizPosition.Should().Be(11);
        await AssertSavedOnceAsync(user);
    }

    [Fact]
    public async Task GetNextLearn_NextShowPositionOneAboveQuizPosition_IsNotOverdueSoNewSongWins()
    {
        var user = _f.GivenUser(10);
        var onCooldown = Builders.Song("cooldown");
        var fresh = Builders.Song("fresh");
        _f.GivenProgress(user, Builders.Progress(onCooldown, nextShowPosition: 11));
        _f.GivenSongs(onCooldown, fresh);

        var result = await _f.Sut.GetNextLearnAsync(user.Id);

        result!.Song.SongTitle.Should().Be("fresh");
        result.IsNew.Should().BeTrue();
    }

    [Fact]
    public async Task GetNextLearn_NullNextShowPosition_IsNotOverdue()
    {
        var user = _f.GivenUser(10);
        var neverReviewed = Builders.Song("never");
        var fresh = Builders.Song("fresh");
        _f.GivenProgress(user, Builders.Progress(neverReviewed, nextShowPosition: null));
        _f.GivenSongs(neverReviewed, fresh);

        var result = await _f.Sut.GetNextLearnAsync(user.Id);

        result!.Song.SongTitle.Should().Be("fresh");
        result.IsNew.Should().BeTrue();
    }

    [Fact]
    public async Task GetNextLearn_SeveralOverdue_ChoosesLowestEaseFactor()
    {
        var user = _f.GivenUser(10);
        var easy = Builders.Song("easy");
        var hardest = Builders.Song("hardest");
        var middle = Builders.Song("middle");
        _f.GivenProgress(user,
            Builders.Progress(easy, 0, easeFactor: 3.0),
            Builders.Progress(hardest, 5, easeFactor: 1.3),
            Builders.Progress(middle, 10, easeFactor: 2.0));

        var result = await _f.Sut.GetNextLearnAsync(user.Id);

        result!.Song.SongTitle.Should().Be("hardest");
        result.IsNew.Should().BeFalse();
    }

    [Fact]
    public async Task GetNextLearn_OverdueExists_NewSongsAreNotConsulted()
    {
        var user = _f.GivenUser(10);
        var due = Builders.Song("due");
        _f.GivenProgress(user, Builders.Progress(due, 0));

        await _f.Sut.GetNextLearnAsync(user.Id);

        await _f.Songs.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetNextLearn_NoOverdue_ReturnsFirstSongWithoutProgressAsNew()
    {
        var user = _f.GivenUser(0);
        var tracked = Builders.Song("tracked");
        var first = Builders.Song("first-new");
        var second = Builders.Song("second-new");
        _f.GivenProgress(user, Builders.Progress(tracked, nextShowPosition: 100));
        _f.GivenSongs(tracked, first, second);

        var result = await _f.Sut.GetNextLearnAsync(user.Id);

        result!.Song.SongTitle.Should().Be("first-new");
        result.IsNew.Should().BeTrue();
        result.ReviewCount.Should().Be(0);
        user.QuizPosition.Should().Be(1);
        await AssertSavedOnceAsync(user);
    }

    [Fact]
    public async Task GetNextLearn_AllOnCooldown_PicksSmallestNextShowPosition()
    {
        var user = _f.GivenUser(0);
        var later = Builders.Song("later");
        var sooner = Builders.Song("sooner");
        _f.GivenProgress(user,
            Builders.Progress(later, 50, easeFactor: 1.3),
            Builders.Progress(sooner, 20, easeFactor: 4.0, reviewCount: 7));
        _f.GivenSongs(later, sooner);

        var result = await _f.Sut.GetNextLearnAsync(user.Id);

        result!.Song.SongTitle.Should().Be("sooner");
        result.IsNew.Should().BeFalse();
        result.ReviewCount.Should().Be(7);
        user.QuizPosition.Should().Be(1);
        await AssertSavedOnceAsync(user);
    }

    [Fact]
    public async Task GetNextLearn_FallbackTiesOnNextShowPosition_PicksLowestEaseFactor()
    {
        var user = _f.GivenUser(0);
        var highEf = Builders.Song("high-ef");
        var lowEf = Builders.Song("low-ef");
        _f.GivenProgress(user,
            Builders.Progress(highEf, 30, easeFactor: 3.0),
            Builders.Progress(lowEf, 30, easeFactor: 1.5));
        _f.GivenSongs(highEf, lowEf);

        var result = await _f.Sut.GetNextLearnAsync(user.Id);

        result!.Song.SongTitle.Should().Be("low-ef");
    }

    [Fact]
    public async Task GetNextLearn_FallbackWithNullNextShowPosition_NullSortsFirst()
    {
        // Pinned as-is: OrderBy puts null before any value, so a never-reviewed tracked
        // record wins over one with an earlier real position. A later part may change this.
        var user = _f.GivenUser(0);
        var withPosition = Builders.Song("with-position");
        var withNull = Builders.Song("with-null");
        _f.GivenProgress(user,
            Builders.Progress(withPosition, 5),
            Builders.Progress(withNull, null));
        _f.GivenSongs(withPosition, withNull);

        var result = await _f.Sut.GetNextLearnAsync(user.Id);

        result!.Song.SongTitle.Should().Be("with-null");
    }

    [Fact]
    public async Task GetNextLearn_NoProgressAndNoSongs_ReturnsNullWithoutChangingPositionOrSaving()
    {
        var user = _f.GivenUser(7);
        _f.GivenProgress(user);
        _f.GivenSongs();

        var result = await _f.Sut.GetNextLearnAsync(user.Id);

        result.Should().BeNull();
        user.QuizPosition.Should().Be(7);
        _f.Users.DidNotReceive().Update(Arg.Any<User>());
        await _f.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
