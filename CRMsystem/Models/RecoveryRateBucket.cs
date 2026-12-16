namespace CRMsystem.Models;

// Global abuse-control infrastructure; keys are HMAC digests, never email or IP.
public sealed class RecoveryRateBucket
{
    public string Key { get; set; } = "";
    public DateTime WindowStart { get; set; }
    public DateTime LastRequest { get; set; }
    public int Count { get; set; }
}
