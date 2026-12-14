using System;
using System.Diagnostics;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;

namespace QuizNet.Client.Views;

public partial class GameWindow : Window
{
    private readonly QuizConnection connection = null!;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly Stopwatch elapsed = new();
    private QuestionStartedDto question = null!;
    private Guid? pending;

    public GameWindow()
    {
        InitializeComponent();
        timer.Tick += Tick;
        Closed += (_, _) => timer.Stop();
    }

    internal GameWindow(QuizConnection connection, GameStartedDto start) : this()
    {
        this.connection = connection;
        Title = $"QuizNet — {start.QuizTitle}";
    }

    internal void LoadQuestion(QuestionStartedDto next)
    {
        question = next;
        Number.Text = $"Вопрос {next.QuestionNumber} из {next.TotalQuestions}";
        Progress.Maximum = next.TotalQuestions;
        Progress.Value = next.QuestionNumber;
        Prompt.Text = next.Text;
        Options.Children.Clear();
        foreach (var answer in next.Answers)
        {
            var panel = new Border();
            panel.Classes.Add("panel");
            panel.Child = new RadioButton
            {
                GroupName = "GameAnswers",
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                Content = new TextBlock { Text = answer, FontSize = 20, TextWrapping = TextWrapping.Wrap }
            };
            Options.Children.Add(panel);
        }
        Scroller.ScrollToHome();
        Notice.Text = "";
        Options.IsEnabled = true;
        SubmitButton.IsEnabled = pending == null;
        elapsed.Restart();
        Tick(null, EventArgs.Empty);
        timer.Start();
    }

    private void Tick(object? sender, EventArgs args)
    {
        int left = Math.Max(0, question.TimeLimitSeconds - (int)elapsed.Elapsed.TotalSeconds);
        TimerText.Text = $"{left / 60:00}:{left % 60:00}";
        if (left > 0) return;
        timer.Stop();
        if (Options.IsEnabled) Notice.Text = "Время вышло. Ожидаем сервер…";
        Options.IsEnabled = SubmitButton.IsEnabled = false;
    }

    private async void Submit(object? s, RoutedEventArgs e)
    {
        if (!SubmitButton.IsEnabled) return;
        var index = Options.Children.Cast<Border>().ToList()
            .FindIndex(b => b.Child is RadioButton { IsChecked: true });
        if (index < 0)
        {
            Notice.Text = "Выберите ответ.";
            return;
        }
        Options.IsEnabled = SubmitButton.IsEnabled = false;
        pending = question.QuestionId;
        Notice.Text = "Отправка ответа…";
        try
        {
            await connection.SendAsync(MessageType.SubmitAnswer, new SubmitAnswerRequest
            {
                QuestionId = question.QuestionId,
                SelectedAnswerIndex = index
            });
        }
        catch (Exception ex) { Disconnect(QuizConnection.Describe(ex)); }
    }

    internal void Received(AnswerReceivedDto answer)
    {
        // A timeout can advance the game before the previous acknowledgement arrives.
        if (pending == question.QuestionId)
            Notice.Text = answer.Accepted ? $"{answer.Message} (+{answer.PointsAwarded})" : answer.Message;
        else
            SubmitButton.IsEnabled = Options.IsEnabled;
        pending = null;
    }

    internal void Disconnect(string reason)
    {
        timer.Stop();
        connection.Dispose();
        Options.IsEnabled = SubmitButton.IsEnabled = false;
        Notice.Text = reason;
    }

    internal void Finish(GameFinishedDto result, string name)
    {
        timer.Stop();
        var results = new ResultsWindow(result, name);
        results.Closed += (_, _) => Close();
        results.Show();
        Hide();
    }

    private void Exit(object? s, RoutedEventArgs e) => Close();
}
