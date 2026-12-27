using System.Text;
using SqlBulkEtlEngine.Core.Models;
using SqlBulkEtlEngine.Core.Parsing;
using SqlBulkEtlEngine.Core.Persistence;
using SqlBulkEtlEngine.Core.Pipeline;
using SqlBulkEtlEngine.Core.Validation;

const string sampleCsv = """
AccountCode,CompanyName,BillingEmail,CreditLimit,RegionCode,IsActive
ACC-1001,Konkan Logistics Pvt Ltd,billing@konkanlogistics.in,250000.00,IN-WEST,true
ACC-1002,Sahyadri Cloud Systems,ap@sahyadricloud.io,500000.00,IN-SOUTH,true
ACC-1003,Invalid Email Corp,not-an-email,10000.00,APAC,true
ACC-1001,Duplicate Account Code,dup@konkanlogistics.in,150000.00,IN-WEST,true
ACC-1004,Negative Credit Corp,finance@negcorp.com,-500.00,EMEA,true
ACC-1005,Nordic Freight AB,invoices@nordicfreight.se,750000.00,EMEA,true
""";

var sink = new InMemoryConsoleBulkSink();
var pipeline = new AccountIngestionPipeline(new StreamingCsvReader(), new AccountRowValidator(), sink, chunkSize: 2);

using var stream = new MemoryStream(Encoding.UTF8.GetBytes(sampleCsv));
var summary = await pipeline.IngestAsync("enterprise_accounts_2026_12.csv", stream);

Console.WriteLine($"Batch ID       : {summary.BatchId}");
Console.WriteLine($"Checksum       : {summary.FileChecksum[..16]}...");
Console.WriteLine($"Total Rows     : {summary.TotalRowsRead}");
Console.WriteLine($"Merged Valid   : {summary.ValidRowsCommitted}");
Console.WriteLine($"Dead-Lettered  : {summary.DeadLetteredRows}");
Console.WriteLine($"Elapsed        : {summary.Elapsed.TotalMilliseconds:F2} ms");

sealed class InMemoryConsoleBulkSink : IAccountBulkSink
{
    private readonly HashSet<string> _processedChecksums = new();
    public List<AccountRecord> CommittedRecords { get; } = new();
    public List<DeadLetterRecord> DeadLetters { get; } = new();

    public Task<bool> IsChecksumAlreadyProcessedAsync(string checksum, CancellationToken ct = default)
        => Task.FromResult(_processedChecksums.Contains(checksum));

    public Task BulkStageAndMergeAsync(Guid batchId, IReadOnlyList<AccountRecord> validRecords, CancellationToken ct = default)
    {
        CommittedRecords.AddRange(validRecords);
        return Task.CompletedTask;
    }

    public Task PersistDeadLettersAsync(IReadOnlyList<DeadLetterRecord> deadLetters, CancellationToken ct = default)
    {
        DeadLetters.AddRange(deadLetters);
        return Task.CompletedTask;
    }

    public Task RecordBatchAuditAsync(BatchIngestionSummary summary, CancellationToken ct = default)
    {
        _processedChecksums.Add(summary.FileChecksum);
        return Task.CompletedTask;
    }
}
