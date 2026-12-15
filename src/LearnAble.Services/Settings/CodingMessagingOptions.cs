namespace LearnAble.BE.Services.Settings;

public sealed class CodingMessagingOptions
{
    public string Provider { get; set; } = "Database";
    public bool UsesRabbitMq => Provider == "RabbitMq";
}
