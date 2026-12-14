namespace QuizNet.Shared.DTO;

public class GameStartedDto
{
    public string RoomCode { get; set; } = string.Empty;
    public string QuizTitle { get; set; } = string.Empty;
    public int QuestionsCount { get; set; }
}
