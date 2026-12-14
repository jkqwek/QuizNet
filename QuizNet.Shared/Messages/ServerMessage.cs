using System.Text.Json;
using QuizNet.Shared.Enums;

namespace QuizNet.Shared.Messages;

public class ServerMessage
{
    public MessageType Type { get; set; }

    public JsonElement? Payload { get; set; }
}