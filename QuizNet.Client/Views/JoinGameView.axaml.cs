using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;

namespace QuizNet.Client.Views;

public partial class JoinGameView : QuizView
{
    public JoinGameView()
    {
        InitializeComponent();
    }

    private async void Join(object? s, RoutedEventArgs e)
    {
        var name = PlayerName.Text?.Trim() ?? "";
        var code = RoomCode.Text?.Trim() ?? "";
        if (name.Length is < 2 or > 20 || code.Length != 6 || !code.All(char.IsAsciiDigit))
        {
            ErrorText.Text = "Введите имя (2–20 символов) и код из 6 цифр.";
            return;
        }

        JoinButton.IsEnabled = false;
        ErrorText.Text = "Подключение…";
        var connection = Shell.NewConnection();
        try
        {
            await connection.ConnectAsync(Shell.ServerHost);
            var room = await connection.RequestAsync<RoomDto>(MessageType.JoinRoom,
                new JoinRoomRequest { PlayerName = name, RoomCode = code }, MessageType.RoomUpdated);
            if (connection.Closed) return;
            Shell.EnterLobby(connection, room, name, null);
        }
        catch (Exception ex)
        {
            connection.Dispose();
            ErrorText.Text = QuizConnection.Describe(ex);
            JoinButton.IsEnabled = true;
        }
    }
}
