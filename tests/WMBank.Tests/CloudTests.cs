using System.Text;
using Amazon;
using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using Amazon.Runtime;
using Amazon.Runtime.CredentialManagement;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using WMBank.Api.Configuration;
using WMBank.Api.Data;
using WMBank.Api.Models;
using WMBank.Api.Services;
using WMBank.Api.DTOs;
using WMBank.Api.Interfaces;

namespace WMBank.Tests;

public class CloudTests(AuthDatabase fixture) : IClassFixture<AuthDatabase>
{
    [Fact]
    public void CloudSelectionIsExplicitAndDoesNotContactAws()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var local = new ServiceCollection();
        CloudServices.Register(local, config);
        AiSettings.Register(local, config);
        using var defaults = local.BuildServiceProvider();
        Assert.IsType<MockSentimentAnalyzer>(defaults.GetRequiredService<ISentimentAnalyzer>());
        Assert.IsType<DisabledDecisionEvents>(defaults.GetRequiredService<IDecisionEvents>());

        config["AI:Provider"] = "AWS";
        config["AI:SentimentProvider"] = "Bedrock";
        var aws = new ServiceCollection();
        AiSettings.Register(aws, config);
        using var real = aws.BuildServiceProvider();
        Assert.IsType<BedrockSentimentAnalyzer>(real.GetRequiredService<ISentimentAnalyzer>());
        Assert.IsType<BedrockAiAssistant>(real.GetRequiredService<IGenerativeAssistant>());
        config["Storage:Provider"] = "S3";
        Assert.Throws<InvalidOperationException>(() => CloudServices.Register(new ServiceCollection(), config));
    }

    private sealed class S3Stub : AmazonS3Client
    {
        public S3Stub() : base(new AnonymousAWSCredentials(), RegionEndpoint.APSouth1) { }
        public bool BlockPublic { get; set; } = true;
        public byte[]? Bytes { get; private set; }
        public string? ObjectKey { get; private set; }
        public override Task<GetPublicAccessBlockResponse> GetPublicAccessBlockAsync(
            GetPublicAccessBlockRequest request, CancellationToken token = default) =>
            Task.FromResult(new GetPublicAccessBlockResponse
            {
                PublicAccessBlockConfiguration = new()
                {
                    BlockPublicAcls = true, BlockPublicPolicy = BlockPublic,
                    IgnorePublicAcls = true, RestrictPublicBuckets = true
                }
            });

        public override async Task<PutObjectResponse> PutObjectAsync(PutObjectRequest request, CancellationToken token = default)
        {
            Assert.Equal("test-private", request.BucketName);
            Assert.Equal(ServerSideEncryptionMethod.AES256, request.ServerSideEncryptionMethod);
            Assert.Equal("*", request.IfNoneMatch);
            Assert.Null(request.CannedACL);
            ObjectKey = request.Key;
            using var buffer = new MemoryStream();
            await request.InputStream.CopyToAsync(buffer, token);
            Bytes = buffer.ToArray();
            return new PutObjectResponse();
        }

        public override Task<GetObjectResponse> GetObjectAsync(GetObjectRequest request, CancellationToken token = default)
        {
            Assert.Equal(ObjectKey, request.Key);
            return Task.FromResult(new GetObjectResponse { ResponseStream = new MemoryStream(Bytes!) });
        }

        public override Task<DeleteObjectResponse> DeleteObjectAsync(DeleteObjectRequest request, CancellationToken token = default)
        {
            Assert.Equal(ObjectKey, request.Key);
            Bytes = null;
            return Task.FromResult(new DeleteObjectResponse());
        }
    }

    [Fact]
    public async Task PrivateS3RoundTripAndPrivacyGuard()
    {
        using var sdk = new S3Stub();
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Storage:Bucket"] = "test-private";
        var storage = new S3FileStorage(sdk, config);
        var key = Guid.NewGuid().ToString("N");
        using var source = new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.4 synthetic"));
        await Assert.ThrowsAsync<WorkflowError>(() => storage.WriteAsync("../outside", source));
        sdk.BlockPublic = false;
        await Assert.ThrowsAsync<WorkflowError>(() => storage.WriteAsync(key, source));
        Assert.Null(sdk.Bytes);
        sdk.BlockPublic = true;
        await storage.WriteAsync(key, source);
        Assert.Equal("kyc/" + key, sdk.ObjectKey);
        using var result = await storage.ReadAsync(key);
        using var copy = new MemoryStream();
        await result.CopyToAsync(copy);
        Assert.Equal(source.ToArray(), copy.ToArray());
        await storage.DeleteAsync(key);
        Assert.Null(sdk.Bytes);
    }

    private sealed class ToneStub(string json, bool native) :
        AmazonBedrockRuntimeClient(new AnonymousAWSCredentials(), RegionEndpoint.APSouth1)
    {
        public override Task<ConverseResponse> ConverseAsync(ConverseRequest request, CancellationToken token = default)
        {
            Assert.Equal("tone-model", request.ModelId);
            Assert.Equal(native, request.OutputConfig != null);
            Assert.Equal("Check my progress", request.Messages.Single().Content.Single().Text);
            return Task.FromResult(new ConverseResponse
            {
                StopReason = new StopReason("end_turn"),
                Output = new() { Message = new() { Content = [new() { Text = json }] } }
            });
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BedrockSentimentDoesNotInventScores(bool native)
    {
        var settings = new AiSettings { NativeSchema = native, SentimentModelId = "tone-model" };
        using var sdk = new ToneStub("""{"label":"Neutral"}""", native);
        var analyzer = new BedrockSentimentAnalyzer(() => sdk, settings);
        Assert.Equal(new Sentiment("Neutral", null, null, null, null),
            await analyzer.AnalyzeAsync("Check my progress", default));
        using var invalid = new ToneStub("""{"label":"Sure","confidence":1}""", native);
        var rejected = new BedrockSentimentAnalyzer(() => invalid, settings);
        await Assert.ThrowsAsync<InvalidDataException>(() => rejected.AnalyzeAsync("Check my progress", default));
    }

    [Fact]
    public void NamedTemporarySessionAndLoginProfileUseSdkTypes()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                [temporary]
                aws_access_key_id = synthetic
                aws_secret_access_key = synthetic
                aws_session_token = temporary-stub
                """);
            var profiles = new CredentialProfileStoreChain(path);
            Assert.True(profiles.TryGetAWSCredentials("temporary", out var credentials));
            Assert.IsType<SessionAWSCredentials>(credentials);
            var login = new CredentialProfile("local", new CredentialProfileOptions
            {
                LoginSession = "arn:aws:iam::000000000000:user/synthetic"
            }) { Region = RegionEndpoint.APSouth1 };
            Assert.True(AWSCredentialsFactory.TryGetAWSCredentials(login, profiles, out var resolved));
            Assert.Contains("Login", resolved.GetType().Name);
        }
        finally { File.Delete(path); }
    }

    private sealed class FailingSns(Action checkCommit) :
        AmazonSimpleNotificationServiceClient(new AnonymousAWSCredentials(), RegionEndpoint.APSouth1)
    {
        public int Calls { get; private set; }
        public string? Payload { get; private set; }
        public override Task<PublishResponse> PublishAsync(PublishRequest request, CancellationToken token = default)
        {
            Calls++;
            Payload = request.Message;
            checkCommit();
            throw new AmazonSimpleNotificationServiceException("Synthetic failure");
        }
    }

    [Fact]
    public async Task SnsFailureCannotUndoCommittedDecisionAndRetryCannotRepublish()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = new ApplicationUser();
        db.Users.Add(user);
        db.CustomerProfiles.Add(new CustomerProfile { UserId = user.Id, FullName = "Synthetic" });
        var application = new BankingApplication { CustomerId = user.Id, ProductId = 1, Status = ApplicationStatus.UnderReview };
        db.Applications.Add(application);
        await db.SaveChangesAsync();
        var committedAtPublish = false;
        using var sdk = new FailingSns(() =>
        {
            using var check = fixture.Factory.Services.CreateScope();
            var other = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            committedAtPublish = other.Notifications.Any(n => n.RelatedApplicationId == application.Id);
        });
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["SNS:TopicArn"] = "arn:aws:sns:ap-south-1:000000000000:private";
        var events = new SnsDecisionEvents(() => sdk, config, NullLogger<SnsDecisionEvents>.Instance);
        var service = new ApplicationWorkflow(db, events);
        var officer = db.Users.Single(u => u.Email == "BankingOfficer@example.test");
        var request = new DecisionRequest(application.Version, "Confidential reason");
        await service.DecideAsync(application, request, ApplicationStatus.Rejected, officer.Id);
        Assert.True(committedAtPublish);
        Assert.Equal("""{"event":"application.decision.recorded","version":1}""", sdk.Payload);
        await Assert.ThrowsAsync<WorkflowError>(() => service.DecideAsync(application, request, ApplicationStatus.Rejected, officer.Id));
        Assert.Equal(1, sdk.Calls);
        Assert.Single(db.StatusHistory.Where(h => h.ApplicationId == application.Id));
    }
}
