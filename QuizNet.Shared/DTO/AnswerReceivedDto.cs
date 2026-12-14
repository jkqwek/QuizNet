namespace QuizNet.Shared.DTO;

public class AnswerReceivedDto
{
    public bool Accepted { get; set; }
    public bool IsCorrect { get; set; }
    public int PointsAwarded { get; set; }
    public string Message { get; set; } = string.Empty;
}