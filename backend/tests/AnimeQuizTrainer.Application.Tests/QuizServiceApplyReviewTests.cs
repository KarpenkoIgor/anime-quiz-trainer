using AnimeQuizTrainer.Application.DTOs.Quiz;
using AnimeQuizTrainer.Domain.Entities;
using AnimeQuizTrainer.Domain.Enums;
using AwesomeAssertions;
using NSubstitute;

namespace AnimeQuizTrainer.Application.Tests;

/// <summary>
/// Characterization tests of the private ApplyReview, exercised via SubmitReviewAsync.
/// They pin CURRENT behavior (backend-refactor part 0).
/// </summary>
public class QuizServiceApplyReviewTests
{
    private const double Eps = 1e-9;

    private readonly QuizFixture _f = new();

    private async Task<(UserSongProgress Record, ReviewResponse Response)> ReviewAsync(
        ReviewQuality quality, int totalSongs, double easeFactor = 2.5,
        int reviewCount = 0, long quizPosition = 0, int startGapSize = 5)
    {
        var user = _f.GivenUser(quizPosition);
        var record = new UserSongProgress
        {
            UserId = user.Id, SongId = Guid.NewGuid(), EaseFactor = easeFactor, ReviewCount = reviewCount,
            GapSize = startGapSize
        };
        _f.Progress.GetAsync(user.Id, record.SongId, Arg.Any<CancellationToken>()).Returns(record);
        _f.Songs.CountAsync(Arg.Any<CancellationToken>()).Returns(totalSongs);

        var response = await _f.Sut.SubmitReviewAsync(user.Id, new ReviewRequest(record.SongId, quality));
        return (record, response);
    }

    // Forgot: gap = max(3, (int)(N * 0.05)); EF = max(1.3, EF - 0.30)
    [Theory]
    [InlineData(0, 3)]
    [InlineData(79, 3)]
    [InlineData(80, 4)]
    [InlineData(200, 10)]
    public async Task SubmitReview_Forgot_GapIsMaxOf3AndFivePercentOfTotal(int total, int expectedGap)
    {
        var (record, response) = await ReviewAsync(ReviewQuality.Forgot, total);

        record.GapSize.Should().Be(expectedGap);
        response.NewGapSize.Should().Be(expectedGap);
    }

    [Theory]
    [InlineData(2.5, 2.2)]
    [InlineData(1.6, 1.3)]
    [InlineData(1.3, 1.3)]
    [InlineData(1.0, 1.3)]
    public async Task SubmitReview_Forgot_EaseFactorDropsBy030WithFloorOf13(double ef, double expected)
    {
        var (record, _) = await ReviewAsync(ReviewQuality.Forgot, 100, ef);

        record.EaseFactor.Should().BeApproximately(expected, Eps);
    }

    // Hard: gap = max(5, (int)(N * 0.12 * EF)) using the OLD EF; EF = max(1.3, EF - 0.15)
    [Theory]
    [InlineData(0, 2.5, 5)]
    [InlineData(16, 2.5, 5)]
    [InlineData(20, 2.5, 6)]
    [InlineData(100, 1.4, 16)] // old EF 1.4 -> 16.8 -> 16 (new EF 1.3 would give 15)
    public async Task SubmitReview_Hard_GapUsesOldEaseFactor(int total, double ef, int expectedGap)
    {
        var (record, _) = await ReviewAsync(ReviewQuality.Hard, total, ef);

        record.GapSize.Should().Be(expectedGap);
    }

    [Theory]
    [InlineData(2.5, 2.35)]
    [InlineData(1.4, 1.3)]
    [InlineData(1.3, 1.3)]
    public async Task SubmitReview_Hard_EaseFactorDropsBy015WithFloorOf13(double ef, double expected)
    {
        var (record, _) = await ReviewAsync(ReviewQuality.Hard, 100, ef);

        record.EaseFactor.Should().BeApproximately(expected, Eps);
    }

    // Medium: gap = max(10, (int)(N * 0.20 * EF)); EF unchanged
    [Theory]
    [InlineData(0, 2.5, 10)]
    [InlineData(20, 2.5, 10)]
    [InlineData(100, 2.5, 50)]
    public async Task SubmitReview_Medium_GapIsMaxOf10AndTwentyPercentTimesEf(int total, double ef, int expectedGap)
    {
        var (record, _) = await ReviewAsync(ReviewQuality.Medium, total, ef);

        record.GapSize.Should().Be(expectedGap);
    }

    [Theory]
    [InlineData(1.3)]
    [InlineData(2.5)]
    [InlineData(4.0)]
    public async Task SubmitReview_Medium_EaseFactorUnchanged(double ef)
    {
        var (record, _) = await ReviewAsync(ReviewQuality.Medium, 100, ef);

        record.EaseFactor.Should().BeApproximately(ef, Eps);
    }

    // Easy: gap = max(20, (int)(N * 0.50 * EF)) using the OLD EF; EF = min(4.0, EF + 0.10)
    [Theory]
    [InlineData(0, 2.5, 20)]
    [InlineData(100, 1.3, 65)]
    [InlineData(100, 3.95, 197)] // old EF 3.95 -> 197.5 -> 197 (new EF 4.0 would give 200)
    public async Task SubmitReview_Easy_GapUsesOldEaseFactor(int total, double ef, int expectedGap)
    {
        var (record, _) = await ReviewAsync(ReviewQuality.Easy, total, ef);

        record.GapSize.Should().Be(expectedGap);
    }

    [Theory]
    [InlineData(2.5, 2.6)]
    [InlineData(3.9, 4.0)]
    [InlineData(3.95, 4.0)]
    [InlineData(4.0, 4.0)]
    public async Task SubmitReview_Easy_EaseFactorGrowsBy010WithCapOf4(double ef, double expected)
    {
        var (record, _) = await ReviewAsync(ReviewQuality.Easy, 100, ef);

        record.EaseFactor.Should().BeApproximately(expected, Eps);
    }

    [Fact]
    public async Task SubmitReview_UnknownQuality_KeepsGapAndEaseFactorButIncrementsReviewCount()
    {
        // Pinned as-is: the switch in ApplyReview has no default branch, so the starting gap is kept.
        var (record, response) = await ReviewAsync((ReviewQuality)99, 100, easeFactor: 2.0, reviewCount: 3, startGapSize: 7);

        record.GapSize.Should().Be(7); // unchanged start value
        record.EaseFactor.Should().BeApproximately(2.0, Eps);
        record.ReviewCount.Should().Be(4);
        response.NewGapSize.Should().Be(7);
    }

    [Theory]
    [InlineData(ReviewQuality.Forgot, 0, 1)]
    [InlineData(ReviewQuality.Forgot, 5, 6)]
    [InlineData(ReviewQuality.Hard, 0, 1)]
    [InlineData(ReviewQuality.Hard, 5, 6)]
    [InlineData(ReviewQuality.Medium, 0, 1)]
    [InlineData(ReviewQuality.Medium, 5, 6)]
    [InlineData(ReviewQuality.Easy, 0, 1)]
    [InlineData(ReviewQuality.Easy, 5, 6)]
    public async Task SubmitReview_AnyQuality_IncrementsReviewCountByOne(ReviewQuality quality, int before, int after)
    {
        var (record, _) = await ReviewAsync(quality, 100, reviewCount: before);

        record.ReviewCount.Should().Be(after);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(100L)]
    [InlineData(long.MaxValue - 1000)]
    public async Task SubmitReview_AnyPosition_NextShowPositionIsQuizPositionPlusGap(long position)
    {
        // Medium, N=100, EF=2.5 -> gap 50
        var (record, response) = await ReviewAsync(ReviewQuality.Medium, 100, quizPosition: position);

        record.NextShowPosition.Should().Be(position + 50);
        response.NextShowPosition.Should().Be(position + 50);
    }

    // Forgot N=200 -> gap 10; Hard N=100, EF=2.5 -> gap 30
    [Theory]
    [InlineData(ReviewQuality.Forgot, 200, 10L, 10, 20L)]
    [InlineData(ReviewQuality.Hard, 100, 7L, 30, 37L)]
    public async Task SubmitReview_ForgotOrHard_ResponseCarriesGapAndNextShowPosition(
        ReviewQuality quality, int total, long position, int expectedGap, long expectedNext)
    {
        var (record, response) = await ReviewAsync(quality, total, quizPosition: position);

        response.NewGapSize.Should().Be(expectedGap);
        response.NextShowPosition.Should().Be(expectedNext);
        record.NextShowPosition.Should().Be(expectedNext);
    }

    [Fact]
    public async Task SubmitReview_NoExistingRecord_CreatesRecordWithDefaultsAddsItAndSaves()
    {
        var user = _f.GivenUser();
        var songId = Guid.NewGuid();
        _f.Progress.GetAsync(user.Id, songId, Arg.Any<CancellationToken>()).Returns((UserSongProgress?)null);
        _f.Songs.CountAsync(Arg.Any<CancellationToken>()).Returns(100);

        var response = await _f.Sut.SubmitReviewAsync(user.Id, new ReviewRequest(songId, ReviewQuality.Medium));

        await _f.Progress.Received(1).AddAsync(
            Arg.Is<UserSongProgress>(r => r.UserId == user.Id && r.SongId == songId
                                          && r.EaseFactor == 2.5 && r.ReviewCount == 1 && r.GapSize == 50),
            Arg.Any<CancellationToken>());
        await _f.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        response.SongId.Should().Be(songId);
        response.NewGapSize.Should().Be(50);
    }

    [Fact]
    public async Task SubmitReview_NewRecordWithEasy_StartingDefaultsAreOverwrittenByApplyReview()
    {
        // A new record starts with Gap 5 / EF 2.5; Easy at N=0 turns it into gap 20 / EF 2.6.
        var user = _f.GivenUser();
        var songId = Guid.NewGuid();
        _f.Progress.GetAsync(user.Id, songId, Arg.Any<CancellationToken>()).Returns((UserSongProgress?)null);
        _f.Songs.CountAsync(Arg.Any<CancellationToken>()).Returns(0);

        await _f.Sut.SubmitReviewAsync(user.Id, new ReviewRequest(songId, ReviewQuality.Easy));

        await _f.Progress.Received(1).AddAsync(
            Arg.Is<UserSongProgress>(r => r.GapSize == 20 && Math.Abs(r.EaseFactor - 2.6) < Eps),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitReview_UserNotFound_ThrowsInvalidOperationAfterAddAndBeforeSave()
    {
        // Pinned as-is: a later part of the refactor replaces this with a domain-specific error.
        // Note the record is already passed to AddAsync before the user check.
        var userId = Guid.NewGuid();
        var songId = Guid.NewGuid();
        _f.Progress.GetAsync(userId, songId, Arg.Any<CancellationToken>()).Returns((UserSongProgress?)null);
        _f.Users.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns((User?)null);

        var act = () => _f.Sut.SubmitReviewAsync(userId, new ReviewRequest(songId, ReviewQuality.Easy));

        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("User not found.");
        await _f.Progress.Received(1).AddAsync(Arg.Any<UserSongProgress>(), Arg.Any<CancellationToken>());
        await _f.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitReview_ExistingRecord_DoesNotAddAndSavesOnce()
    {
        var user = _f.GivenUser();
        var record = new UserSongProgress { UserId = user.Id, SongId = Guid.NewGuid() };
        _f.Progress.GetAsync(user.Id, record.SongId, Arg.Any<CancellationToken>()).Returns(record);

        await _f.Sut.SubmitReviewAsync(user.Id, new ReviewRequest(record.SongId, ReviewQuality.Hard));

        await _f.Progress.DidNotReceive().AddAsync(Arg.Any<UserSongProgress>(), Arg.Any<CancellationToken>());
        await _f.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
