using System.Net.Sockets;
using System.Text.Json;
using QuizNet.Server.Models;
using QuizNet.Server.Network;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;
using QuizNet.Shared.Messages;

namespace QuizNet.Server.Game;

public class RoomManager
{
    private readonly object _lock = new();

    private readonly Dictionary<string, GameRoom> _rooms = new();

    private readonly Dictionary<Guid, string> _playerRooms = new();

    private const int MaxPlayersPerRoom = 10;

    public int RoomsCount
    {
        get
        {
            lock (_lock)
                return _rooms.Count;
        }
    }

    public bool TryGetRoomForPlayer(
        Guid playerId,
        out GameRoom? room,
        out Player? player)
    {
        lock (_lock)
        {
            room = null;
            player = null;

            if (!_playerRooms.TryGetValue(playerId, out string? roomCode))
                return false;

            if (!_rooms.TryGetValue(roomCode, out GameRoom? foundRoom))
                return false;

            Player? foundPlayer = foundRoom.Players.FirstOrDefault(
                p => p.Id == playerId
            );

            if (foundPlayer == null)
                return false;

            room = CloneRoom(foundRoom);
            player = ClonePlayer(foundPlayer);

            return true;
        }
    }

    public bool TryStartRoom(
        Guid playerId,
        out GameRoom? room,
        out string error)
    {
        lock (_lock)
        {
            room = null;
            error = string.Empty;

            if (!_playerRooms.TryGetValue(playerId, out string? roomCode))
            {
                error = "Вы не состоите в комнате";
                return false;
            }

            if (!_rooms.TryGetValue(roomCode, out GameRoom? foundRoom))
            {
                error = "Комната не найдена";
                return false;
            }

            Player? player = foundRoom.Players.FirstOrDefault(
                p => p.Id == playerId
            );

            if (player == null)
            {
                error = "Игрок не найден";
                return false;
            }

            if (!player.IsHost)
            {
                error = "Только организатор может запустить игру";
                return false;
            }

            if (foundRoom.IsStarted)
            {
                error = "Игра в этой комнате уже началась";
                return false;
            }

            foundRoom.IsStarted = true;
            room = CloneRoom(foundRoom);

            return true;
        }
    }

    public async Task<(bool Success, string Error, RoomDto? Room)>
        CreateRoomAsync(ClientHandler client, string playerName)
    {
        playerName = playerName.Trim();

        if (!IsValidPlayerName(playerName))
            return (false, "Имя должно содержать от 2 до 20 символов", null);

        RoomDto roomDto;
        GameRoom room;

        lock (_lock)
        {
            if (_playerRooms.ContainsKey(client.Id))
                return (false, "Вы уже находитесь в комнате", null);

            string code = GenerateRoomCode();

            var player = new Player
            {
                Id = client.Id,
                Name = playerName,
                IsHost = true,
                Status = PlayerStatus.Connected,
                Connection = client
            };

            room = new GameRoom
            {
                Code = code,
                HostPlayerId = client.Id,
                MaxPlayers = MaxPlayersPerRoom,
                Players = new List<Player> { player }
            };

            _rooms.Add(code, room);
            _playerRooms.Add(client.Id, code);

            roomDto = ToDto(room);
        }

        await BroadcastRoomAsync(room);

        return (true, string.Empty, roomDto);
    }

    public async Task<(bool Success, string Error, RoomDto? Room)>
        JoinRoomAsync(ClientHandler client, string playerName, string roomCode)
    {
        playerName = playerName.Trim();
        roomCode = roomCode.Trim().ToUpperInvariant();

        if (!IsValidPlayerName(playerName))
            return (false, "Имя должно содержать от 2 до 20 символов", null);

        if (roomCode.Length != 6 || !roomCode.All(char.IsDigit))
            return (false, "Код комнаты должен состоять из 6 цифр", null);

        GameRoom room;
        RoomDto roomDto;

        lock (_lock)
        {
            if (_playerRooms.ContainsKey(client.Id))
                return (false, "Вы уже находитесь в комнате", null);

            if (!_rooms.TryGetValue(roomCode, out room!))
                return (false, "Комната с таким кодом не найдена", null);

            if (room.IsStarted)
                return (false, "Игра уже началась", null);

            if (room.Players.Count >= room.MaxPlayers)
                return (false, "Комната заполнена", null);

            if (room.Players.Any(
                p => string.Equals(
                    p.Name,
                    playerName,
                    StringComparison.OrdinalIgnoreCase)))
            {
                return (false, "Игрок с таким именем уже находится в комнате", null);
            }

            var player = new Player
            {
                Id = client.Id,
                Name = playerName,
                IsHost = false,
                Status = PlayerStatus.Connected,
                Connection = client
            };

            room.Players.Add(player);
            _playerRooms.Add(client.Id, roomCode);

            roomDto = ToDto(room);
        }

        await BroadcastRoomAsync(room);

        return (true, string.Empty, roomDto);
    }

    public async Task<(bool Success, string Error)> LeaveRoomAsync(
        ClientHandler client)
    {
        GameRoom? room;
        List<ClientHandler> remainingClients;
        bool hostLeft;

        lock (_lock)
        {
            if (!_playerRooms.TryGetValue(client.Id, out string? roomCode))
                return (false, "Вы не состоите в комнате");

            if (!_rooms.TryGetValue(roomCode, out room))
            {
                _playerRooms.Remove(client.Id);
                return (false, "Комната не найдена");
            }

            Player? player = room.Players.FirstOrDefault(
                p => p.Id == client.Id
            );

            if (player == null)
            {
                _playerRooms.Remove(client.Id);
                return (false, "Игрок не найден");
            }

            hostLeft = player.IsHost;

            room.Players.Remove(player);
            _playerRooms.Remove(client.Id);

            if (hostLeft || room.Players.Count == 0)
            {
                _rooms.Remove(roomCode);

                remainingClients = room.Players
                    .Select(p => p.Connection)
                    .ToList();
            }
            else
            {
                remainingClients = new List<ClientHandler>();
            }
        }

        if (hostLeft)
        {
            foreach (ClientHandler remainingClient in remainingClients)
            {
                await SendErrorAsync(
                    remainingClient,
                    "Организатор покинул комнату. Комната закрыта"
                );
            }
        }
        else
        {
            await BroadcastRoomAsync(room!);
        }

        return (true, string.Empty);
    }

    public async Task RemovePlayerAsync(Guid playerId)
    {
        GameRoom? room;
        List<ClientHandler> remainingClients;
        bool hostLeft;

        lock (_lock)
        {
            if (!_playerRooms.TryGetValue(playerId, out string? roomCode))
                return;

            if (!_rooms.TryGetValue(roomCode, out room))
            {
                _playerRooms.Remove(playerId);
                return;
            }

            Player? player = room.Players.FirstOrDefault(
                p => p.Id == playerId
            );

            if (player == null)
            {
                _playerRooms.Remove(playerId);
                return;
            }

            hostLeft = player.IsHost;

            room.Players.Remove(player);
            _playerRooms.Remove(playerId);

            if (hostLeft || room.Players.Count == 0)
            {
                _rooms.Remove(roomCode);

                remainingClients = room.Players
                    .Select(p => p.Connection)
                    .ToList();
            }
            else
            {
                remainingClients = new List<ClientHandler>();
            }
        }

        if (hostLeft)
        {
            foreach (ClientHandler client in remainingClients)
            {
                await SendErrorAsync(
                    client,
                    "Организатор отключился. Комната закрыта"
                );
            }
        }
        else
        {
            await BroadcastRoomAsync(room!);
        }
    }

    private static GameRoom CloneRoom(GameRoom room)
    {
        return new GameRoom
        {
            Code = room.Code,
            HostPlayerId = room.HostPlayerId,
            MaxPlayers = room.MaxPlayers,
            IsStarted = room.IsStarted,
            Players = room.Players
                .Select(ClonePlayer)
                .ToList()
        };
    }

    private static Player ClonePlayer(Player player)
    {
        return new Player
        {
            Id = player.Id,
            Name = player.Name,
            IsHost = player.IsHost,
            Status = player.Status,
            Connection = player.Connection
        };
    }

    private async Task BroadcastRoomAsync(GameRoom room)
    {
        RoomDto roomDto;
        List<ClientHandler> clients;

        lock (_lock)
        {
            if (!_rooms.ContainsKey(room.Code))
                return;

            roomDto = ToDto(room);

            clients = room.Players
                .Select(p => p.Connection)
                .ToList();
        }

        JsonElement payload = JsonSerializer.SerializeToElement(
            roomDto,
            MessageJson.Options
        );

        foreach (ClientHandler client in clients)
        {
            try
            {
                await client.SendAsync(
                    new ServerMessage
                    {
                        Type = MessageType.RoomUpdated,
                        Payload = payload
                    }
                );
            }
            catch (Exception ex) when (
                ex is IOException ||
                ex is SocketException ||
                ex is ObjectDisposedException)
            {
                // Отключившийся клиент будет удалён обработчиком TCP-сервера
            }
        }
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

    private string GenerateRoomCode()
    {
        string code;

        do
        {
            code = Random.Shared.Next(100000, 1000000).ToString();
        }
        while (_rooms.ContainsKey(code));

        return code;
    }

    private static bool IsValidPlayerName(string name)
    {
        return name.Length >= 2 &&
               name.Length <= 20 &&
               !string.IsNullOrWhiteSpace(name);
    }

    private static RoomDto ToDto(GameRoom room)
    {
        return new RoomDto
        {
            Code = room.Code,
            HostPlayerId = room.HostPlayerId,
            MaxPlayers = room.MaxPlayers,
            Players = room.Players.Select(player => new PlayerDto
            {
                Id = player.Id,
                Name = player.Name,
                IsHost = player.IsHost,
                Status = player.Status
            }).ToList()
        };
    }
}