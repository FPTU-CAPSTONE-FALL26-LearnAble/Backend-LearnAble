using System.Security.Cryptography;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Storage;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ProctoringStorageTests
{
    [Fact]
    public async Task S3_Upload_Ticket_Signs_Private_Staging_Key_Checksum_And_Exact_Size()
    {
        // Signing runs locally. These explicit test-only credentials never contact AWS.
        using var client = new AmazonS3Client(new BasicAWSCredentials("test-access-key", "test-secret-key"), RegionEndpoint.APSoutheast2);
        using var storage = new S3ProctoringRecordingStorage(Options.Create(new ProctoringStorageSettings()),
            NullLogger<S3ProctoringRecordingStorage>.Instance, client);
        var checksum = Convert.ToHexString(SHA256.HashData([1, 2, 3])).ToLowerInvariant();
        var ticket = await storage.CreateUploadTicketAsync(new ProctoringStoredObject("test-proctoring-bucket", "proctoring/test/uploads/segment.mp4"),
            3, checksum, DateTimeOffset.UtcNow.AddMinutes(5), "/unused", default);
        Assert.Equal("PUT", ticket.Method);
        Assert.False(ticket.RequiresAuthentication);
        Assert.Equal("3", ticket.RequiredHeaders["Content-Length"]);
        Assert.Equal(Convert.ToBase64String(Convert.FromHexString(checksum)), ticket.RequiredHeaders["x-amz-checksum-sha256"]);
        var decoded = Uri.UnescapeDataString(ticket.Url).ToLowerInvariant();
        Assert.Contains("x-amz-signature=", decoded);
        Assert.Contains("content-length", decoded);
        Assert.Contains("x-amz-checksum-sha256", decoded);
        Assert.DoesNotContain("/verified/", decoded);
    }

    [Fact]
    public async Task S3_Promotion_Pins_The_Verified_Source_And_Cleans_Only_The_Exact_Key()
    {
        var client = new Mock<IAmazonS3>();
        CopyObjectRequest? copy = null;
        client.Setup(storage => storage.CopyObjectAsync(It.IsAny<CopyObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback<CopyObjectRequest, CancellationToken>((request, _) => copy = request)
            .ReturnsAsync(new CopyObjectResponse { VersionId = "verified-v1" });
        client.Setup(storage => storage.ListVersionsAsync(It.IsAny<ListVersionsRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListVersionsResponse
            {
                Versions = [new S3ObjectVersion { Key = "proctoring/uploads/a", VersionId = "v1" },
                    new S3ObjectVersion { Key = "proctoring/uploads/a", VersionId = "v2" },
                    new S3ObjectVersion { Key = "proctoring/uploads/another", VersionId = "v3" }]
            });
        client.Setup(storage => storage.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteObjectResponse());
        using var storage = new S3ProctoringRecordingStorage(Options.Create(new ProctoringStorageSettings()),
            NullLogger<S3ProctoringRecordingStorage>.Instance, client.Object);
        var verified = await storage.PromoteAsync(new ProctoringStoredObject("bucket", "proctoring/uploads/a", "source-v1"),
            "source-etag", "proctoring/verified/a", default);
        Assert.Equal("source-v1", copy!.SourceVersionId);
        Assert.Equal("source-etag", copy.ETagToMatch);
        Assert.Equal("proctoring/verified/a", copy.DestinationKey);
        Assert.Equal("verified-v1", verified.VersionId);
        await storage.DeleteAllVersionsAsync(new ProctoringStoredObject("bucket", "proctoring/uploads/a"), default);
        client.Verify(storage => storage.DeleteObjectAsync(It.Is<DeleteObjectRequest>(request => request.Key == "proctoring/uploads/a"), It.IsAny<CancellationToken>()), Times.Exactly(2));
        client.Verify(storage => storage.DeleteObjectAsync(It.Is<DeleteObjectRequest>(request => request.Key == "proctoring/uploads/another"), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Media_Verifier_Rejects_Wrong_Checksum_Corruption_And_Audio()
    {
        var verifier = new ProctoringMediaVerifier(Options.Create(new ProctoringSettings { Enabled = true }));
        var silent = ProctoringRecordingApiTests.Video();
        var mismatch = await Assert.ThrowsAsync<ProctoringException>(() => verifier.VerifyAsync(new MemoryStream(silent), silent.Length, new string('0', 64), 1000, default));
        Assert.Equal("UPLOAD_CHECKSUM_MISMATCH", mismatch.Code);
        foreach (var bytes in new[] { new byte[] { 1, 2, 3 }, ProctoringRecordingApiTests.Video(audio: true) })
        {
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var invalid = await Assert.ThrowsAsync<ProctoringException>(() => verifier.VerifyAsync(new MemoryStream(bytes), bytes.Length, hash, 1000, default));
            Assert.Equal("INVALID_VIDEO", invalid.Code);
        }
    }

    [Fact]
    public async Task Missing_Ffprobe_Is_Reported_As_Unavailable()
    {
        var verifier = new ProctoringMediaVerifier(Options.Create(new ProctoringSettings { Enabled = true, FfprobePath = "/missing/proctoring/ffprobe" }));
        var bytes = ProctoringRecordingApiTests.Video();
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var error = await Assert.ThrowsAsync<ProctoringException>(() => verifier.VerifyAsync(new MemoryStream(bytes), bytes.Length, hash, 1000, default));
        Assert.Equal(ProctoringError.Unavailable, error.Error);
        Assert.Equal("MEDIA_VERIFICATION_UNAVAILABLE", error.Code);
    }
}
