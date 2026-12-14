using System.Text.Json;
using QuizNet.Shared.Enums;

namespace QuizNet.Shared.Messages;

public class ClientMessage
{
    public MessageType Type { get; set; }

    public JsonElement? Payload { get; set; }
}
