namespace QuizNet.Shared.DTO;

public class SubmitAnswerRequest
{
    public Guid QuestionId { get; set; }
    public int SelectedAnswerIndex { get; set; }
}