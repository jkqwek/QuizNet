using System.Net;
using System.Text.Json;
using QuizNet.Server.Game;
using QuizNet.Server.Network;
using QuizNet.Server.Statistics;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;
using QuizNet.Shared.Messages;

var server = new TcpGameServer();

var roomManager = new RoomManager();
var quizManager = new QuizManager();

var statisticsRepository = new StatisticsRepository();

await statisticsRepository.InitializeAsync();

Console.WriteLine("База данных статистики инициализирована");
Console.WriteLine($"Путь к базе данных: {statisticsRepository.DatabasePath}");

var gameManager = new GameManager(
    roomManager,
    quizManager,
    statisticsRepository
);

server.ClientConnected += client =>
{
    Console.WriteLine(
        $"Игрок подключился: {client.Id} | {client.RemoteEndPoint}"
    );
};

server.ClientDisconnected += clientId =>
{
    Console.WriteLine($"Игрок отключился: {clientId}");

    _ = gameManager.HandlePlayerDisconnectedAsync(clientId);
    _ = roomManager.RemovePlayerAsync(clientId);
};

server.MessageReceived = async (client, message) =>
{
    Console.WriteLine(
        $"Получено сообщение от {client.Id}: {message.Type}"
    );

    switch (message.Type)
    {
        case MessageType.Ping:
            {
                await client.SendAsync(
                    new ServerMessage
                    {
                        Type = MessageType.Pong,
                        Payload = message.Payload
                    }
                );
                break;
            }

        case MessageType.CreateRoom:
            {
                CreateRoomRequest? request;

                try
                {
                    request = message.Payload?.Deserialize<CreateRoomRequest>(
                        MessageJson.Options
                    );
                }
                catch (JsonException)
                {
                    request = null;
                }

                if (request == null)
                {
                    await SendErrorAsync(
                        client,
                        "Некорректный запрос создания комнаты"
                    );
                    break;
                }

                var result = await roomManager.CreateRoomAsync(
                    client,
                    request.PlayerName
                );

                if (!result.Success)
                {
                    await SendErrorAsync(client, result.Error);
                    break;
                }

                Console.WriteLine(
                    $"Создана комната {result.Room!.Code}. " +
                    $"Организатор: {request.PlayerName}"
                );
                break;
            }

        case MessageType.JoinRoom:
            {
                JoinRoomRequest? request;

                try
                {
                    request = message.Payload?.Deserialize<JoinRoomRequest>(
                        MessageJson.Options
                    );
                }
                catch (JsonException)
                {
                    request = null;
                }

                if (request == null)
                {
                    await SendErrorAsync(
                        client,
                        "Некорректный запрос подключения"
                    );
                    break;
                }

                var result = await roomManager.JoinRoomAsync(
                    client,
                    request.PlayerName,
                    request.RoomCode
                );

                if (!result.Success)
                {
                    await SendErrorAsync(client, result.Error);
                    break;
                }

                Console.WriteLine(
                    $"{request.PlayerName} присоединился к комнате " +
                    $"{result.Room!.Code}"
                );
                break;
            }

        case MessageType.LeaveRoom:
            {
                var result = await roomManager.LeaveRoomAsync(client);

                if (!result.Success)
                {
                    await SendErrorAsync(client, result.Error);
                    break;
                }

                await client.SendAsync(
                    new ServerMessage
                    {
                        Type = MessageType.PlayerLeft
                    }
                );

                Console.WriteLine($"Игрок {client.Id} покинул комнату");
                break;
            }

        case MessageType.CreateQuiz:
            {
                CreateQuizRequest? request;

                try
                {
                    request = message.Payload?.Deserialize<CreateQuizRequest>(
                        MessageJson.Options
                    );
                }
                catch (JsonException)
                {
                    request = null;
                }

                if (request == null)
                {
                    await SendErrorAsync(
                        client,
                        "Некорректный запрос создания викторины"
                    );
                    break;
                }

                var result = quizManager.CreateQuiz(client.Id, request);

                if (!result.Success)
                {
                    await SendErrorAsync(client, result.Error);
                    break;
                }

                await client.SendAsync(
                    new ServerMessage
                    {
                        Type = MessageType.QuizCreated,
                        Payload = JsonSerializer.SerializeToElement(
                            result.Quiz,
                            MessageJson.Options
                        )
                    }
                );

                Console.WriteLine(
                    $"Создана викторина: {result.Quiz!.Title} | " +
                    $"Вопросов: {result.Quiz.QuestionsCount} | " +
                    $"ID: {result.Quiz.Id}"
                );
                break;
            }

        case MessageType.StartGame:
            {
                StartGameRequest? request;

                try
                {
                    request = message.Payload?.Deserialize<StartGameRequest>(
                        MessageJson.Options
                    );
                }
                catch (JsonException)
                {
                    request = null;
                }

                await gameManager.StartGameAsync(client, request);
                break;
            }

        case MessageType.SubmitAnswer:
            {
                SubmitAnswerRequest? request;

                try
                {
                    request = message.Payload?.Deserialize<SubmitAnswerRequest>(
                        MessageJson.Options
                    );
                }
                catch (JsonException)
                {
                    request = null;
                }

                await gameManager.SubmitAnswerAsync(client, request);
                break;
            }

        case MessageType.GetStatistics:
            {
                GetStatisticsRequestDto? request;

                try
                {
                    request = message.Payload?.Deserialize<GetStatisticsRequestDto>(
                        MessageJson.Options
                    );
                }
                catch (JsonException)
                {
                    request = null;
                }

                if (request == null ||
                    string.IsNullOrWhiteSpace(request.PlayerName) ||
                    request.PlayerName.Trim().Length > 20 ||
                    request.PlayerName.Trim().Length < 2)
                {
                    await SendErrorAsync(
                        client,
                        "Некорректное имя игрока для запроса статистики"
                    );
                    break;
                }

                StatisticsResponseDto statistics =
                    await statisticsRepository.GetStatisticsAsync(
                        request.PlayerName.Trim()
                    );

                await client.SendAsync(
                    new ServerMessage
                    {
                        Type = MessageType.Statistics,
                        Payload = JsonSerializer.SerializeToElement(
                            statistics,
                            MessageJson.Options
                        )
                    }
                );

                Console.WriteLine(
                    $"Статистика запрошена: {statistics.PlayerName} | " +
                    $"Игр: {statistics.GamesPlayed}"
                );

                break;
            }

        default:
            {
                await SendErrorAsync(
                    client,
                    "Неизвестная или пока не реализованная команда"
                );
                break;
            }
    }
};

async Task SendErrorAsync(ClientHandler client, string error)
{
    await client.SendAsync(
        new ServerMessage
        {
            Type = MessageType.Error,
            Payload = JsonSerializer.SerializeToElement(
                new { message = error },
                MessageJson.Options
            )
        }
    );
}

try
{
    await server.StartAsync(IPAddress.Any, 5000);

    Console.WriteLine("          QUIZNET SERVER        ");
    Console.WriteLine("Сервер успешно запущен");
    Console.WriteLine("Порт: 5000");
    Console.WriteLine("Максимум игроков в комнате: 10");
    Console.WriteLine("Ожидание подключений...");
    Console.WriteLine("Для остановки нажмите Enter");

    Console.ReadLine();
}
finally
{
    await server.StopAsync();
    Console.WriteLine("Сервер остановлен");
}