namespace QuizNet.Shared.DTO;

public class RecentGameDto
{
    public string QuizTitle { get; set; } = string.Empty;
    public string RoomCode { get; set; } = string.Empty;
    public int Score { get; set; }
    public int CorrectAnswers { get; set; }
    public int Place { get; set; }
    public DateTime FinishedAtUtc { get; set; }
}