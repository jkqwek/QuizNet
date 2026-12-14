namespace QuizNet.Shared.DTO;

public class JoinRoomRequest
{
    public string PlayerName { get; set; } = string.Empty;

    public string RoomCode { get; set; } = string.Empty;
}