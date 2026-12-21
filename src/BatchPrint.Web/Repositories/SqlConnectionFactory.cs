using Microsoft.Data.SqlClient;

namespace BatchPrint.Web.Repositories;

public sealed class SqlConnectionFactory(IConfiguration configuration)
{
    /// <summary>The database the green-tag query runs on (read-only login).</summary>
    public Task<SqlConnection> OpenSourceAsync(CancellationToken ct = default) => OpenAsync("Source", ct);

    /// <summary>This app's four tables.</summary>
    public Task<SqlConnection> OpenAppAsync(CancellationToken ct = default) => OpenAsync("App", ct);

    private async Task<SqlConnection> OpenAsync(string name, CancellationToken ct)
    {
        var connectionString = configuration.GetConnectionString(name)
            ?? throw new InvalidOperationException($"ConnectionStrings:{name} is missing.");
        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        return connection;
    }
}
