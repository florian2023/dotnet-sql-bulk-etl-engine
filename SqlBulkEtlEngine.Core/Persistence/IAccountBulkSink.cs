using SqlBulkEtlEngine.Core.Models;

namespace SqlBulkEtlEngine.Core.Persistence;

public interface IAccountBulkSink
{
    Task<bool> IsChecksumAlreadyProcessedAsync(string checksum, CancellationToken ct = default);
    Task BulkStageAndMergeAsync(Guid batchId, IReadOnlyList<AccountRecord> validRecords, CancellationToken ct = default);
    Task PersistDeadLettersAsync(IReadOnlyList<DeadLetterRecord> deadLetters, CancellationToken ct = default);
    Task RecordBatchAuditAsync(BatchIngestionSummary summary, CancellationToken ct = default);
}
