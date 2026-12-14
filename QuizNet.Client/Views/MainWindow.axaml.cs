using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;
using static QuizNet.Client.QuizConnection;

namespace QuizNet.Client.Views;

public partial class MainWindow : Window
{
    private readonly object menu;
    private QuizConnection? session;

    public MainWindow()
    {
        InitializeComponent();
        menu = PageHost.Content!;
        Closed += (_, _) => session?.Dispose();
    }

    internal string ServerHost => Host.Text ?? "";

    internal QuizConnection NewConnection()
    {
        session?.Dispose();
        return session = new QuizConnection();
    }

    internal bool IsCurrent(QuizView view) => ReferenceEquals(PageHost.Content, view);

    private void Navigate(QuizView view, string title)
    {
        view.Shell = this;
        Title = $"QuizNet — {title}";
        PageHost.Content = view;
    }

    internal void ReturnToMenu()
    {
        session?.Dispose();
        session = null;
        Title = "QuizNet — Главное меню";
        PageHost.Content = menu;
    }

    private void Create(object? s, RoutedEventArgs e) => Navigate(new CreateQuizView(), "Создание викторины");
    private void Join(object? s, RoutedEventArgs e) => Navigate(new JoinGameView(), "Подключение");
    private void Stats(object? s, RoutedEventArgs e) => Navigate(new ResultsView(), "Статистика");
    private void Exit(object? s, RoutedEventArgs e) => Close();

    // The window owns the connection so changing the active view keeps the same player.
    internal async void EnterLobby(QuizConnection connection, RoomDto room, string name, Guid? quizId)
    {
        var lobby = new LobbyView(connection, room, name, quizId);
        Navigate(lobby, "Лобби");
        GameView? game = null;
        try
        {
            while (!connection.Closed)
            {
                var message = await connection.ReadAsync();
                if (connection.Closed) return;
                switch (message.Type)
                {
                    case MessageType.RoomUpdated:
                        if (game == null) lobby.UpdateRoom(Data<RoomDto>(message));
                        break;
                    case MessageType.GameStarted:
                        game = new GameView(connection);
                        Navigate(game, Data<GameStartedDto>(message).QuizTitle);
                        break;
                    case MessageType.QuestionStarted:
                        game?.LoadQuestion(Data<QuestionStartedDto>(message));
                        break;
                    case MessageType.AnswerReceived:
                        game?.Received(Data<AnswerReceivedDto>(message));
                        break;
                    case MessageType.GameFinished:
                        Navigate(new ResultsView(Data<GameFinishedDto>(message), name), "Результаты");
                        connection.Dispose();
                        return;
                    case MessageType.PlayerLeft:
                        ReturnToMenu();
                        return;
                    case MessageType.Error:
                        if (game != null || !quizId.HasValue)
                        {
                            Disconnect(Error(message));
                            return;
                        }
                        lobby.ReportError(Error(message), true);
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            if (!connection.Closed) Disconnect(Describe(ex));
        }

        void Disconnect(string reason)
        {
            connection.Dispose();
            if (game != null) game.Disconnect(reason);
            else lobby.ReportError(reason, false);
        }
    }
}
