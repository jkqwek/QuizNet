namespace QuizNet.Shared.DTO;

public class PlayerResultDto
{
    public Guid PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public int Score { get; set; }
    public int CorrectAnswers { get; set; }
    public int Place { get; set; }
}