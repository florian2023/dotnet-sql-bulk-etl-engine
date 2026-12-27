CREATE OR ALTER PROCEDURE dbo.usp_MergeStagedAccounts
    @BatchId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    MERGE dbo.EnterpriseAccounts AS target
    USING (
        SELECT AccountCode, CompanyName, BillingEmail, CreditLimit, RegionCode, IsActive
        FROM dbo.EnterpriseAccounts_Staging
        WHERE BatchId = @BatchId
    ) AS source
    ON target.AccountCode = source.AccountCode
    WHEN MATCHED THEN
        UPDATE SET
            target.CompanyName = source.CompanyName,
            target.BillingEmail = source.BillingEmail,
            target.CreditLimit = source.CreditLimit,
            target.RegionCode = source.RegionCode,
            target.IsActive = source.IsActive,
            target.LastUpdatedBatchId = @BatchId,
            target.UpdatedAtUtc = SYSUTCDATETIME()
    WHEN NOT MATCHED BY TARGET THEN
        INSERT (AccountCode, CompanyName, BillingEmail, CreditLimit, RegionCode, IsActive, LastUpdatedBatchId)
        VALUES (source.AccountCode, source.CompanyName, source.BillingEmail, source.CreditLimit, source.RegionCode, source.IsActive, @BatchId);

    DELETE FROM dbo.EnterpriseAccounts_Staging WHERE BatchId = @BatchId;

    COMMIT TRANSACTION;
END;
