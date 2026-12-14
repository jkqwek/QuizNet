namespace QuizNet.Server.Models;

public class QuizQuestion
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Text { get; set; } = string.Empty;

    public List<string> Answers { get; set; } = new();

    public int CorrectAnswerIndex { get; set; }

    public int TimeLimitSeconds { get; set; } = 30;
}