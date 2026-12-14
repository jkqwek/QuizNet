namespace QuizNet.Shared.DTO;

public class RoomDto
{
    public string Code { get; set; } = string.Empty;

    public Guid HostPlayerId { get; set; }

    public int MaxPlayers { get; set; }

    public List<PlayerDto> Players { get; set; } = new();

    public int PlayersCount => Players.Count;
}