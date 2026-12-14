namespace QuizNet.Shared.DTO;

public class CreateQuizRequest
{
    public string Title { get; set; } = string.Empty;

    public List<QuestionDraftDto> Questions { get; set; } = new();
}