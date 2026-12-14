namespace QuizNet.Server.Models;

public class Quiz
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CreatorPlayerId { get; set; }

    public string Title { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<QuizQuestion> Questions { get; set; } = new();
}