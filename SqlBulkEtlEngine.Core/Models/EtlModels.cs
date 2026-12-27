namespace SqlBulkEtlEngine.Core.Models;

public record RawCsvRow(int RowNumber, string RawLine, string[] Columns);

public record AccountRecord(
    string AccountCode,
    string CompanyName,
    string BillingEmail,
    decimal CreditLimit,
    string RegionCode,
    bool IsActive);

public record DeadLetterRecord(
    Guid BatchId,
    int RowNumber,
    string RawPayload,
    IReadOnlyList<string> Errors);

public record ValidationOutcome(
    bool IsValid,
    AccountRecord? ValidRecord,
    DeadLetterRecord? DeadLetter);

public record BatchIngestionSummary(
    Guid BatchId,
    string SourceFileName,
    string FileChecksum,
    int TotalRowsRead,
    int ValidRowsCommitted,
    int DeadLetteredRows,
    bool WasSkippedAsDuplicate,
    TimeSpan Elapsed);
