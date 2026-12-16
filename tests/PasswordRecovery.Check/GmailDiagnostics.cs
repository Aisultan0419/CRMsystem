using CRMsystem.ExternalServices;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

static class GmailDiagnostics
{
    public static async Task Run()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions {
            ContentRootPath = Path.GetFullPath("CRMsystem"), ApplicationName = typeof(GmailEmailSender).Assembly.GetName().Name
        });
        foreach (var key in new[] { "EMAIL_ADDRESS", "GMAIL_CLIENT_ID", "GMAIL_CLIENT_SECRET", "GMAIL_REFRESH_TOKEN" })
            Console.WriteLine($"Backend configuration: {key} present={!string.IsNullOrWhiteSpace(builder.Configuration[key])}");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["EMAIL_ADDRESS"]="boxlane@example.com", ["GMAIL_CLIENT_ID"]="private-client-id",
            ["GMAIL_CLIENT_SECRET"]="private-client-secret", ["GMAIL_REFRESH_TOKEN"]="private-refresh-token"
        }).Build();
        foreach (var mode in new[] { "oauth", "gmail", "network-refresh", "network-send", "unsafe", "malformed", "disabled", "scope-missing", "scope-present", "pii" })
        {
            var log = new Capture();
            var sender = new GmailEmailSender(new ClientFactory(new Handler(mode)), config, log);
            try { await sender.SendAsync("recipient@example.com", "123456", default); throw new Exception("Failure expected"); }
            catch (HttpRequestException) { }
            var text = string.Join("\n", log.Lines);
            var expectedStage = mode is "gmail" or "network-send" or "disabled" or "scope-missing" or "scope-present" or "pii" ? "send_message" : "refresh_access_token";
            if (!text.Contains(expectedStage)) throw new Exception("Missing stage " + mode);
            if (mode == "oauth" && (!text.Contains("400") || !text.Contains("invalid_grant"))) throw new Exception("OAuth code missing");
            if (mode == "gmail" && (!text.Contains("403") || !text.Contains("insufficientPermissions"))) throw new Exception("Gmail reason missing");
            if (mode == "disabled" && (!text.Contains("SERVICE_DISABLED") || !text.Contains("PERMISSION_DENIED") || !text.Contains("Gmail API is disabled"))) throw new Exception("Missing nested diagnostics");
            if (mode.StartsWith("scope-") && (!text.Contains("ACCESS_TOKEN_SCOPE_INSUFFICIENT") || !text.Contains("ScopesReported=True") || !text.Contains("GmailSendGranted=" + (mode == "scope-present")))) throw new Exception("Scope diagnosis");
            if (mode.StartsWith("network") && !text.Contains("HttpRequestException")) throw new Exception("Missing exception type");
            foreach (var secret in new[] { "private-client", "private-refresh", "private-access", "123456", "private-password", "recipient@example.com", "Alice Smith", "987654321", "private-url" })
                if (text.Contains(secret)) throw new Exception("Secret in log");
            Console.WriteLine("PASS safe Gmail diagnostics: " + mode);
        }
    }
    sealed class Capture : ILogger<GmailEmailSender>
    {
        public List<string> Lines = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState,Exception?,string> formatter)
        { if (exception != null) throw new Exception("Exception object must not be logged"); Lines.Add(formatter(state,exception)); }
    }
    sealed class Handler(string mode) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var refresh = request.RequestUri!.Host == "oauth2.googleapis.com";
            if ((mode == "network-refresh" && refresh) || (mode == "network-send" && !refresh))
                throw new HttpRequestException("private-access private-password 123456");
            if (refresh && mode is "gmail" or "network-send" or "disabled" or "scope-missing" or "scope-present" or "pii")
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(new { access_token="private-access", expires_in=3600, scope=mode == "scope-present" ? "https://www.googleapis.com/auth/gmail.send" : "openid" })) });
            var body = mode switch {
                "oauth" => "{\"error\":\"invalid_grant\",\"error_description\":\"private-refresh-token\"}",
                "gmail" => "{\"error\":{\"message\":\"private-password\",\"errors\":[{\"reason\":\"insufficientPermissions\"}]}}",
                "disabled" => """{"error":{"status":"PERMISSION_DENIED","message":"Gmail API has not been used in project 987654321 before or it is disabled. Enable it at https://private-url","errors":[{"reason":"accessNotConfigured"}],"details":[{"reason":"SERVICE_DISABLED","metadata":{"consumer":"987654321"}}]}}""",
                "scope-missing" or "scope-present" => """{"error":{"status":"PERMISSION_DENIED","message":"Request had insufficient authentication scopes.","details":[{"reason":"ACCESS_TOKEN_SCOPE_INSUFFICIENT"}]}}""",
                "pii" => """{"error":{"status":"Alice Smith","message":"Alice Smith recipient@example.com private-password 123456","errors":[{"reason":"private-access"}],"details":[{"reason":"private-refresh-token"}]}}""",
                "unsafe" => "{\"error\":\"private-access 123456\"}",
                _ => "private-access invalid-json 123456"
            };
            return Task.FromResult(new HttpResponseMessage(mode is "gmail" or "disabled" or "scope-missing" or "scope-present" or "pii" ? System.Net.HttpStatusCode.Forbidden : System.Net.HttpStatusCode.BadRequest) { Content = new StringContent(body) });
        }
    }
}
