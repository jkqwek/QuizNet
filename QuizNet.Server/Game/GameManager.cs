using System.Net.Sockets;
using System.Text.Json;
using QuizNet.Server.Models;
using QuizNet.Server.Network;
using QuizNet.Server.Statistics;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;
using QuizNet.Shared.Messages;

namespace QuizNet.Server.Game;

public class GameManager
{
    private const int PointsPerCorrectAnswer = 100;

    private readonly RoomManager _roomManager;
    private readonly QuizManager _quizManager;
    private readonly StatisticsRepository _statisticsRepository;

    private readonly object _sessionsLock = new();

    private readonly Dictionary<string, GameSession> _sessions = new();

    public GameManager(
        RoomManager roomManager,
        QuizManager quizManager,
        StatisticsRepository statisticsRepository)
    {
        _roomManager = roomManager;
        _quizManager = quizManager;
        _statisticsRepository = statisticsRepository;
    }

    public async Task StartGameAsync(
        ClientHandler client,
        StartGameRequest? request)
    {
        if (request == null)
        {
            await SendErrorAsync(client, "Некорректный запрос запуска игры");
            return;
        }

        if (!_roomManager.TryGetRoomForPlayer(
            client.Id,
            out GameRoom? room,
            out Player? player))
        {
            await SendErrorAsync(client, "Вы не состоите в комнате");
            return;
        }

        if (player == null || !player.IsHost)
        {
            await SendErrorAsync(
                client,
                "Только организатор может запустить игру"
            );
            return;
        }

        Quiz? quiz = _quizManager.GetQuiz(request.QuizId);

        if (quiz == null)
        {
            await SendErrorAsync(client, "Викторина не найдена");
            return;
        }

        if (quiz.CreatorPlayerId != client.Id)
        {
            await SendErrorAsync(
                client,
                "Вы можете запустить только собственную викторину"
            );
            return;
        }

        if (quiz.Questions.Count == 0)
        {
            await SendErrorAsync(client, "В викторине нет вопросов");
            return;
        }

        if (!_roomManager.TryStartRoom(
            client.Id,
            out GameRoom? startedRoom,
            out string error))
        {
            await SendErrorAsync(client, error);
            return;
        }

        if (startedRoom == null)
        {
            await SendErrorAsync(client, "Не удалось получить данные комнаты");
            return;
        }

        var session = new GameSession
        {
            RoomCode = startedRoom.Code,
            Quiz = quiz,
            CurrentQuestionIndex = 0,
            Players = startedRoom.Players.ToDictionary(
                p => p.Id,
                p => new PlayerGameState
                {
                    PlayerId = p.Id,
                    PlayerName = p.Name
                }
            ),
            Connections = startedRoom.Players.ToDictionary(
                p => p.Id,
                p => p.Connection
            )
        };

        lock (_sessionsLock)
        {
            _sessions.Add(session.RoomCode, session);
        }

        var startedDto = new GameStartedDto
        {
            RoomCode = session.RoomCode,
            QuizTitle = quiz.Title,
            QuestionsCount = quiz.Questions.Count
        };

        await BroadcastAsync(
            session,
            MessageType.GameStarted,
            startedDto
        );

        Console.WriteLine(
            $"Игра началась: {quiz.Title} | Комната: {session.RoomCode}"
        );

        await StartQuestionAsync(session);
    }

    public async Task SubmitAnswerAsync(
        ClientHandler client,
        SubmitAnswerRequest? request)
    {
        if (request == null)
        {
            await SendErrorAsync(client, "Некорректный ответ");
            return;
        }

        GameSession? session = FindSessionForPlayer(client.Id);

        if (session == null)
        {
            await SendErrorAsync(client, "Активная игра не найдена");
            return;
        }

        AnswerReceivedDto result;
        bool allAnswered = false;
        int questionIndex;

        await session.Gate.WaitAsync();

        try
        {
            if (session.IsFinished)
            {
                result = RejectedAnswer("Игра уже завершена");
                questionIndex = -1;
            }
            else
            {
                questionIndex = session.CurrentQuestionIndex;

                QuizQuestion question =
                    session.Quiz.Questions[questionIndex];

                if (!session.Players.TryGetValue(
                    client.Id,
                    out PlayerGameState? player))
                {
                    result = RejectedAnswer("Вы не участвуете в этой игре");
                }
                else if (request.QuestionId != question.Id)
                {
                    result = RejectedAnswer(
                        "Ответ относится не к текущему вопросу"
                    );
                }
                else if (player.HasAnsweredCurrentQuestion)
                {
                    result = RejectedAnswer(
                        "Вы уже ответили на этот вопрос"
                    );
                }
                else if (
                    request.SelectedAnswerIndex < 0 ||
                    request.SelectedAnswerIndex >= question.Answers.Count)
                {
                    result = RejectedAnswer("Выбранного варианта не существует");
                }
                else
                {
                    bool isCorrect =
                        request.SelectedAnswerIndex ==
                        question.CorrectAnswerIndex;

                    player.HasAnsweredCurrentQuestion = true;

                    if (isCorrect)
                    {
                        player.Score += PointsPerCorrectAnswer;
                        player.CorrectAnswers++;
                    }

                    result = new AnswerReceivedDto
                    {
                        Accepted = true,
                        IsCorrect = isCorrect,
                        PointsAwarded = isCorrect
                            ? PointsPerCorrectAnswer
                            : 0,
                        Message = isCorrect
                            ? "Правильный ответ"
                            : "Неправильный ответ"
                    };

                    allAnswered = session.Players.Values.All(
                        p => p.HasAnsweredCurrentQuestion
                    );

                    if (allAnswered)
                        session.QuestionTimer?.Cancel();
                }
            }
        }
        finally
        {
            session.Gate.Release();
        }

        await SendAsync(
            client,
            MessageType.AnswerReceived,
            result
        );

        if (allAnswered)
            await AdvanceQuestionAsync(session, questionIndex);
    }

    public async Task HandlePlayerDisconnectedAsync(Guid playerId)
    {
        GameSession? session = FindSessionForPlayer(playerId);

        if (session == null)
            return;

        bool allAnswered = false;
        int questionIndex = -1;

        await session.Gate.WaitAsync();

        try
        {
            if (session.IsFinished)
                return;

            if (!session.Players.TryGetValue(
                playerId,
                out PlayerGameState? player))
            {
                return;
            }

            if (player.HasAnsweredCurrentQuestion)
                return;

            player.HasAnsweredCurrentQuestion = true;

            questionIndex = session.CurrentQuestionIndex;

            allAnswered = session.Players.Values.All(
                p => p.HasAnsweredCurrentQuestion
            );

            if (allAnswered)
                session.QuestionTimer?.Cancel();
        }
        finally
        {
            session.Gate.Release();
        }

        Console.WriteLine(
            $"Игрок отключился во время игры: {playerId} | " +
            $"Комната: {session.RoomCode}"
        );

        if (allAnswered)
            await AdvanceQuestionAsync(session, questionIndex);
    }

    private async Task StartQuestionAsync(GameSession session)
    {
        QuestionStartedDto questionDto;
        CancellationTokenSource timer;
        int questionIndex;

        await session.Gate.WaitAsync();

        try
        {
            if (session.IsFinished)
                return;

            questionIndex = session.CurrentQuestionIndex;

            QuizQuestion question =
                session.Quiz.Questions[questionIndex];

            timer = new CancellationTokenSource();

            session.QuestionTimer = timer;

            questionDto = new QuestionStartedDto
            {
                QuestionId = question.Id,
                QuestionNumber = questionIndex + 1,
                TotalQuestions = session.Quiz.Questions.Count,
                Text = question.Text,
                Answers = question.Answers.ToList(),
                TimeLimitSeconds = question.TimeLimitSeconds
            };
        }
        finally
        {
            session.Gate.Release();
        }

        await BroadcastAsync(
            session,
            MessageType.QuestionStarted,
            questionDto
        );

        _ = RunQuestionTimerAsync(
            session,
            questionIndex,
            questionDto.TimeLimitSeconds,
            timer.Token
        );
    }

    private async Task RunQuestionTimerAsync(
        GameSession session,
        int questionIndex,
        int timeLimitSeconds,
        CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(
                TimeSpan.FromSeconds(timeLimitSeconds),
                cancellationToken
            );

            await AdvanceQuestionAsync(session, questionIndex);
        }
        catch (OperationCanceledException)
        {
            // Таймер отменён, потому что все участники ответили
        }
    }

    private async Task AdvanceQuestionAsync(
        GameSession session,
        int expectedQuestionIndex)
    {
        bool finished = false;

        await session.Gate.WaitAsync();

        try
        {
            if (session.IsFinished ||
                session.CurrentQuestionIndex != expectedQuestionIndex)
            {
                return;
            }

            session.QuestionTimer?.Cancel();
            session.QuestionTimer?.Dispose();
            session.QuestionTimer = null;

            if (session.CurrentQuestionIndex + 1 >=
                session.Quiz.Questions.Count)
            {
                session.IsFinished = true;
                finished = true;
            }
            else
            {
                session.CurrentQuestionIndex++;

                foreach (PlayerGameState player in session.Players.Values)
                    player.HasAnsweredCurrentQuestion = false;
            }
        }
        finally
        {
            session.Gate.Release();
        }

        if (finished)
        {
            await FinishGameAsync(session);
        }
        else
        {
            await StartQuestionAsync(session);
        }
    }

    private async Task FinishGameAsync(GameSession session)
    {
        List<PlayerResultDto> results;

        await session.Gate.WaitAsync();

        try
        {
            results = new List<PlayerResultDto>();

            var orderedPlayers = session.Players.Values
                .OrderByDescending(p => p.Score)
                .ThenByDescending(p => p.CorrectAnswers)
                .ToList();

            int currentPlace = 0;

            for (int i = 0; i < orderedPlayers.Count; i++)
            {
                PlayerGameState player = orderedPlayers[i];

                if (i == 0 ||
                    player.Score != orderedPlayers[i - 1].Score ||
                    player.CorrectAnswers != orderedPlayers[i - 1].CorrectAnswers)
                {
                    currentPlace = i + 1;
                }

                results.Add(new PlayerResultDto
                {
                    PlayerId = player.PlayerId,
                    PlayerName = player.PlayerName,
                    Score = player.Score,
                    CorrectAnswers = player.CorrectAnswers,
                    Place = currentPlace
                });
            }
        }
        finally
        {
            session.Gate.Release();
        }

        try
        {
            await _statisticsRepository.SaveGameAsync(
                session.RoomCode,
                session.Quiz.Title,
                results
            );

            Console.WriteLine(
                $"Статистика сохранена: {session.Quiz.Title} | " +
                $"Комната: {session.RoomCode}"
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"Ошибка сохранения статистики: {ex.Message}"
            );
        }

        var finishedDto = new GameFinishedDto
        {
            RoomCode = session.RoomCode,
            QuizTitle = session.Quiz.Title,
            Results = results
        };

        lock (_sessionsLock)
        {
            _sessions.Remove(session.RoomCode);
        }

        await BroadcastAsync(
            session,
            MessageType.GameFinished,
            finishedDto
        );

        Console.WriteLine(
            $"Игра завершена: {session.Quiz.Title} | " +
            $"Комната: {session.RoomCode}"
        );
    }

    private GameSession? FindSessionForPlayer(Guid playerId)
    {
        lock (_sessionsLock)
        {
            return _sessions.Values.FirstOrDefault(
                session => session.Players.ContainsKey(playerId)
            );
        }
    }

    private static async Task BroadcastAsync<T>(
        GameSession session,
        MessageType type,
        T payload)
    {
        JsonElement json = JsonSerializer.SerializeToElement(
            payload,
            MessageJson.Options
        );

        foreach (ClientHandler client in session.Connections.Values)
        {
            await SendRawAsync(client, type, json);
        }
    }

    private static async Task SendAsync<T>(
        ClientHandler client,
        MessageType type,
        T payload)
    {
        await client.SendAsync(
            new ServerMessage
            {
                Type = type,
                Payload = JsonSerializer.SerializeToElement(
                    payload,
                    MessageJson.Options
                )
            }
        );
    }

    private static async Task SendRawAsync(
        ClientHandler client,
        MessageType type,
        JsonElement payload)
    {
        try
        {
            await client.SendAsync(
                new ServerMessage
                {
                    Type = type,
                    Payload = payload
                }
            );
        }
        catch (Exception ex) when (
            ex is IOException ||
            ex is SocketException ||
            ex is ObjectDisposedException)
        {
            // Отключившийся участник не должен останавливать игру остальных
        }
    }

    private static AnswerReceivedDto RejectedAnswer(string message)
    {
        return new AnswerReceivedDto
        {
            Accepted = false,
            IsCorrect = false,
            PointsAwarded = 0,
            Message = message
        };
    }

    private static async Task SendErrorAsync(
        ClientHandler client,
        string message)
    {
        try
        {
            await client.SendAsync(
                new ServerMessage
                {
                    Type = MessageType.Error,
                    Payload = JsonSerializer.SerializeToElement(
                        new { message },
                        MessageJson.Options
                    )
                }
            );
        }
        catch (Exception ex) when (
            ex is IOException ||
            ex is SocketException ||
            ex is ObjectDisposedException)
        {
            // Клиент уже отключился
        }
    }
}