using System.Globalization;
using System.Text.RegularExpressions;
using SqlBulkEtlEngine.Core.Models;

namespace SqlBulkEtlEngine.Core.Validation;

public partial class AccountRowValidator
{
    private static readonly HashSet<string> AllowedRegions = new(StringComparer.OrdinalIgnoreCase)
    {
        "APAC", "EMEA", "NA", "LATAM", "IN-WEST", "IN-SOUTH"
    };

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    public ValidationOutcome Validate(Guid batchId, RawCsvRow row)
    {
        var errors = new List<string>();

        if (row.Columns.Length < 6)
        {
            errors.Add($"Expected 6 columns but found {row.Columns.Length}.");
            return new ValidationOutcome(false, null, new DeadLetterRecord(batchId, row.RowNumber, row.RawLine, errors));
        }

        string accountCode = row.Columns[0];
        string companyName = row.Columns[1];
        string email = row.Columns[2];
        string creditLimitRaw = row.Columns[3];
        string region = row.Columns[4];
        string isActiveRaw = row.Columns[5];

        if (string.IsNullOrWhiteSpace(accountCode) || accountCode.Length > 32)
            errors.Add("AccountCode is required and must be <= 32 characters.");

        if (string.IsNullOrWhiteSpace(companyName) || companyName.Length > 200)
            errors.Add("CompanyName is required and must be <= 200 characters.");

        if (!EmailRegex().IsMatch(email))
            errors.Add($"Invalid BillingEmail format: '{email}'.");

        if (!decimal.TryParse(creditLimitRaw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal creditLimit) || creditLimit < 0)
            errors.Add($"CreditLimit must be a non-negative decimal: '{creditLimitRaw}'.");

        if (!AllowedRegions.Contains(region))
            errors.Add($"Unsupported RegionCode: '{region}'.");

        if (!bool.TryParse(isActiveRaw, out bool isActive))
            errors.Add($"IsActive must be 'true' or 'false': '{isActiveRaw}'.");

        if (errors.Count > 0)
        {
            return new ValidationOutcome(
                IsValid: false,
                ValidRecord: null,
                DeadLetter: new DeadLetterRecord(batchId, row.RowNumber, row.RawLine, errors));
        }

        var record = new AccountRecord(
            accountCode.ToUpperInvariant(),
            companyName,
            email.ToLowerInvariant(),
            creditLimit,
            region.ToUpperInvariant(),
            isActive);

        return new ValidationOutcome(true, record, null);
    }
}
