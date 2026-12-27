using System.Diagnostics;
using SqlBulkEtlEngine.Core.Models;
using SqlBulkEtlEngine.Core.Parsing;
using SqlBulkEtlEngine.Core.Persistence;
using SqlBulkEtlEngine.Core.Validation;

namespace SqlBulkEtlEngine.Core.Pipeline;

public class AccountIngestionPipeline
{
    private readonly StreamingCsvReader _reader;
    private readonly AccountRowValidator _validator;
    private readonly IAccountBulkSink _sink;
    private readonly int _chunkSize;

    public AccountIngestionPipeline(
        StreamingCsvReader reader,
        AccountRowValidator validator,
        IAccountBulkSink sink,
        int chunkSize = 1000)
    {
        _reader = reader;
        _validator = validator;
        _sink = sink;
        _chunkSize = chunkSize;
    }

    public async Task<BatchIngestionSummary> IngestAsync(
        string sourceFileName,
        Stream csvStream,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var batchId = Guid.NewGuid();
        string checksum = await StreamingCsvReader.ComputeSha256Async(csvStream, ct);

        if (await _sink.IsChecksumAlreadyProcessedAsync(checksum, ct))
        {
            sw.Stop();
            return new BatchIngestionSummary(batchId, sourceFileName, checksum, 0, 0, 0, WasSkippedAsDuplicate: true, sw.Elapsed);
        }

        int totalRead = 0;
        int validCount = 0;
        int failedCount = 0;

        var validChunk = new List<AccountRecord>(_chunkSize);
        var deadLetterChunk = new List<DeadLetterRecord>(_chunkSize);
        var seenCodesInBatch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        await foreach (var rawRow in _reader.ReadRowsAsync(csvStream, hasHeader: true, ct))
        {
            totalRead++;
            var outcome = _validator.Validate(batchId, rawRow);

            if (!outcome.IsValid || outcome.ValidRecord is null)
            {
                failedCount++;
                deadLetterChunk.Add(outcome.DeadLetter!);
            }
            else if (!seenCodesInBatch.Add(outcome.ValidRecord.AccountCode))
            {
                failedCount++;
                deadLetterChunk.Add(new DeadLetterRecord(
                    batchId,
                    rawRow.RowNumber,
                    rawRow.RawLine,
                    new[] { $"Duplicate AccountCode '{outcome.ValidRecord.AccountCode}' within the same batch." }));
            }
            else
            {
                validCount++;
                validChunk.Add(outcome.ValidRecord);
            }

            if (validChunk.Count >= _chunkSize)
            {
                await _sink.BulkStageAndMergeAsync(batchId, validChunk, ct);
                validChunk.Clear();
            }

            if (deadLetterChunk.Count >= _chunkSize)
            {
                await _sink.PersistDeadLettersAsync(deadLetterChunk, ct);
                deadLetterChunk.Clear();
            }
        }

        if (validChunk.Count > 0)
            await _sink.BulkStageAndMergeAsync(batchId, validChunk, ct);

        if (deadLetterChunk.Count > 0)
            await _sink.PersistDeadLettersAsync(deadLetterChunk, ct);

        sw.Stop();
        var summary = new BatchIngestionSummary(
            batchId,
            sourceFileName,
            checksum,
            totalRead,
            validCount,
            failedCount,
            WasSkippedAsDuplicate: false,
            sw.Elapsed);

        await _sink.RecordBatchAuditAsync(summary, ct);
        return summary;
    }
}
