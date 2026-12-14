using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;

namespace QuizNet.Client.Views;

public partial class JoinGameWindow : Window
{
    public string ServerHost { get; init; } = "127.0.0.1";
    private QuizConnection? connection;

    public JoinGameWindow()
    {
        InitializeComponent();
        Closed += (_, _) => connection?.Dispose();
    }

    private void Back(object? s, RoutedEventArgs e) => Close();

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
        connection = new QuizConnection();
        try
        {
            await connection.ConnectAsync(ServerHost);
            var room = await connection.RequestAsync<RoomDto>(MessageType.JoinRoom,
                new JoinRoomRequest { PlayerName = name, RoomCode = code }, MessageType.RoomUpdated);
            if (connection.Closed) return;
            var lobby = new LobbyWindow(connection, room, name, null);
            lobby.Closed += (_, _) => Close();
            lobby.Show();
            Hide();
        }
        catch (Exception ex)
        {
            connection.Dispose();
            ErrorText.Text = QuizConnection.Describe(ex);
            JoinButton.IsEnabled = true;
        }
    }
}
