using Npgsql;

namespace WMBank.Api.Configuration;

internal static class Database
{
    public static string ConnectionString(IConfiguration config)
    {
        if (config.GetConnectionString("Default") is { Length: > 0 } connection)
            return connection;

        string Required(string key) => !string.IsNullOrWhiteSpace(config[key])
            ? config[key]!
            : throw new InvalidOperationException($"Missing {key}. Load the development environment or configure ConnectionStrings__Default.");

        return new NpgsqlConnectionStringBuilder
        {
            Host = config["POSTGRES_HOST"] ?? "127.0.0.1",
            Port = config.GetValue("POSTGRES_PORT", 5432),
            Database = Required("POSTGRES_DB"),
            Username = Required("POSTGRES_USER"),
            Password = Required("POSTGRES_PASSWORD"),
            Timeout = 3
        }.ConnectionString;
    }
}
