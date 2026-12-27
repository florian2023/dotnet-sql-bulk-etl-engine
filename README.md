# .NET & SQL Server High-Throughput Bulk ETL Engine

A full-stack **C# (.NET 8)**, **SQL Server**, and **React + TypeScript** data ingestion pipeline designed for high-volume batch processing, schema validation, idempotent file tracking, and dead-letter error isolation.

## Architectural Highlights
- **Pre-Flight Validation Monitor (`React 18` + `TypeScript`):** Interactive client-side CSV validator and dead-letter inspector (`client/`) mirroring backend schema rules before batch submission.
- **Constant-Memory Streaming (`IAsyncEnumerable`):** Reads and validates multi-megabyte CSV feeds row-by-row without buffering entire files in memory.
- **Set-Based SQL Server Upserts (`SqlBulkCopy` + `MERGE`):** Streams validated chunks into a staging table via `SqlBulkCopy` and executes an atomic T-SQL `MERGE` stored procedure (`dbo.usp_MergeStagedAccounts`), avoiding N+1 ORM overhead.
- **SHA-256 File Idempotency:** Computes file checksums prior to ingestion (`dbo.IngestionBatches`) to prevent duplicate batch processing across retries.
- **Dead-Letter Isolation (`dbo.IngestionDeadLetters`):** Captures malformed rows, invalid email/region formats, and intra-batch duplicate keys without aborting valid records.

## Solution Structure
```text
├── client/                            # React 18 + TypeScript pre-flight CSV validator & batch monitor UI
├── database/
│   ├── 01_Schema.sql                  # Normalized tables, composite indexes, staging & dead-letter tables
│   └── 02_MergeStagingProcedure.sql   # Transactional T-SQL MERGE upsert procedure
├── SqlBulkEtlEngine.Core/             # Streaming reader, compiled regex validator, SqlBulkCopy sink & pipeline
├── SqlBulkEtlEngine.Cli/              # Runnable CLI simulation demonstrating chunked ingestion & dead-lettering
└── SqlBulkEtlEngine.Tests/            # xUnit test suite verifying chunking, dead-letter isolation & idempotency
```

## Quick Start

### Run Backend Tests & CLI Pipeline
```bash
dotnet restore
dotnet test --logger "console;verbosity=detailed"
dotnet run --project SqlBulkEtlEngine.Cli/SqlBulkEtlEngine.Cli.csproj
```

### Run the React + TypeScript Monitor UI
```bash
cd client
npm install
npm run dev
```
