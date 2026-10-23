using Npgsql;

namespace LearnAble.BE.Repositories.Storage;

public static class DatabaseConnectionSettings
{
    public static string Create(string? host, string? port, string? database, string? username, string? password, string? sslMode = null)
    {
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(database) || string.IsNullOrWhiteSpace(username) || !int.TryParse(port, out var parsedPort) || parsedPort is < 1 or > 65535)
        {
            throw new InvalidOperationException("Configure DB_HOST, DB_PORT, DB_NAME and DB_USER before starting the API.");
        }

        if (!Enum.TryParse<SslMode>(sslMode ?? nameof(SslMode.Require), true, out var parsedSslMode) || !Enum.IsDefined(parsedSslMode))
        {
            throw new InvalidOperationException("DB_SSL_MODE must be a valid PostgreSQL SSL mode.");
        }

        return new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = parsedPort,
            Database = database,
            Username = username,
            Password = password,
            SslMode = parsedSslMode,
            TrustServerCertificate = true
        }.ConnectionString;
    }
}
