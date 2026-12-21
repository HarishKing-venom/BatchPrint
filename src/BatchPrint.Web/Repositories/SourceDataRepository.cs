using Microsoft.Data.SqlClient;

namespace BatchPrint.Web.Repositories;

/// <summary>The query result as returned: column names and raw values (DBNull read as null).</summary>
public sealed record SourceData(IReadOnlyList<string> Columns, IReadOnlyList<object?[]> Rows);

public sealed class SourceDataRepository(SqlConnectionFactory db)
{
    /// <summary>Runs BatchPrint:SourceQuery on the Source database. Read once per run, at Load data.</summary>
    public async Task<SourceData> ReadGreenTagsAsync(string query, int timeoutSeconds, CancellationToken ct)
    {
        await using var connection = await db.OpenSourceAsync(ct);
        await using var command = new SqlCommand(query, connection) { CommandTimeout = timeoutSeconds };
        await using var reader = await command.ExecuteReaderAsync(ct);

        var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
        var rows = new List<object?[]>();
        while (await reader.ReadAsync(ct))
        {
            var row = new object?[reader.FieldCount];
            for (var i = 0; i < row.Length; i++)
                row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return new SourceData(columns, rows);
    }
}
