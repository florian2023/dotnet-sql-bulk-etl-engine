using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using SqlBulkEtlEngine.Core.Models;

namespace SqlBulkEtlEngine.Core.Parsing;

public class StreamingCsvReader
{
    public async IAsyncEnumerable<RawCsvRow> ReadRowsAsync(
        Stream csvStream,
        bool hasHeader = true,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var reader = new StreamReader(csvStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        int lineNumber = 0;

        while (!reader.EndOfStream)
        {
            ct.ThrowIfCancellationRequested();
            var line = await reader.ReadLineAsync(ct);
            lineNumber++;

            if (line is null || string.IsNullOrWhiteSpace(line))
                continue;

            if (hasHeader && lineNumber == 1)
                continue;

            var columns = line.Split(',').Select(c => c.Trim()).ToArray();
            yield return new RawCsvRow(lineNumber, line, columns);
        }
    }

    public static async Task<string> ComputeSha256Async(Stream stream, CancellationToken ct = default)
    {
        if (stream.CanSeek) stream.Position = 0;
        byte[] hashBytes = await SHA256.HashDataAsync(stream, ct);
        if (stream.CanSeek) stream.Position = 0;
        return Convert.ToHexString(hashBytes);
    }
}
