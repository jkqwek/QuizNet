using QuizNet.Server.Network;

namespace QuizNet.Server.Models;

public class GameSession
{
    public string RoomCode { get; set; } = string.Empty;

    public Quiz Quiz { get; set; } = null!;

    public int CurrentQuestionIndex { get; set; } = 0;

    public Dictionary<Guid, PlayerGameState> Players { get; set; } = new();

    public Dictionary<Guid, ClientHandler> Connections { get; set; } = new();

    public CancellationTokenSource? QuestionTimer { get; set; }

    public SemaphoreSlim Gate { get; } = new(1, 1);

    public bool IsFinished { get; set; }
}