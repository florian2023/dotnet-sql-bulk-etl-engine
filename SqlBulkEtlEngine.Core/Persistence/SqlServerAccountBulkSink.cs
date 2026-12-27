using System.Data;
using Microsoft.Data.SqlClient;
using SqlBulkEtlEngine.Core.Models;

namespace SqlBulkEtlEngine.Core.Persistence;

public class SqlServerAccountBulkSink : IAccountBulkSink
{
    private readonly string _connectionString;

    public SqlServerAccountBulkSink(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<bool> IsChecksumAlreadyProcessedAsync(string checksum, CancellationToken ct = default)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = new SqlCommand(
            "SELECT COUNT(1) FROM dbo.IngestionBatches WHERE FileChecksum = @Checksum AND Status = 'Completed'",
            conn);
        cmd.Parameters.AddWithValue("@Checksum", checksum);

        var result = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt32(result) > 0;
    }

    public async Task BulkStageAndMergeAsync(Guid batchId, IReadOnlyList<AccountRecord> validRecords, CancellationToken ct = default)
    {
        if (validRecords.Count == 0) return;

        var table = BuildStagingDataTable(batchId, validRecords);

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        using (var bulkCopy = new SqlBulkCopy(conn))
        {
            bulkCopy.DestinationTableName = "dbo.EnterpriseAccounts_Staging";
            bulkCopy.BatchSize = 5000;
            bulkCopy.BulkCopyTimeout = 120;

            foreach (DataColumn col in table.Columns)
                bulkCopy.ColumnMappings.Add(col.ColumnName, col.ColumnName);

            await bulkCopy.WriteToServerAsync(table, ct);
        }

        await using var mergeCmd = new SqlCommand("dbo.usp_MergeStagedAccounts", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        mergeCmd.Parameters.AddWithValue("@BatchId", batchId);
        await mergeCmd.ExecuteNonQueryAsync(ct);
    }

    public async Task PersistDeadLettersAsync(IReadOnlyList<DeadLetterRecord> deadLetters, CancellationToken ct = default)
    {
        if (deadLetters.Count == 0) return;

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        foreach (var dl in deadLetters)
        {
            await using var cmd = new SqlCommand(
                @"INSERT INTO dbo.IngestionDeadLetters (BatchId, RowNumber, RawPayload, ErrorReasons)
                  VALUES (@BatchId, @RowNumber, @RawPayload, @ErrorReasons)", conn);
            cmd.Parameters.AddWithValue("@BatchId", dl.BatchId);
            cmd.Parameters.AddWithValue("@RowNumber", dl.RowNumber);
            cmd.Parameters.AddWithValue("@RawPayload", dl.RawPayload);
            cmd.Parameters.AddWithValue("@ErrorReasons", string.Join("; ", dl.Errors));
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    public async Task RecordBatchAuditAsync(BatchIngestionSummary summary, CancellationToken ct = default)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = new SqlCommand(
            @"INSERT INTO dbo.IngestionBatches (BatchId, SourceFileName, FileChecksum, TotalRows, SucceededRows, FailedRows, Status)
              VALUES (@BatchId, @SourceFileName, @FileChecksum, @TotalRows, @SucceededRows, @FailedRows, @Status)", conn);
        cmd.Parameters.AddWithValue("@BatchId", summary.BatchId);
        cmd.Parameters.AddWithValue("@SourceFileName", summary.SourceFileName);
        cmd.Parameters.AddWithValue("@FileChecksum", summary.FileChecksum);
        cmd.Parameters.AddWithValue("@TotalRows", summary.TotalRowsRead);
        cmd.Parameters.AddWithValue("@SucceededRows", summary.ValidRowsCommitted);
        cmd.Parameters.AddWithValue("@FailedRows", summary.DeadLetteredRows);
        cmd.Parameters.AddWithValue("@Status", "Completed");
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static DataTable BuildStagingDataTable(Guid batchId, IReadOnlyList<AccountRecord> records)
    {
        var table = new DataTable();
        table.Columns.Add("BatchId", typeof(Guid));
        table.Columns.Add("AccountCode", typeof(string));
        table.Columns.Add("CompanyName", typeof(string));
        table.Columns.Add("BillingEmail", typeof(string));
        table.Columns.Add("CreditLimit", typeof(decimal));
        table.Columns.Add("RegionCode", typeof(string));
        table.Columns.Add("IsActive", typeof(bool));

        foreach (var r in records)
            table.Rows.Add(batchId, r.AccountCode, r.CompanyName, r.BillingEmail, r.CreditLimit, r.RegionCode, r.IsActive);

        return table;
    }
}
