using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using QuizNet.Shared.Messages;

namespace QuizNet.Server.Network;

public class ClientHandler : IAsyncDisposable
{
    private readonly TcpClient _tcpClient;
    private readonly NetworkStream _stream;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private int _disposed;

    public Guid Id { get; } = Guid.NewGuid();

    public EndPoint? RemoteEndPoint => _tcpClient.Client.RemoteEndPoint;

    internal ClientHandler(TcpClient tcpClient)
    {
        _tcpClient = tcpClient;
        _stream = tcpClient.GetStream();

        _reader = new StreamReader(
            _stream,
            new UTF8Encoding(false),
            false,
            1024,
            true
        );

        _writer = new StreamWriter(
            _stream,
            new UTF8Encoding(false),
            1024,
            true)
        {
            AutoFlush = true
        };
    }

    internal async Task RunAsync(
        Func<ClientHandler, ClientMessage, Task> messageHandler,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            string? line = await _reader.ReadLineAsync(cancellationToken);

            if (line == null)
                break;

            if (string.IsNullOrWhiteSpace(line))
                continue;

            ClientMessage? message;

            try
            {
                message = JsonSerializer.Deserialize<ClientMessage>(
                    line,
                    MessageJson.Options
                );
            }
            catch (JsonException)
            {
                await SendAsync(
                    new ServerMessage
                    {
                        Type = QuizNet.Shared.Enums.MessageType.Error
                    },
                    cancellationToken
                );

                continue;
            }

            if (message == null)
                continue;

            await messageHandler(this, message);
        }
    }

    public async Task SendAsync(
        ServerMessage message,
        CancellationToken cancellationToken = default)
    {
        string json = JsonSerializer.Serialize(
            message,
            MessageJson.Options
        );

        await _sendLock.WaitAsync(cancellationToken);

        try
        {
            await _writer.WriteLineAsync(json);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return ValueTask.CompletedTask;

        _reader.Dispose();
        _writer.Dispose();

        _tcpClient.Close();
        _sendLock.Dispose();

        return ValueTask.CompletedTask;
    }
}