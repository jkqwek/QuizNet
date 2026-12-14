namespace QuizNet.Shared.DTO;

public class StatisticsResponseDto
{
    public string PlayerName { get; set; } = string.Empty;
    public int GamesPlayed { get; set; }
    public int Wins { get; set; }
    public int TotalScore { get; set; }
    public double AverageScore { get; set; }
    public int BestScore { get; set; }
    public int TotalCorrectAnswers { get; set; }
    public List<RecentGameDto> RecentGames { get; set; } = [];
}