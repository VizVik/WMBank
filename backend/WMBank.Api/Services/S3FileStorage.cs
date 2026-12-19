using Amazon.S3;
using Amazon.S3.Model;
using WMBank.Api.Interfaces;

namespace WMBank.Api.Services;

public sealed class S3FileStorage(IAmazonS3 client, IConfiguration config) : IFileStorage
{
    private readonly string bucket = config["Storage:Bucket"] ?? throw new InvalidOperationException("Missing S3 bucket.");

    private static string ObjectKey(string key)
    {
        if (!Guid.TryParseExact(key, "N", out _)) throw new WorkflowError("Invalid document key.", 400);
        return "kyc/" + key;
    }

    private async Task CheckPrivacyAsync()
    {
        var result = await client.GetPublicAccessBlockAsync(new GetPublicAccessBlockRequest { BucketName = bucket });
        if (result.PublicAccessBlockConfiguration is not
            { BlockPublicAcls: true, IgnorePublicAcls: true, BlockPublicPolicy: true, RestrictPublicBuckets: true })
            throw new WorkflowError("Private storage is unavailable.", 503);
    }

    public async Task WriteAsync(string key, Stream source)
    {
        var path = ObjectKey(key);
        try
        {
            await CheckPrivacyAsync();
            await client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = bucket, Key = path, InputStream = source, AutoCloseStream = false,
                ContentType = "application/octet-stream", IfNoneMatch = "*",
                ServerSideEncryptionMethod = ServerSideEncryptionMethod.AES256
            });
        }
        catch (Exception ex) when (IsProviderError(ex))
        {
            throw new WorkflowError("Document upload is unavailable.", 503);
        }
    }

    public async Task<Stream> ReadAsync(string key)
    {
        var path = ObjectKey(key);
        try
        {
            await CheckPrivacyAsync();
            var response = await client.GetObjectAsync(new GetObjectRequest { BucketName = bucket, Key = path });
            // MVC disposes the response stream after the authorized download completes.
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode == "NoSuchKey")
        {
            throw new FileNotFoundException();
        }
        catch (Exception ex) when (IsProviderError(ex))
        {
            throw new WorkflowError("Document download is unavailable.", 503);
        }
    }

    public async Task DeleteAsync(string key)
    {
        var path = ObjectKey(key);
        try
        {
            await client.DeleteObjectAsync(new DeleteObjectRequest { BucketName = bucket, Key = path });
        }
        catch (Exception ex) when (IsProviderError(ex))
        {
            throw new IOException("Private storage cleanup failed.");
        }
    }

    private static bool IsProviderError(Exception error) => error is Amazon.Runtime.AmazonClientException
        or Amazon.Runtime.AmazonServiceException or HttpRequestException or OperationCanceledException or IOException;
}
