using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace CRMsystem.ExternalServices;

public interface IRecoveryEmailSender
{
    Task SendAsync(string email, string code, CancellationToken ct);
}

public sealed class GmailEmailSender(IHttpClientFactory clients, IConfiguration config,
    ILogger<GmailEmailSender> logger) : IRecoveryEmailSender
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? token;
    private DateTime expires;
    private string Required(string key) => config[key] is { Length: > 0 } value ? value
        : throw new InvalidOperationException("Missing Gmail configuration");

    public async Task SendAsync(string email, string code, CancellationToken ct)
    {
        var address = new System.Net.Mail.MailAddress(Required("EMAIL_ADDRESS")).Address;
        var recipient = new System.Net.Mail.MailAddress(email).Address;
        var client = clients.CreateClient("gmail");
        await gate.WaitAsync(ct);
        try
        {
            if (token is null || expires <= DateTime.UtcNow)
            {
                using var refresh = new HttpRequestMessage(HttpMethod.Post, "https://oauth2.googleapis.com/token");
                refresh.Content = new FormUrlEncodedContent(new Dictionary<string,string>
                {
                    ["client_id"] = Required("GMAIL_CLIENT_ID"), ["client_secret"] = Required("GMAIL_CLIENT_SECRET"),
                    ["refresh_token"] = Required("GMAIL_REFRESH_TOKEN"), ["grant_type"] = "refresh_token"
                });
                using var response = await SendGoogleAsync(client, refresh, "refresh_access_token", ct);
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                token = json.RootElement.GetProperty("access_token").GetString()!;
                expires = DateTime.UtcNow.AddSeconds(Math.Max(0, json.RootElement.GetProperty("expires_in").GetInt32() - 60));
                var scopesReported = json.RootElement.TryGetProperty("scope", out var scope)
                    && scope.ValueKind == JsonValueKind.String;
                var gmailSendGranted = scopesReported && scope.GetString()!
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Contains("https://www.googleapis.com/auth/gmail.send", StringComparer.Ordinal);
                logger.LogInformation("Gmail OAuth refreshed: GmailSendGranted={GmailSendGranted} ScopesReported={ScopesReported}",
                    gmailSendGranted, scopesReported);
            }
        }
        finally { gate.Release(); }
        var body = $"Здравствуйте!\n\nКод восстановления пароля Boxlane: {code}\n\nКод действует 10 минут и может быть использован один раз.\nЕсли вы не запрашивали восстановление, проигнорируйте это письмо. Никому не сообщайте код.\n\nКоманда Boxlane";
        var subject = Convert.ToBase64String(Encoding.UTF8.GetBytes("Восстановление пароля Boxlane"));
        var mime = $"From: Boxlane <{address}>\r\nTo: <{recipient}>\r\nSubject: =?UTF-8?B?{subject}?=\r\nMIME-Version: 1.0\r\nContent-Type: text/plain; charset=UTF-8\r\nContent-Transfer-Encoding: base64\r\n\r\n{Convert.ToBase64String(Encoding.UTF8.GetBytes(body), Base64FormattingOptions.InsertLineBreaks)}\r\n";
        var raw = Convert.ToBase64String(Encoding.UTF8.GetBytes(mime)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://gmail.googleapis.com/gmail/v1/users/me/messages/send");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(new { raw });
        using var sent = await SendGoogleAsync(client, request, "send_message", ct, invalidateToken: true);
        if (sent.StatusCode == System.Net.HttpStatusCode.Unauthorized) expires = DateTime.MinValue;
        sent.EnsureSuccessStatusCode();
    }

    // Only known protocol codes and canonical message summaries may enter logs.
    // Unknown free text is withheld: regex redaction cannot reliably remove names or secrets.
    private static string SafeCode(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String) return "unknown";
        return value.GetString() switch
        {
            "invalid_request" or "invalid_client" or "invalid_grant" or "unauthorized_client"
                or "unsupported_grant_type" or "invalid_scope" or "access_denied"
                or "temporarily_unavailable" or "server_error" or "admin_policy_enforced"
                or "org_internal" or "invalid_token" or "insufficient_scope"
                or "badRequest" or "invalidArgument" or "authError" or "invalidCredentials"
                or "forbidden" or "insufficientPermissions" or "domainPolicy"
                or "rateLimitExceeded" or "userRateLimitExceeded" or "dailyLimitExceeded"
                or "quotaExceeded" or "backendError" or "internalError" or "notFound"
                or "failedPrecondition" or "accessNotConfigured" or "serviceDisabled"
                or "SERVICE_DISABLED" or "ACCESS_TOKEN_SCOPE_INSUFFICIENT"
                or "API_DISABLED" or "BILLING_DISABLED" or "CONSUMER_INVALID"
                or "PERMISSION_DENIED" or "UNAUTHENTICATED" or "RESOURCE_EXHAUSTED"
                or "INVALID_ARGUMENT" or "FAILED_PRECONDITION" or "INTERNAL"
                or "UNAVAILABLE" or "NOT_FOUND" or "RATE_LIMIT_EXCEEDED"
                or "QUOTA_EXCEEDED" or "SECURITY_POLICY_VIOLATED" => value.GetString()!,
            _ => "unknown"
        };
    }

    private static string SafeMessage(JsonElement failure)
    {
        if (!failure.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.String)
            return "absent";
        var text = message.GetString()!;
        // Return fixed summaries only; project IDs, URLs, names, addresses and quoted values are discarded.
        if (text.Contains("Gmail API has not been used", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Gmail API is disabled", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Access Not Configured", StringComparison.OrdinalIgnoreCase))
            return "Gmail API is disabled or has not been enabled in the OAuth project";
        if (text.Contains("insufficient authentication scopes", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Insufficient Permission", StringComparison.OrdinalIgnoreCase))
            return "Insufficient OAuth permissions";
        if (text.Contains("Delegation denied", StringComparison.OrdinalIgnoreCase))
            return "Mailbox delegation denied";
        if (text.Contains("domain policy", StringComparison.OrdinalIgnoreCase))
            return "Blocked by domain policy";
        if (text.Contains("Daily Limit Exceeded", StringComparison.OrdinalIgnoreCase)) return "Daily limit exceeded";
        if (text.Contains("rate limit", StringComparison.OrdinalIgnoreCase)) return "Rate limit exceeded";
        if (text.Equals("The caller does not have permission", StringComparison.OrdinalIgnoreCase))
            return "Caller does not have permission";
        return "[redacted: unrecognized message]";
    }

    private static string SafeReasons(JsonElement failure, string property)
    {
        if (!failure.TryGetProperty(property, out var items) || items.ValueKind != JsonValueKind.Array) return "absent";
        return string.Join(",", items.EnumerateArray().Take(16)
            .Where(item => item.ValueKind == JsonValueKind.Object && item.TryGetProperty("reason", out _))
            .Select(item => SafeCode(item.GetProperty("reason"))).Distinct());
    }

    private async Task<HttpResponseMessage> SendGoogleAsync(HttpClient client, HttpRequestMessage request,
        string stage, CancellationToken ct, bool invalidateToken = false)
    {
        HttpResponseMessage response;
        try { response = await client.SendAsync(request, ct); }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            logger.LogWarning("Gmail API transport failure: Stage={Stage} HttpStatus={HttpStatus} ExceptionType={ExceptionType}",
                stage, (int?)(exception as HttpRequestException)?.StatusCode, exception.GetType().Name);
            throw;
        }
        if (response.IsSuccessStatusCode) return response;
        using (response)
        {
            if (invalidateToken && response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                expires = DateTime.MinValue;
            var error = "unknown";
            var reason = "unknown";
            var status = "absent";
            var message = "absent";
            var detailReasons = "absent";
            try
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                if (json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("error", out var failure))
                {
                    error = SafeCode(failure);
                    if (failure.ValueKind == JsonValueKind.Object)
                    {
                        reason = SafeReasons(failure, "errors");
                        detailReasons = SafeReasons(failure, "details");
                        status = failure.TryGetProperty("status", out var state) ? SafeCode(state) : "absent";
                        message = SafeMessage(failure);
                        error = status;
                    }
                }
            }
            catch (Exception exception) when (exception is JsonException or HttpRequestException or OperationCanceledException)
            {
                logger.LogWarning("Gmail API error response could not be read: Stage={Stage} HttpStatus={HttpStatus} ExceptionType={ExceptionType}",
                    stage, (int)response.StatusCode, exception.GetType().Name);
            }
            logger.LogWarning("Gmail API rejected request: Stage={Stage} HttpStatus={HttpStatus} GoogleError={GoogleError} GoogleStatus={GoogleStatus} GoogleReason={GoogleReason} GoogleDetailReasons={GoogleDetailReasons} GoogleMessage={GoogleMessage}",
                stage, (int)response.StatusCode, error, status, reason, detailReasons, message);
            response.EnsureSuccessStatusCode();
            return response;
        }
    }
}
