using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using Lazerboard.Data.Database.Entities;
using Lazerboard.Data.Database.Repositories.Interfaces;
using Lazerboard.Data.LazerboardEntities;
using Lazerboard.Data.OsuEntities.Enums;
using Lazerboard.Data.OsuEntities.OsuApiEntities;
using Lazerboard.ScoreFetcher.Calculations;
using Lazerboard.ScoreFetcher.Processing;

namespace Lazerboard.ScoreFetcher.Tests.ScoreFetcherTests;

[TestFixture]
public class ScoreProcessorTests
{
    private ScoreProcessor _scoreProcessor;
    private Mock<IScoreRepository> _scoreRepository;
    private Mock<ICalculator> _calculator;
    private Mock<ILogger<IScoreProcessor>> _logger;
    
    [SetUp]
    public void Setup()
    {
        _scoreRepository = new Mock<IScoreRepository>();
        _calculator = new Mock<ICalculator>();
        _logger = new Mock<ILogger<IScoreProcessor>>();
        _scoreProcessor = new ScoreProcessor(_scoreRepository.Object, _calculator.Object, _logger.Object);
    }
    
    [Test]
    public async Task CheckIfSignificantBulkAsync_RespectiveGroupExists()
    {
        // Arrange
        var score = new List<APIScore>
        {
            new APIScore
            {
                Id = 101,
                BeatmapId = 1,
                TotalScore = 10000,
                Mode = Mode.Osu,
                UserId = 101
            },
            new APIScore
            {
                Id = 102,
                BeatmapId = 1,
                TotalScore = 990000,
                Mode = Mode.Osu,
                UserId = 102
            },
            new APIScore
            {
                Id = 103,
                BeatmapId = 1,
                TotalScore = 1,
                Mode = Mode.Osu,
                UserId = 1
            }
        };
        
        var scores = new List<StrippedDownScore>();
        for (int i = 0; i < 100; i++)
        {
            scores.Add(new StrippedDownScore
            {
                Id = (ulong)i + 1,
                BeatmapId = 1,
                TotalScore = 1000000 - 1000 * i,
                Mode = Mode.Osu,
                UserId = i + 1
            });
        }

        _scoreRepository.Setup(r => r.GetStrippedBeatmapScoresAsync(It.IsAny<IList<int>>(), CancellationToken.None))
            .ReturnsAsync(scores);
        
        // Act
        var dict = await _scoreProcessor.CheckIfSignificantBulkAsync(score, CancellationToken.None);
        
        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(dict.Count, Is.EqualTo(3));
            Assert.IsFalse(dict[101]);
            Assert.IsTrue(dict[102]);
            Assert.IsFalse(dict[103]);
        });
    }
    
    [Test]
    public async Task CheckIfSignificantBulkAsync_SameScoresExist()
    {
        // Arrange
        var score = new List<APIScore>
        {
            new APIScore
            {
                Id = 1,
                BeatmapId = 1,
                TotalScore = 1000000,
                Mode = Mode.Osu,
                UserId = 1
            },
            new APIScore
            {
                Id = 2,
                BeatmapId = 1,
                TotalScore = 999000,
                Mode = Mode.Osu,
                UserId = 2
            },
            new APIScore
            {
                Id = 3,
                BeatmapId = 1,
                TotalScore = 998000,
                Mode = Mode.Osu,
                UserId = 3
            }
        };

        var scoreDtos = score.Select(s => new StrippedDownScore
        {
            Id = s.Id,
            BeatmapId = s.BeatmapId,
            TotalScore = s.TotalScore,
            Mode = s.Mode,
            UserId = s.UserId,
        }).ToList();
        
        var scores = new List<StrippedDownScore>();
        for (int i = 0; i < 100; i++)
        {
            scores.Add(new StrippedDownScore
            {
                Id = (ulong)i + 1,
                BeatmapId = 1,
                TotalScore = 1000000 - 1000 * i,
                Mode = Mode.Osu,
                UserId = i + 1
            });
        }
        scores.AddRange(scoreDtos);

        _scoreRepository.Setup(r => r.GetStrippedBeatmapScoresAsync(It.IsAny<IList<int>>(), CancellationToken.None))
            .ReturnsAsync(scores);
        
        // Act
        var dict = await _scoreProcessor.CheckIfSignificantBulkAsync(score, CancellationToken.None);
        
        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(dict.Count, Is.EqualTo(3));
            Assert.IsTrue(dict[1]);
            Assert.IsTrue(dict[2]);
            Assert.IsTrue(dict[3]);
        });
    }
    
    [Test]
    public async Task CheckIfSignificantBulkAsync_RespectiveGroupDoesntExist()
    {
        // Arrange
        var score = new List<APIScore>
        {
            new APIScore
            {
                Id = 51,
                BeatmapId = 1,
                TotalScore = 10000,
                Mode = Mode.Osu,
                UserId = 51
            },
            new APIScore
            {
                Id = 52,
                BeatmapId = 1,
                TotalScore = 990000,
                Mode = Mode.Osu,
                UserId = 52
            },
            new APIScore
            {
                Id = 53,
                BeatmapId = 1,
                TotalScore = 1,
                Mode = Mode.Osu,
                UserId = 1
            }
        };
        
        var scores = new List<StrippedDownScore>();

        _scoreRepository.Setup(r => r.GetStrippedBeatmapScoresAsync(It.IsAny<IList<int>>(), CancellationToken.None))
            .ReturnsAsync(scores);
        
        // Act
        var dict = await _scoreProcessor.CheckIfSignificantBulkAsync(score, CancellationToken.None);
        
        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(dict.Count, Is.EqualTo(3));
            foreach (var key in dict.Keys)
            {
                Assert.IsTrue(dict[key]);
            }
        });
    }
    
    [Test]
    public void CheckIfIsPersonalBest_NoScore_ReturnsTrue()
    {
        // Arrange
        var score = new APIScore
        {
            Id = 51,
            BeatmapId = 1,
            TotalScore = 10000,
            Mode = Mode.Osu,
            UserId = 50
        };
        
        var scores = new List<StrippedDownScore>();
        for (int i = 0; i < 49; i++)
        {
            scores.Add(new StrippedDownScore
            {
                Id = (ulong)i + 1,
                BeatmapId = 1,
                TotalScore = 1000000 - 1000 * i,
                UserId = i + 1
            });
        }
        
        // Assert
        Assert.IsTrue(_scoreProcessor.CheckIfIsPersonalBest(score, scores));
    }
    
    [Test]
    public void CheckIfIsPersonalBest_WorseScoreExists_ReturnsTrue()
    {
        // Arrange
        var score = new APIScore
        {
            Id = 51,
            BeatmapId = 1,
            TotalScore = 10000,
            Mode = Mode.Osu,
            UserId = 1
        };
        
        var scores = new List<StrippedDownScore>();
        for (int i = 0; i < 50; i++)
        {
            scores.Add(new StrippedDownScore
            {
                Id = (ulong)i + 1,
                BeatmapId = 1,
                TotalScore = 1000 * i,
                Mode = Mode.Osu,
                UserId = i + 1
            });
        }
        
        // Assert
        Assert.IsTrue(_scoreProcessor.CheckIfIsPersonalBest(score, scores));
    }
    
    [Test]
    public void CheckIfIsPersonalBest_BetterScoreExists_ReturnsFalse()
    {
        // Arrange
        var score = new APIScore
        {
            Id = 51,
            BeatmapId = 1,
            TotalScore = 10000,
            Mode = Mode.Osu,
            UserId = 1
        };
        
        var scores = new List<StrippedDownScore>();
        for (int i = 0; i < 50; i++)
        {
            scores.Add(new StrippedDownScore
            {
                Id = (ulong)i + 1,
                BeatmapId = 1,
                TotalScore = 1000000 - 1000 * i,
                Mode = Mode.Osu,
                UserId = i + 1
            });
        }
        
        // Assert
        Assert.IsFalse(_scoreProcessor.CheckIfIsPersonalBest(score, scores));
    }

    [Test]
    public void CheckIfIsPersonalBest_SameScoreExists_ReturnsTrue()
    {
        // Arrange
        var score = new APIScore
        {
            Id = 50,
            BeatmapId = 1,
            TotalScore = 10000,
            Mode = Mode.Osu,
            UserId = 50
        };

        var scoreDto = new StrippedDownScore
        {
            Id = score.Id,
            BeatmapId = score.BeatmapId,
            TotalScore = score.TotalScore,
            Mode = score.Mode,
            UserId = score.UserId
        };
        
        var scores = new List<StrippedDownScore>();
        for (int i = 0; i < 49; i++)
        {
            scores.Add(new StrippedDownScore
            {
                Id = (ulong)i + 1,
                BeatmapId = 1,
                TotalScore = 1000000 - 1000 * i,
                Mode = Mode.Osu,
                UserId = i + 1
            });
        }
        
        scores.Add(scoreDto);
        
        // Assert
        Assert.IsTrue(_scoreProcessor.CheckIfIsPersonalBest(score, scores));
    }
    
    [Test]
    public void CheckIfIsPersonalBest_SameScoreExistsButWorseComesFirst_ReturnsTrue()
    {
        // Arrange
        var score = new APIScore
        {
            Id = 50,
            BeatmapId = 1,
            TotalScore = 1000000,
            Mode = Mode.Osu,
            UserId = 2
        };

        var scoreDto = new StrippedDownScore
        {
            Id = score.Id,
            BeatmapId = score.BeatmapId,
            TotalScore = score.TotalScore,
            Mode = score.Mode,
            UserId = score.UserId
        };
        
        var scores = new List<StrippedDownScore>();
        for (int i = 0; i < 49; i++)
        {
            scores.Add(new StrippedDownScore
            {
                Id = (ulong)i + 1,
                BeatmapId = 1,
                TotalScore = 1000000 - 1000 * i,
                Mode = Mode.Osu,
                UserId = i + 1
            });
        }
        
        scores.Add(scoreDto);
        
        // Assert
        Assert.IsTrue(_scoreProcessor.CheckIfIsPersonalBest(score, scores));
    }
}