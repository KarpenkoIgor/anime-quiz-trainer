using AnimeQuizTrainer.Domain.Entities;
using AwesomeAssertions;

namespace AnimeQuizTrainer.Domain.Tests;

public class UserSongProgressTests
{
    [Fact]
    public void NewProgress_Defaults_MatchSpacedRepetitionStart()
    {
        var progress = new UserSongProgress();

        progress.EaseFactor.Should().BeApproximately(2.5, 1e-9);
        progress.GapSize.Should().Be(5);
        progress.NextShowPosition.Should().BeNull();
        progress.ReviewCount.Should().Be(0);
    }
}
