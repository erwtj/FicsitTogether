using System.Text.Json;
using FicsitTogether.Database;
using FicsitTogether.UnitTests.Charts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FicsitTogether.IntegrationTests;

public class MigrationTests
{
    /// <summary>How the first Node backend made the tables, before the columns that were added later.</summary>
    private const string OldSchema = """
        CREATE TABLE users (id TEXT NOT NULL CONSTRAINT users_pk PRIMARY KEY, username TEXT NOT NULL CONSTRAINT users_pk_2 UNIQUE,
            auth0_id TEXT NOT NULL CONSTRAINT users_pk_3 UNIQUE, root_directory TEXT NOT NULL, created_at TIMESTAMPTZ NOT NULL DEFAULT NOW());
        CREATE TABLE directories (id TEXT NOT NULL CONSTRAINT directories_pk PRIMARY KEY,
            parent_directory TEXT NOT NULL CONSTRAINT directories_directories_id_fk REFERENCES directories ON DELETE CASCADE,
            owner TEXT NOT NULL CONSTRAINT directories_users_id_fk REFERENCES users ON DELETE CASCADE, name TEXT NOT NULL);
        CREATE TABLE projects (id TEXT NOT NULL CONSTRAINT projects_pk PRIMARY KEY,
            parent_directory TEXT NOT NULL CONSTRAINT projects_directories_id_fk REFERENCES directories ON DELETE CASCADE,
            name TEXT NOT NULL, description TEXT NOT NULL, chart jsonb NOT NULL);
        CREATE TABLE share_directories ("user" TEXT NOT NULL CONSTRAINT share_directories_users_id_fk REFERENCES users ON DELETE CASCADE,
            directory TEXT NOT NULL CONSTRAINT share_directories_directories_id_fk REFERENCES directories ON DELETE CASCADE,
            CONSTRAINT share_directories_pk PRIMARY KEY ("user", directory));
        """;

    [Test]
    public async Task An_existing_database_keeps_its_data()
    {
        var database = await TestEnvironment.CreateDatabaseAsync();
        var (user, root, directory, project) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await TestEnvironment.ExecuteAsync(database, $"""
            {OldSchema}
            INSERT INTO users VALUES ('{user}', 'old', 'auth0|old', '{root}', '2025-01-02T03:04:05Z');
            INSERT INTO directories VALUES ('{root}', '{root}', '{user}', 'root'), ('{directory}', '{root}', '{user}', 'Factories');
            INSERT INTO projects VALUES ('{project}', '{directory}', 'Iron', 'Plates', '{TestChart.Small().ToJsonString()}');
            """);

        await using (var app = new TestApp(database))
        {
            var pioneer = app.NewPioneer("old");
            (await pioneer.IdAsync()).ShouldBe(user);
            (await pioneer.GetJsonAsync($"/api/directories/{directory}")).GetProperty("projects")[0].Text("name").ShouldBe("Iron");
            JsonElement.DeepEquals((await pioneer.DownloadAsync(project)).GetProperty("chart"), TestChart.Small().ToElement()).ShouldBeTrue();
        }

        // Starting again changes nothing
        await using var restarted = new TestApp(database);
        (await restarted.NewPioneer("old").IdAsync()).ShouldBe(user);
    }

    [Test]
    public async Task There_is_a_migration_for_every_change_of_the_model()
    {
        await using var scope = TestEnvironment.App.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }

    /// <summary>The first migration is written by hand, so check that the model describes the same tables.</summary>
    [Test]
    public async Task The_tables_are_like_the_model()
    {
        await using var scope = TestEnvironment.App.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var fromModel = await TestEnvironment.CreateDatabaseAsync();
        await TestEnvironment.ExecuteAsync(fromModel, context.Database.GenerateCreateScript());

        const string columns = """
            SELECT string_agg(concat_ws(' ', table_name, column_name, data_type, is_nullable, column_default), E'\n' ORDER BY table_name, column_name)
            FROM information_schema.columns WHERE table_schema = 'public' AND table_name <> '__EFMigrationsHistory'
            """;
        const string indexes = """
            SELECT string_agg(indexdef, E'\n' ORDER BY indexname) FROM pg_indexes WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'
            """;
        const string constraints = """
            SELECT string_agg(conrelid::regclass || ' ' || conname || ' ' || pg_get_constraintdef(oid), E'\n' ORDER BY conrelid::regclass::text, conname)
            FROM pg_constraint WHERE connamespace = 'public'::regnamespace AND contype <> 'n' AND conrelid::regclass::text NOT LIKE '%EFMigrations%'
            """;
        foreach (var query in new[] { columns, indexes, constraints })
        {
            (await TestEnvironment.QueryAsync<string>(fromModel, query))
                .ShouldBe(await TestEnvironment.QueryAsync<string>(TestEnvironment.App.Database, query));
        }
    }
}
