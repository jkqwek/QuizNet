namespace QuizNet.Shared.DTO;

public class QuestionDraftDto
{
    public string Text { get; set; } = string.Empty;

    public List<string> Answers { get; set; } = new();

    public int CorrectAnswerIndex { get; set; }

    public int TimeLimitSeconds { get; set; } = 30;
}