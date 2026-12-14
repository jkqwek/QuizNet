using QuizNet.Server.Network;
using QuizNet.Shared.Enums;

namespace QuizNet.Server.Models;

public class Player
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsHost { get; set; }

    public PlayerStatus Status { get; set; } = PlayerStatus.Connected;

    public ClientHandler Connection { get; set; } = null!;
}
