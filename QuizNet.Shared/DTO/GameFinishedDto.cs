namespace QuizNet.Shared.DTO;

public class GameFinishedDto
{
    public string RoomCode { get; set; } = string.Empty;
    public string QuizTitle { get; set; } = string.Empty;
    public List<PlayerResultDto> Results { get; set; } = new();
}