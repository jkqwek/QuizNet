using Microsoft.Data.Sqlite;
using QuizNet.Shared.DTO;

namespace QuizNet.Server.Statistics;

public class StatisticsRepository
{
    private readonly string _databasePath;
    private readonly string _connectionString;

    public StatisticsRepository()
    {
        var applicationDataPath = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);

        var directoryPath = Path.Combine(applicationDataPath, "QuizNet");

        Directory.CreateDirectory(directoryPath);

        _databasePath = Path.Combine(directoryPath, "quiznet.db");

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath
        }.ToString();
    }

    public string DatabasePath => _databasePath;

    public async Task InitializeAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var command = connection.CreateCommand();

        command.CommandText =
            """
            CREATE TABLE IF NOT EXISTS Games
            (
                GameId TEXT PRIMARY KEY,
                RoomCode TEXT NOT NULL,
                QuizTitle TEXT NOT NULL,
                FinishedAtUtc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS GameResults
            (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                GameId TEXT NOT NULL,
                PlayerName TEXT NOT NULL COLLATE NOCASE,
                Score INTEGER NOT NULL,
                CorrectAnswers INTEGER NOT NULL,
                Place INTEGER NOT NULL,
                FOREIGN KEY (GameId) REFERENCES Games(GameId)
            );

            CREATE INDEX IF NOT EXISTS IX_GameResults_PlayerName
            ON GameResults(PlayerName);

            CREATE INDEX IF NOT EXISTS IX_Games_FinishedAtUtc
            ON Games(FinishedAtUtc);
            """;

        await command.ExecuteNonQueryAsync();
    }

    public async Task SaveGameAsync(
        string roomCode,
        string quizTitle,
        IReadOnlyCollection<PlayerResultDto> results)
    {
        if (results.Count == 0)
        {
            return;
        }

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();

        var gameId = Guid.NewGuid().ToString();
        var finishedAtUtc = DateTime.UtcNow.ToString("O");

        var gameCommand = connection.CreateCommand();
        gameCommand.Transaction = transaction;

        gameCommand.CommandText =
            """
            INSERT INTO Games
            (
                GameId,
                RoomCode,
                QuizTitle,
                FinishedAtUtc
            )
            VALUES
            (
                $gameId,
                $roomCode,
                $quizTitle,
                $finishedAtUtc
            );
            """;

        gameCommand.Parameters.AddWithValue("$gameId", gameId);
        gameCommand.Parameters.AddWithValue("$roomCode", roomCode);
        gameCommand.Parameters.AddWithValue("$quizTitle", quizTitle);
        gameCommand.Parameters.AddWithValue("$finishedAtUtc", finishedAtUtc);

        await gameCommand.ExecuteNonQueryAsync();

        foreach (var result in results)
        {
            var resultCommand = connection.CreateCommand();
            resultCommand.Transaction = transaction;

            resultCommand.CommandText =
                """
                INSERT INTO GameResults
                (
                    GameId,
                    PlayerName,
                    Score,
                    CorrectAnswers,
                    Place
                )
                VALUES
                (
                    $gameId,
                    $playerName,
                    $score,
                    $correctAnswers,
                    $place
                );
                """;

            resultCommand.Parameters.AddWithValue("$gameId", gameId);
            resultCommand.Parameters.AddWithValue("$playerName", result.PlayerName);
            resultCommand.Parameters.AddWithValue("$score", result.Score);
            resultCommand.Parameters.AddWithValue("$correctAnswers", result.CorrectAnswers);
            resultCommand.Parameters.AddWithValue("$place", result.Place);

            await resultCommand.ExecuteNonQueryAsync();
        }

        transaction.Commit();
    }

    public async Task<StatisticsResponseDto> GetStatisticsAsync(string playerName)
    {
        var statistics = new StatisticsResponseDto
        {
            PlayerName = playerName
        };

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var statisticsCommand = connection.CreateCommand();

        statisticsCommand.CommandText =
            """
            SELECT
                COUNT(*),
                COALESCE(SUM(CASE WHEN Place = 1 THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(Score), 0),
                COALESCE(AVG(Score), 0),
                COALESCE(MAX(Score), 0),
                COALESCE(SUM(CorrectAnswers), 0)
            FROM GameResults
            WHERE PlayerName = $playerName;
            """;

        statisticsCommand.Parameters.AddWithValue("$playerName", playerName);

        await using (var reader = await statisticsCommand.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                statistics.GamesPlayed = Convert.ToInt32(reader.GetInt64(0));
                statistics.Wins = Convert.ToInt32(reader.GetInt64(1));
                statistics.TotalScore = Convert.ToInt32(reader.GetInt64(2));
                statistics.AverageScore = reader.GetDouble(3);
                statistics.BestScore = Convert.ToInt32(reader.GetInt64(4));
                statistics.TotalCorrectAnswers = Convert.ToInt32(reader.GetInt64(5));
            }
        }

        var recentGamesCommand = connection.CreateCommand();

        recentGamesCommand.CommandText =
            """
            SELECT
                Games.QuizTitle,
                Games.RoomCode,
                GameResults.Score,
                GameResults.CorrectAnswers,
                GameResults.Place,
                Games.FinishedAtUtc
            FROM GameResults
            INNER JOIN Games ON Games.GameId = GameResults.GameId
            WHERE GameResults.PlayerName = $playerName
            ORDER BY Games.FinishedAtUtc DESC
            LIMIT 10;
            """;

        recentGamesCommand.Parameters.AddWithValue("$playerName", playerName);

        await using var recentReader = await recentGamesCommand.ExecuteReaderAsync();

        while (await recentReader.ReadAsync())
        {
            statistics.RecentGames.Add(new RecentGameDto
            {
                QuizTitle = recentReader.GetString(0),
                RoomCode = recentReader.GetString(1),
                Score = recentReader.GetInt32(2),
                CorrectAnswers = recentReader.GetInt32(3),
                Place = recentReader.GetInt32(4),
                FinishedAtUtc = DateTime.Parse(recentReader.GetString(5))
            });
        }

        return statistics;
    }
}