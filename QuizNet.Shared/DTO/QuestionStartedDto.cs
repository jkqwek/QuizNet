namespace QuizNet.Shared.DTO;

public class QuestionStartedDto
{
    public Guid QuestionId { get; set; }
    public int QuestionNumber { get; set; }
    public int TotalQuestions { get; set; }
    public string Text { get; set; } = string.Empty;
    public List<string> Answers { get; set; } = new();
    public int TimeLimitSeconds { get; set; }
}