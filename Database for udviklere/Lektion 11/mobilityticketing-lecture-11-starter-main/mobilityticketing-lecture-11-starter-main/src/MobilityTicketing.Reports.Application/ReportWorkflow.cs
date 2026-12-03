using System.Security.Cryptography;

namespace MobilityTicketing.Reports.Application;

public sealed class ReportWorkflow(
    IReportObjectStore storage, IReportCatalogue catalogue, IUploadReceipts receipts, ExportLocation destination)
{
    private readonly IReportObjectStore _storage = storage;
    private readonly IReportCatalogue _catalogue = catalogue;
    private readonly IUploadReceipts _receipts = receipts;
    private readonly ExportLocation _destination = destination;

    public async Task<string> StageAsync(string reportId, byte[] bytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportId);
        ArgumentNullException.ThrowIfNull(bytes);

        _receipts.Reserve(reportId);
        var versionId = await _storage.UploadAsync(_destination, bytes);
        if (string.IsNullOrWhiteSpace(versionId) || versionId is "null" or "None")
            throw new InvalidOperationException("Upload did not return an object version ID.");

        var input = CreateInput(reportId, _destination, versionId, bytes);
        await _receipts.WriteAsync(input);
        return versionId;
    }

    public async Task<string> PublishAsync(string reportId, byte[] bytes, string? supersedes)
    {
        await StageAsync(reportId, bytes);
        return await RecoverAsync(reportId, supersedes);
    }

    public async Task<string> RecoverAsync(string reportId, string? supersedes)
    {
        var input = await _receipts.ReadAsync(reportId);
        var result = await CheckAsync(input);
        if (result != Verification.Matches)
            throw new InvalidOperationException($"Report verification failed: {result}.");

        await _catalogue.SaveAsync(input, supersedes);
        return reportId;
    }

    public async Task<Verification> VerifyAsync(string reportId)
    {
        ReportInput? input;
        try
        {
            input = await _catalogue.FindAsync(reportId);
        }
        catch (CatalogueException)
        {
            return Verification.CatalogueReadFailed;
        }

        return input is null ? Verification.UnknownReport : await CheckAsync(input);
    }

    private async Task<Verification> CheckAsync(ReportInput input)
    {
        byte[] bytes;
        try
        {
            bytes = await _storage.ReadVersionAsync(
                new ExportLocation(input.Bucket, input.Key), input.VersionId);
        }
        catch (ObjectStoreException)
        {
            return Verification.ReadFailed;
        }

        var (sha256, rowCount) = Measure(bytes);
        return sha256 == input.Sha256 && rowCount == input.RowCount
            ? Verification.Matches
            : Verification.Mismatch;
    }

    private static ReportInput CreateInput(string reportId, ExportLocation destination,
        string versionId, byte[] bytes)
    {
        var (sha256, rowCount) = Measure(bytes);
        return new ReportInput(reportId, destination.Bucket, destination.Key,
            versionId, sha256, rowCount);
    }

    private static (string Sha256, int RowCount) Measure(byte[] bytes) =>
        (Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            bytes.Count(value => value == (byte)'\n'));
}
