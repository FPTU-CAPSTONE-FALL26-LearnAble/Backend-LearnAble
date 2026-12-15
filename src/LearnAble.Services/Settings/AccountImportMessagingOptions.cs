namespace LearnAble.BE.Services.Settings;

public sealed class AccountImportMessagingOptions
{
    public string Provider { get; set; } = "Database";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string Username { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";
    public bool UseTls { get; set; }
    public bool UsesRabbitMq => Provider.Equals("RabbitMq", StringComparison.OrdinalIgnoreCase);
}
