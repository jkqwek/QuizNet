using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;
using static QuizNet.Client.QuizConnection;

namespace QuizNet.Client.Views;

public partial class LobbyView : QuizView
{
    private readonly QuizConnection connection = null!;
    private readonly string name = "";
    private readonly Guid? quizId;

    public LobbyView() => InitializeComponent();

    internal LobbyView(QuizConnection connection, RoomDto room, string name, Guid? quizId) : this()
    {
        this.connection = connection;
        this.name = name;
        this.quizId = quizId;
        StartButton.IsVisible = quizId.HasValue;
        Notice.Text = quizId.HasValue ? "Сообщите код участникам." : "Ожидание организатора…";
        UpdateRoom(room);
    }

    internal void UpdateRoom(RoomDto room)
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

    internal void ReportError(string reason, bool retry)
    {
        StartButton.IsEnabled = retry;
        Notice.Text = reason;
    }

    private async void Leave(object? s, RoutedEventArgs e)
    {
        if (connection.Closed)
        {
            Shell.ReturnToMenu();
            return;
        }
        IsEnabled = false;
        try { await connection.SendAsync(MessageType.LeaveRoom, new LeaveRoomRequest { RoomCode = Code.Text! }); }
        catch (Exception) { /* Returning to the menu also closes the socket. */ }
        if (Shell.IsCurrent(this)) Shell.ReturnToMenu();
    }

    private async void Start(object? s, RoutedEventArgs e)
    {
        if (quizId is not Guid id) return;
        StartButton.IsEnabled = false;
        try { await connection.SendAsync(MessageType.StartGame, new StartGameRequest { QuizId = id }); }
        catch (Exception ex)
        {
            connection.Dispose();
            ReportError(Describe(ex), false);
        }
    }
}
