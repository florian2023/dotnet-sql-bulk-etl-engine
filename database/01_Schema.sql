CREATE TABLE dbo.IngestionBatches (
    BatchId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    SourceFileName NVARCHAR(260) NOT NULL,
    FileChecksum CHAR(64) NOT NULL,
    TotalRows INT NOT NULL,
    SucceededRows INT NOT NULL,
    FailedRows INT NOT NULL,
    Status NVARCHAR(32) NOT NULL,
    ProcessedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_IngestionBatches_Checksum UNIQUE (FileChecksum)
);

CREATE TABLE dbo.EnterpriseAccounts (
    AccountCode NVARCHAR(32) NOT NULL PRIMARY KEY,
    CompanyName NVARCHAR(200) NOT NULL,
    BillingEmail NVARCHAR(256) NOT NULL,
    CreditLimit DECIMAL(18, 2) NOT NULL,
    RegionCode NVARCHAR(16) NOT NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    LastUpdatedBatchId UNIQUEIDENTIFIER NOT NULL,
    UpdatedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE NONCLUSTERED INDEX IX_EnterpriseAccounts_Region_Active
    ON dbo.EnterpriseAccounts (RegionCode, IsActive)
    INCLUDE (CompanyName, CreditLimit);

CREATE TABLE dbo.EnterpriseAccounts_Staging (
    BatchId UNIQUEIDENTIFIER NOT NULL,
    AccountCode NVARCHAR(32) NOT NULL,
    CompanyName NVARCHAR(200) NOT NULL,
    BillingEmail NVARCHAR(256) NOT NULL,
    CreditLimit DECIMAL(18, 2) NOT NULL,
    RegionCode NVARCHAR(16) NOT NULL,
    IsActive BIT NOT NULL
);

CREATE TABLE dbo.IngestionDeadLetters (
    DeadLetterId BIGINT IDENTITY(1,1) PRIMARY KEY,
    BatchId UNIQUEIDENTIFIER NOT NULL,
    RowNumber INT NOT NULL,
    RawPayload NVARCHAR(MAX) NOT NULL,
    ErrorReasons NVARCHAR(1000) NOT NULL,
    LoggedAtUtc DATETIME2(3) NOT NULL DEFAULT SYSUTCDATETIME()
);
