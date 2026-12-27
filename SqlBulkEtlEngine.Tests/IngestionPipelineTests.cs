using System.Text;
using SqlBulkEtlEngine.Core.Models;
using SqlBulkEtlEngine.Core.Parsing;
using SqlBulkEtlEngine.Core.Persistence;
using SqlBulkEtlEngine.Core.Pipeline;
using SqlBulkEtlEngine.Core.Validation;

namespace SqlBulkEtlEngine.Tests;

public class IngestionPipelineTests
{
    private sealed class FakeBulkSink : IAccountBulkSink
    {
        public HashSet<string> ProcessedChecksums { get; } = new();
        public List<AccountRecord> StagedAndMerged { get; } = new();
        public List<DeadLetterRecord> DeadLetters { get; } = new();
        public int MergeChunkCalls { get; private set; }

        public Task<bool> IsChecksumAlreadyProcessedAsync(string checksum, CancellationToken ct = default)
            => Task.FromResult(ProcessedChecksums.Contains(checksum));

        public Task BulkStageAndMergeAsync(Guid batchId, IReadOnlyList<AccountRecord> validRecords, CancellationToken ct = default)
        {
            MergeChunkCalls++;
            StagedAndMerged.AddRange(validRecords);
            return Task.CompletedTask;
        }

        public Task PersistDeadLettersAsync(IReadOnlyList<DeadLetterRecord> deadLetters, CancellationToken ct = default)
        {
            DeadLetters.AddRange(deadLetters);
            return Task.CompletedTask;
        }

        public Task RecordBatchAuditAsync(BatchIngestionSummary summary, CancellationToken ct = default)
        {
            ProcessedChecksums.Add(summary.FileChecksum);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task IngestAsync_MixedValidAndInvalidRows_IsolatesDeadLettersAndMergesValidChunks()
    {
        const string csv = """
        AccountCode,CompanyName,BillingEmail,CreditLimit,RegionCode,IsActive
        acc-01,Alpha Tech,billing@alphatech.com,100000,IN-WEST,true
        acc-02,Beta Corp,bad-email,50000,EMEA,true
        acc-01,Alpha Duplicate,dup@alphatech.com,100000,IN-WEST,true
        acc-03,Gamma Ltd,ap@gammaltd.co.uk,250000,EMEA,false
        acc-04,Delta Inc,finance@deltainc.com,300000,NA,true
        """;

        var sink = new FakeBulkSink();
        var pipeline = new AccountIngestionPipeline(new StreamingCsvReader(), new AccountRowValidator(), sink, chunkSize: 2);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var summary = await pipeline.IngestAsync("accounts.csv", stream);

        Assert.False(summary.WasSkippedAsDuplicate);
        Assert.Equal(5, summary.TotalRowsRead);
        Assert.Equal(3, summary.ValidRowsCommitted);
        Assert.Equal(2, summary.DeadLetteredRows);
        Assert.Equal(2, sink.MergeChunkCalls); // 3 valid rows with chunkSize 2 -> 2 chunk flushes
        Assert.Contains(sink.StagedAndMerged, r => r.AccountCode == "ACC-01");
        Assert.Equal(2, sink.DeadLetters.Count);
    }

    [Fact]
    public async Task IngestAsync_DuplicateFileChecksum_SkipsReprocessingIdempotently()
    {
        const string csv = """
        AccountCode,CompanyName,BillingEmail,CreditLimit,RegionCode,IsActive
        ACC-99,Omega Systems,billing@omegasys.com,500000,APAC,true
        """;

        var sink = new FakeBulkSink();
        var pipeline = new AccountIngestionPipeline(new StreamingCsvReader(), new AccountRowValidator(), sink);

        using var stream1 = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var firstRun = await pipeline.IngestAsync("batch1.csv", stream1);

        using var stream2 = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var secondRun = await pipeline.IngestAsync("batch1_retry.csv", stream2);

        Assert.False(firstRun.WasSkippedAsDuplicate);
        Assert.Equal(1, firstRun.ValidRowsCommitted);

        Assert.True(secondRun.WasSkippedAsDuplicate);
        Assert.Equal(0, secondRun.ValidRowsCommitted);
        Assert.Single(sink.StagedAndMerged);
    }
}
