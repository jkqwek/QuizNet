namespace QuizNet.Shared.Enums;

public enum MessageType
{
    Ping,
    Pong,
    CreateRoom,
    JoinRoom,
    LeaveRoom,
    StartGame,
    SubmitAnswer,
    GetStatistics,
    Connected,
    PlayerJoined,
    PlayerLeft,
    RoomUpdated,
    GameStarted,
    QuestionStarted,
    AnswerReceived,
    GameFinished,
    Statistics,
    Error
}
