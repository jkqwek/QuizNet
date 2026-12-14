using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;
using static QuizNet.Client.QuizConnection;

namespace QuizNet.Client.Views;

public partial class LobbyWindow : Window
{
    private readonly QuizConnection connection = null!;
    private readonly string name = "";
    private readonly Guid? quizId;
    private GameWindow? game;

    public LobbyWindow() => InitializeComponent();

    internal LobbyWindow(QuizConnection connection, RoomDto room, string name, Guid? quizId) : this()
    {
        this.connection = connection;
        this.name = name;
        this.quizId = quizId;
        StartButton.IsVisible = quizId.HasValue;
        Notice.Text = quizId.HasValue ? "Сообщите код участникам." : "Ожидание организатора…";
        UpdateRoom(room);
        Opened += Listen;
        Closed += (_, _) => connection.Dispose();
    }

    private void UpdateRoom(RoomDto room)
    {
        Code.Text = room.Code;
        Count.Text = $"Участники {room.PlayersCount} / {room.MaxPlayers}";
        Capacity.Maximum = room.MaxPlayers;
        Capacity.Value = room.PlayersCount;
        Players.Children.Clear();
        foreach (var player in room.Players)
        {
            Players.Children.Add(new TextBlock
            {
                Text = player.Name + (player.Name == name ? " (вы)" : "") +
                    (player.IsHost ? " — организатор" : ""),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 18
            });
        }
    }

    private async void Listen(object? sender, EventArgs args)
    {
        Opened -= Listen;
        try
        {
            while (!connection.Closed)
            {
                var message = await connection.ReadAsync();
                if (connection.Closed) return;
                switch (message.Type)
                {
                    case MessageType.RoomUpdated:
                        UpdateRoom(Data<RoomDto>(message));
                        break;
                    case MessageType.GameStarted:
                        game = new GameWindow(connection, Data<GameStartedDto>(message));
                        game.Closed += (_, _) => Close();
                        game.Show();
                        Hide();
                        break;
                    case MessageType.QuestionStarted:
                        game?.LoadQuestion(Data<QuestionStartedDto>(message));
                        break;
                    case MessageType.AnswerReceived:
                        game?.Received(Data<AnswerReceivedDto>(message));
                        break;
                    case MessageType.GameFinished:
                        game?.Finish(Data<GameFinishedDto>(message), name);
                        connection.Dispose();
                        return;
                    case MessageType.PlayerLeft:
                        Close();
                        return;
                    case MessageType.Error:
                        var error = Error(message);
                        if (game != null || !quizId.HasValue)
                        {
                            Disconnect(error);
                            return;
                        }
                        Notice.Text = error;
                        StartButton.IsEnabled = true;
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            if (!connection.Closed) Disconnect(Describe(ex));
        }
    }

    private void Disconnect(string reason)
    {
        connection.Dispose();
        StartButton.IsEnabled = false;
        Notice.Text = reason;
        game?.Disconnect(reason);
    }

    private async void Leave(object? s, RoutedEventArgs e)
    {
        if (!connection.Closed)
        {
            StartButton.IsEnabled = false;
            try { await connection.SendAsync(MessageType.LeaveRoom, new LeaveRoomRequest { RoomCode = Code.Text! }); }
            catch (Exception) { /* Closing the socket also removes the player. */ }
        }
        if (IsVisible) Close();
    }

    private async void Start(object? s, RoutedEventArgs e)
    {
        if (quizId is not Guid id) return;
        StartButton.IsEnabled = false;
        try { await connection.SendAsync(MessageType.StartGame, new StartGameRequest { QuizId = id }); }
        catch (Exception ex) { Disconnect(Describe(ex)); }
    }
}
