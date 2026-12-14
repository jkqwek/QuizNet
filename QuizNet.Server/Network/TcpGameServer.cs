using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using QuizNet.Shared.Messages;

namespace QuizNet.Server.Network;

public class TcpGameServer
{
    private readonly ConcurrentDictionary<Guid, ClientHandler> _clients = new();

    private readonly CancellationTokenSource _cancellationTokenSource = new();

    private TcpListener? _listener;
    private Task? _acceptTask;

    public int ConnectedClientsCount => _clients.Count;

    public event Action<ClientHandler>? ClientConnected;

    public event Action<Guid>? ClientDisconnected;

    public Func<ClientHandler, ClientMessage, Task>? MessageReceived { get; set; }

    public Task StartAsync(IPAddress address, int port)
    {
        if (_listener != null)
            throw new InvalidOperationException("Сервер уже запущен.");

        _listener = new TcpListener(address, port);
        _listener.Start();

        _acceptTask = AcceptClientsAsync(_cancellationTokenSource.Token);

        return Task.CompletedTask;
    }

    private async Task AcceptClientsAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                TcpClient tcpClient = await _listener!.AcceptTcpClientAsync(
                    cancellationToken
                );

                tcpClient.NoDelay = true;

                var clientHandler = new ClientHandler(tcpClient);

                _clients.TryAdd(clientHandler.Id, clientHandler);

                ClientConnected?.Invoke(clientHandler);

                _ = HandleClientAsync(clientHandler, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
        }
    }

    private async Task HandleClientAsync(
        ClientHandler client,
        CancellationToken cancellationToken)
    {
        try
        {
            await client.RunAsync(
                async (sender, message) =>
                {
                    if (MessageReceived != null)
                        await MessageReceived(sender, message);
                },
                cancellationToken
            );
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
        catch (SocketException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            _clients.TryRemove(client.Id, out _);

            await client.DisposeAsync();

            ClientDisconnected?.Invoke(client.Id);
        }
    }

    public async Task StopAsync()
    {
        _cancellationTokenSource.Cancel();

        _listener?.Stop();

        foreach (ClientHandler client in _clients.Values)
        {
            await client.DisposeAsync();
        }

        if (_acceptTask != null)
        {
            try
            {
                await _acceptTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        _listener = null;
    }
}