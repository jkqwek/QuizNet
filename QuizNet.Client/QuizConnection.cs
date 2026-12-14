using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using QuizNet.Shared.Enums;
using QuizNet.Shared.Messages;

namespace QuizNet.Client;

internal sealed class QuizConnection : IDisposable
{
    private readonly TcpClient socket = new();
    private StreamReader reader = null!;
    private StreamWriter writer = null!;
    public bool Closed { get; private set; }

    public async Task ConnectAsync(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
            throw new ArgumentException("Введите адрес сервера.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await socket.ConnectAsync(host.Trim(), 5000, timeout.Token);
        var stream = socket.GetStream();
        reader = new StreamReader(stream, new UTF8Encoding(false));
        writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
    }

    private readonly SemaphoreSlim sending = new(1, 1);

    public async Task SendAsync<T>(MessageType type, T request)
    {
        var message = new ClientMessage
        {
            Type = type,
            Payload = JsonSerializer.SerializeToElement(request, MessageJson.Options)
        };
        var line = JsonSerializer.Serialize(message, MessageJson.Options);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await sending.WaitAsync(timeout.Token);
        try { await writer.WriteLineAsync(line.AsMemory(), timeout.Token); }
        finally { sending.Release(); }
    }

    public async Task<ServerMessage> ReadAsync(CancellationToken token = default)
    {
        var line = await reader.ReadLineAsync(token)
            ?? throw new IOException("Соединение с сервером закрыто.");
        return JsonSerializer.Deserialize<ServerMessage>(line, MessageJson.Options)
            ?? throw new InvalidDataException("Пустое сообщение сервера.");
    }

    // Only used before the lobby takes over the single read loop.
    public async Task<T> RequestAsync<T>(MessageType type, object request, MessageType expected)
        where T : class
    {
        await SendAsync(type, request);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var reply = await ReadAsync(timeout.Token);
        if (reply.Type == MessageType.Error)
            throw new InvalidOperationException(Error(reply));
        if (reply.Type != expected)
            throw new InvalidDataException($"Неожиданный ответ сервера ({reply.Type}).");
        return Data<T>(reply);
    }

    public static T Data<T>(ServerMessage message) where T : class =>
        message.Payload?.Deserialize<T>(MessageJson.Options)
        ?? throw new InvalidDataException("Нет данных в сообщении сервера.");

    public static string Error(ServerMessage message) =>
        message.Payload is { ValueKind: JsonValueKind.Object } data &&
        data.TryGetProperty("message", out var value) && value.GetString() is string error
            ? error : "Сервер отклонил запрос.";

    public static string Describe(Exception error) => error switch
    {
        SocketException or ObjectDisposedException => "Нет связи с сервером. Проверьте адрес и порт 5000.",
        OperationCanceledException => "Сервер не ответил вовремя.",
        JsonException => "Некорректный ответ сервера.",
        _ => error.Message
    };

    public void Dispose()
    {
        Closed = true;
        socket.Dispose();
    }
}
