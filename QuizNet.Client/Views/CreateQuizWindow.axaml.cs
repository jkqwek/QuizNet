using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using QuizNet.Shared.DTO;
using QuizNet.Shared.Enums;

namespace QuizNet.Client.Views;

public partial class CreateQuizWindow : Window
{
    private readonly List<QuestionDraftDto> drafts = [new()];
    private int current = -1;
    private bool updating;

    public CreateQuizWindow()
    {
        InitializeComponent();
        Closed += (_, _) => connection?.Dispose();
        Refresh(0);
    }

    private void Store()
    {
        if (current < 0) return;
        var draft = drafts[current];
        draft.Text = QuestionText.Text?.Trim() ?? "";
        draft.TimeLimitSeconds = (int)(Seconds.Value ?? 30);
        draft.Answers.Clear();
        draft.CorrectAnswerIndex = -1;
        foreach (Grid row in AnswerPanel.Children)
        {
            if (row.Children[0] is RadioButton { IsChecked: true })
                draft.CorrectAnswerIndex = draft.Answers.Count;
            draft.Answers.Add(((TextBox)row.Children[1]).Text?.Trim() ?? "");
        }
    }

    private void Refresh(int index)
    {
        updating = true;
        Questions.ItemsSource = Enumerable.Range(1, drafts.Count).Select(i => $"Вопрос {i}").ToArray();
        Questions.SelectedIndex = index;
        updating = false;
        Load(index);
    }

    private void Load(int index)
    {
        current = index;
        var draft = drafts[index];
        QuestionText.Text = draft.Text;
        Seconds.Value = draft.TimeLimitSeconds;
        AnswerPanel.Children.Clear();
        for (int i = 0; i < 4; i++)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            var radio = new RadioButton
            {
                GroupName = "Correct",
                IsChecked = i == draft.CorrectAnswerIndex,
                Margin = new Thickness(0, 0, 10, 0)
            };
            var input = new TextBox
            {
                MaxLength = 150,
                Text = draft.Answers.ElementAtOrDefault(i) ?? "",
                Watermark = $"Вариант {i + 1}"
            };
            Grid.SetColumn(input, 1);
            row.Children.Add(radio);
            row.Children.Add(input);
            AnswerPanel.Children.Add(row);
        }
    }

    private void SelectQuestion(object? s, SelectionChangedEventArgs e)
    {
        if (updating || Questions.SelectedIndex < 0) return;
        Store();
        Load(Questions.SelectedIndex);
    }

    private void AddQuestion(object? s, RoutedEventArgs e)
    {
        if (drafts.Count >= 50)
        {
            Notice.Text = "Максимум 50 вопросов.";
            return;
        }
        Store();
        drafts.Add(new QuestionDraftDto());
        Refresh(drafts.Count - 1);
    }

    private void RemoveQuestion(object? s, RoutedEventArgs e)
    {
        if (drafts.Count == 1)
        {
            Notice.Text = "В викторине должен остаться хотя бы один вопрос.";
            return;
        }
        drafts.RemoveAt(current);
        Refresh(Math.Min(current, drafts.Count - 1));
    }

    public string ServerHost { get; init; } = "127.0.0.1";
    private QuizConnection? connection;

    private void Back(object? s, RoutedEventArgs e) => Close();

    private async void Save(object? s, RoutedEventArgs e)
    {
        Store();
        var name = HostName.Text?.Trim() ?? "";
        var quiz = new CreateQuizRequest { Title = QuizTitle.Text?.Trim() ?? "" };
        if (name.Length is < 2 or > 20 || quiz.Title.Length is < 3 or > 60)
        {
            Notice.Text = "Введите имя (2–20 символов) и название викторины (3–60 символов).";
            return;
        }

        for (int i = 0; i < drafts.Count; i++)
        {
            var draft = drafts[i];
            if (draft.Text.Trim().Length is < 5 or > 300 ||
                draft.Answers.Count != 4 || draft.Answers.Any(a => a.Trim().Length is < 1 or > 150) ||
                draft.CorrectAnswerIndex < 0 || draft.TimeLimitSeconds is < 5 or > 120)
            {
                Refresh(i);
                Notice.Text = $"Вопрос {i+1} — введите текст (5–300 символов), 4 ответа (1–150) и время (5–120 с).";
                return;
            }
            quiz.Questions.Add(draft);
        }

        Editor.IsEnabled = SaveButton.IsEnabled = false;
        Notice.Text = "Создание комнаты…";
        connection = new QuizConnection();
        try
        {
            await connection.ConnectAsync(ServerHost);
            var created = await connection.RequestAsync<QuizCreatedDto>(
                MessageType.CreateQuiz, quiz, MessageType.QuizCreated);
            var room = await connection.RequestAsync<RoomDto>(MessageType.CreateRoom,
                new CreateRoomRequest { PlayerName = name }, MessageType.RoomUpdated);
            if (connection.Closed) return;
            var lobby = new LobbyWindow(connection, room, name, created.Id);
            lobby.Closed += (_, _) => Close();
            lobby.Show();
            Hide();
        }
        catch (Exception ex)
        {
            connection.Dispose();
            Notice.Text = QuizConnection.Describe(ex);
            Editor.IsEnabled = SaveButton.IsEnabled = true;
        }
    }
}
