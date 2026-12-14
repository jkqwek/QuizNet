namespace QuizNet.Server.Models;

public class GameRoom
{
    public string Code { get; set; } = string.Empty;

    public Guid HostPlayerId { get; set; }

    public int MaxPlayers { get; set; } = 10;

    public List<Player> Players { get; set; } = new();

    public bool IsStarted { get; set; }
}