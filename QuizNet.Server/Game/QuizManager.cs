using QuizNet.Server.Models;
using QuizNet.Shared.DTO;

namespace QuizNet.Server.Game;

public class QuizManager
{
    private readonly object _lock = new();

    private readonly Dictionary<Guid, Quiz> _quizzes = new();

    public int QuizzesCount
    {
        get
        {
            lock (_lock)
                return _quizzes.Count;
        }
    }

    public (bool Success, string Error, QuizCreatedDto? Quiz)
        CreateQuiz(Guid creatorPlayerId, CreateQuizRequest request)
    {
        if (request == null)
            return (false, "Запрос на создание викторины отсутствует", null);

        string title = request.Title?.Trim() ?? string.Empty;

        if (title.Length < 3 || title.Length > 60)
            return (false, "Название викторины должно содержать от 3 до 60 символов", null);

        if (request.Questions == null ||
            request.Questions.Count < 1 ||
            request.Questions.Count > 50)
        {
            return (false, "Викторина должна содержать от 1 до 50 вопросов", null);
        }

        foreach (QuestionDraftDto question in request.Questions)
        {
            if (question == null)
                return (false, "Обнаружен пустой вопрос", null);

            string questionText = question.Text?.Trim() ?? string.Empty;

            if (questionText.Length < 5 || questionText.Length > 300)
                return (false, "Текст вопроса должен содержать от 5 до 300 символов", null);

            if (question.Answers == null || question.Answers.Count != 4)
                return (false, "У каждого вопроса должно быть ровно 4 варианта ответа", null);

            foreach (string answer in question.Answers)
            {
                string trimmedAnswer = answer?.Trim() ?? string.Empty;

                if (trimmedAnswer.Length < 1 || trimmedAnswer.Length > 150)
                    return (false, "Каждый вариант ответа должен содержать от 1 до 150 символов", null);
            }

            if (question.CorrectAnswerIndex < 0 ||
                question.CorrectAnswerIndex >= question.Answers.Count)
            {
                return (false, "Индекс правильного ответа должен быть от 0 до 3", null);
            }

            if (question.TimeLimitSeconds < 5 ||
                question.TimeLimitSeconds > 120)
            {
                return (false, "Время на вопрос должно составлять от 5 до 120 секунд", null);
            }
        }

        var quiz = new Quiz
        {
            CreatorPlayerId = creatorPlayerId,
            Title = title,
            Questions = request.Questions.Select(question => new QuizQuestion
            {
                Text = question.Text.Trim(),
                Answers = question.Answers
                    .Select(answer => answer.Trim())
                    .ToList(),
                CorrectAnswerIndex = question.CorrectAnswerIndex,
                TimeLimitSeconds = question.TimeLimitSeconds
            }).ToList()
        };

        lock (_lock)
        {
            _quizzes.Add(quiz.Id, quiz);
        }

        var result = new QuizCreatedDto
        {
            Id = quiz.Id,
            Title = quiz.Title,
            QuestionsCount = quiz.Questions.Count
        };

        return (true, string.Empty, result);
    }

    public Quiz? GetQuiz(Guid quizId)
    {
        lock (_lock)
        {
            return _quizzes.TryGetValue(quizId, out Quiz? quiz)
                ? quiz
                : null;
        }
    }
}