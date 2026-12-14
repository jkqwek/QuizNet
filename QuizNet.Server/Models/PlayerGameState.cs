namespace QuizNet.Server.Models;

public class PlayerGameState
{
    public Guid PlayerId { get; set; }

    public string PlayerName { get; set; } = string.Empty;

    public int Score { get; set; }

    public int CorrectAnswers { get; set; }

    public bool HasAnsweredCurrentQuestion { get; set; }
}