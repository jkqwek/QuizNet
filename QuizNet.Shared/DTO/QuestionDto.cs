namespace QuizNet.Shared.DTO;

public class QuestionDto
{
    public int Id { get; set; }

    public string Text { get; set; } = "";

    public List<AnswerDto> Answers { get; set; } = new();

    public int DurationSeconds { get; set; }
}