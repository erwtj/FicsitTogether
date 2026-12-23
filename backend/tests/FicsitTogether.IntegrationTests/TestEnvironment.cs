using Npgsql;
using Testcontainers.PostgreSql;

namespace FicsitTogether.IntegrationTests;

/// <summary>Starts PostgreSQL in Docker, and one backend that all tests can use. Tests don't see each other, because every test makes its own users.</summary>
[SetUpFixture]
public sealed class TestEnvironment
{
    private static readonly PostgreSqlContainer Postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private static int _databases;

    internal static TestApp App { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        await Postgres.StartAsync();
        App = new TestApp(await CreateDatabaseAsync());
        _ = App.Server; // Starts it
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        if (App is not null) await App.DisposeAsync();
        await Postgres.DisposeAsync();
    }

    /// <summary>For a test that needs an own backend, or a database that is not empty.</summary>
    internal static async Task<string> CreateDatabaseAsync()
    {
        var name = $"test{Interlocked.Increment(ref _databases)}";
        await ExecuteAsync(Postgres.GetConnectionString(), $"CREATE DATABASE {name}");
        return new NpgsqlConnectionStringBuilder(Postgres.GetConnectionString()) { Database = name, MaxPoolSize = 20 }.ConnectionString;
    }

    internal static async Task ExecuteAsync(string database, string sql)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    internal static async Task<T> QueryAsync<T>(string database, string sql)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var command = source.CreateCommand(sql);
        return (T)(await command.ExecuteScalarAsync())!;
    }
}
