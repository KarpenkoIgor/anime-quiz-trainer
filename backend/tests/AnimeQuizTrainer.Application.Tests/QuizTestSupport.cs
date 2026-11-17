using AnimeQuizTrainer.Application.Interfaces;
using AnimeQuizTrainer.Domain.Entities;
using AnimeQuizTrainer.Infrastructure.Services;
using NSubstitute;

namespace AnimeQuizTrainer.Application.Tests;

/// <summary>Mocks + system under test for QuizService characterization tests.</summary>
internal sealed class QuizFixture
{
    public ISongRepository Songs { get; } = Substitute.For<ISongRepository>();
    public IProgressRepository Progress { get; } = Substitute.For<IProgressRepository>();
    public IUserRepository Users { get; } = Substitute.For<IUserRepository>();
    public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();

    public QuizService Sut { get; }

    public QuizFixture() => Sut = new QuizService(Songs, Progress, Users, Uow);

    public User GivenUser(long quizPosition = 0)
    {
        var user = new User { QuizPosition = quizPosition };
        Users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        return user;
    }

    public void GivenProgress(User user, params UserSongProgress[] records) =>
        Progress.GetAllByUserAsync(user.Id, Arg.Any<CancellationToken>())
            .Returns(records.AsEnumerable());

    public void GivenSongs(params Song[] songs) =>
        Songs.GetAllAsync(Arg.Any<CancellationToken>()).Returns(songs.AsEnumerable());
}

internal static class Builders
{
    public static Song Song(string title = "Song", double? startTiming = null, double chorusTiming = 60) => new()
    {
        SongTitle = title,
        StartTiming = startTiming,
        ChorusTiming = chorusTiming,
        Artist = new Artist { Name = "Artist" },
        AnimeEntry = new AnimeEntry { Title = "Entry", Anime = new Anime { Title = "Anime" } }
    };

    public static UserSongProgress Progress(
        Song song,
        long? nextShowPosition,
        double easeFactor = 2.5,
        int reviewCount = 0,
        int gapSize = 5) => new()
    {
        SongId = song.Id,
        Song = song,
        NextShowPosition = nextShowPosition,
        EaseFactor = easeFactor,
        ReviewCount = reviewCount,
        GapSize = gapSize
    };
}
