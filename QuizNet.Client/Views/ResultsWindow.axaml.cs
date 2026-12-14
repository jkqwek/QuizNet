using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;

namespace QuizNet.Client.Views;

public partial class ResultsWindow : Window
{
    public string ServerHost { get; init; } = "127.0.0.1";
    private QuizConnection? connection;

    public ResultsWindow()
    {
        InitializeComponent();
        Title = "QuizNet — Статистика";
        Closed += (_, _) => connection?.Dispose();
    }

    internal ResultsWindow(GameFinishedDto game, string name) : this()
    {
        Title = "QuizNet — Результаты";
        Heading.Text = game.QuizTitle;
        Search.IsVisible = false;
        foreach (var player in game.Results)
        {
            if (player.PlayerName == name)
                Summary.Text = $"Ваше место — {player.Place}. Баллы — {player.Score}.";
            AddRow($"{player.Place}.   {player.PlayerName}    ·    {player.Score} балл.    ·    Верных ответов — {player.CorrectAnswers}");
        }
    }

    private void AddRow(string text) => Rows.Children.Add(new TextBlock
    {
        Text = text, FontSize = 17, TextWrapping = TextWrapping.Wrap
    });

    private async void Query(object? sender, RoutedEventArgs args)
    {
        Rows.Children.Clear();
        var name = PlayerName.Text?.Trim() ?? "";
        if (name.Length is < 2 or > 20)
        {
            Summary.Text = "Введите имя длиной от 2 до 20 символов.";
            return;
        }

        QueryButton.IsEnabled = false;
        Summary.Text = "Загрузка…";
        using var client = connection = new QuizConnection();
        try
        {
            await client.ConnectAsync(ServerHost);
            var stats = await client.RequestAsync<StatisticsResponseDto>(MessageType.GetStatistics,
                new GetStatisticsRequestDto { PlayerName = name }, MessageType.Statistics);
            Summary.Text = stats.GamesPlayed == 0 ? $"У игрока {name} ещё нет игр." :
                $"{stats.PlayerName}   ·   Игр — {stats.GamesPlayed}   ·   Побед — {stats.Wins}\n" +
                $"Всего баллов — {stats.TotalScore}, в среднем — {stats.AverageScore:0.##}, рекорд — {stats.BestScore}\n" +
                $"Верных ответов — {stats.TotalCorrectAnswers}";
            if (stats.RecentGames.Count > 0) AddRow("Последние игры");
            foreach (var item in stats.RecentGames)
            {
                AddRow($"{item.FinishedAtUtc.ToLocalTime():dd.MM.yyyy HH:mm}   ·   {item.QuizTitle}\n" +
                    $"Место — {item.Place}, баллы — {item.Score}, верных ответов — {item.CorrectAnswers}");
            }
        }
        catch (Exception ex) { Summary.Text = QuizConnection.Describe(ex); }
        finally { QueryButton.IsEnabled = true; }
    }

    private void Back(object? s, RoutedEventArgs e) => Close();
}
