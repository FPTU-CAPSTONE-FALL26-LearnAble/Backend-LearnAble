namespace LearnAble.BE.Services.Materials;

public sealed class S3MaterialSettings
{
    public string BucketName { get; set; } = "learnanble";
    public string KeyPrefix { get; set; } = "material";
}

public interface IMaterialObjectStorage
{
    Task UploadAsync(string bucket, string key, Stream data, string contentType, CancellationToken ct);
    Task DeleteAsync(string bucket, string key, CancellationToken ct);
    Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct);
    Task<string> GetReadUrlAsync(string bucket, string key, DateTimeOffset expiresAt, CancellationToken ct);
}

public interface IMaterialAccessContext { bool CanManage { get; } }
public record MaterialFileLink(string Url, DateTimeOffset ExpiresAt);
public record MaterialFileResult(DTOs.LearningMaterialDto Material, bool Created);
public sealed class MaterialConflictException(string message) : Exception(message);

public sealed class DocumentParserUnavailableException() : Exception("DOC parser is unavailable. Install antiword on the API server or use the supplied Docker image.");
