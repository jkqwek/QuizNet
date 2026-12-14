namespace QuizNet.Shared.DTO;

public class QuizCreatedDto
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public int QuestionsCount { get; set; }
}