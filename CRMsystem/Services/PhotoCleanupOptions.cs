using System.ComponentModel.DataAnnotations;

namespace CRMsystem.Services;

public sealed class PhotoCleanupOptions
{
    public const string Section = "PhotoCleanup";
    public bool Enabled { get; set; } = true;
    [Range(1, 36500)] public int CompletedRetentionDays { get; set; } = 180;
    [Range(1, 36500)] public int RejectedRetentionDays { get; set; } = 30;
    [Range(1, 876000)] public int OrphanRetentionHours { get; set; } = 24;
    [Range(0.01, 8760)] public double IntervalHours { get; set; } = 24;
    [Range(1, 1000)] public int BatchSize { get; set; } = 100;
    [Range(1, 300)] public int DeletionTimeoutSeconds { get; set; } = 30;

    public PhotoCleanupCutoffs At(DateTimeOffset utcNow) => new(
        utcNow.ToUniversalTime().AddDays(-CompletedRetentionDays),
        utcNow.ToUniversalTime().AddDays(-RejectedRetentionDays),
        utcNow.ToUniversalTime().AddHours(-OrphanRetentionHours));
}

public sealed record PhotoCleanupCutoffs(DateTimeOffset CompletedBefore, DateTimeOffset RejectedBefore, DateTimeOffset OrphanBefore);
