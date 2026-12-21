using FicsitTogether.Database;
using Npgsql;

namespace FicsitTogether.UnitTests.Api;

public class ConnectionStringTests
{
    [Test]
    public void A_url_is_converted()
    {
        var result = new NpgsqlConnectionStringBuilder(ConnectionString.FromUrl("postgresql://admin:p%40ss%3Aword@db.example.com:5433/ficsitdb?sslmode=verify-full"));

        (result.Host, result.Port, result.Database).ShouldBe(("db.example.com", 5433, "ficsitdb"));
        (result.Username, result.Password).ShouldBe(("admin", "p@ss:word"));
        result.SslMode.ShouldBe(SslMode.VerifyFull);
    }

    [Test]
    public void The_port_is_optional() =>
        new NpgsqlConnectionStringBuilder(ConnectionString.FromUrl("postgres://admin@localhost/ficsitdb")).Port.ShouldBe(5432);

    [Test]
    public void A_connection_string_stays_the_same() =>
        ConnectionString.FromUrl("Host=localhost;Database=a").ShouldBe("Host=localhost;Database=a");
}
