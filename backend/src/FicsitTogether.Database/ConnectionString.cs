using System.Web;
using Npgsql;

namespace FicsitTogether.Database;

public static class ConnectionString
{
    /// <summary>
    /// Converts a URL like <c>postgresql://user:password@host:5432/database</c>, which Npgsql does not understand. A normal
    /// connection string stays the same.
    /// </summary>
    public static string FromUrl(string url)
    {
        if (!url.StartsWith("postgresql://") && !url.StartsWith("postgres://")) return url;

        var uri = new Uri(url);
        var credentials = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : NpgsqlConnection.DefaultPort,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(credentials[0]),
            GssEncryptionMode = GssEncryptionMode.Disable, // Tries Kerberos first, which is not in the Docker image
        };
        if (credentials.Length > 1) builder.Password = Uri.UnescapeDataString(credentials[1]);

        var sslMode = HttpUtility.ParseQueryString(uri.Query)["sslmode"];
        if (sslMode is not null) builder.SslMode = Enum.Parse<SslMode>(sslMode.Replace("-", ""), ignoreCase: true);

        return builder.ConnectionString;
    }
}
