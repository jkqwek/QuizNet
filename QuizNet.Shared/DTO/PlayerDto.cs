using QuizNet.Shared.Enums;

namespace QuizNet.Shared.DTO;

public class PlayerDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsHost { get; set; }

    public PlayerStatus Status { get; set; }
}