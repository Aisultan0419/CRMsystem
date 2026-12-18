using CRMsystem.ExternalServices;
using CRMsystem.Repositories;
using Microsoft.Extensions.Options;

namespace CRMsystem.Services;

public sealed record PhotoCleanupResult(bool AcquiredLock, int Deleted, int Skipped, int Failed);

public sealed class PhotoCleanupService(PhotoCleanupRepository repository, Func<RequestPhotoStorage> storage,
    IOptions<PhotoCleanupOptions> options, TimeProvider clock, ILogger<PhotoCleanupService> logger)
{
    public async Task<PhotoCleanupResult> RunOnceAsync(CancellationToken ct)
    {
        var settings = options.Value;
        if (!settings.Enabled) return new(false, 0, 0, 0);
        var acquired = await repository.TryStartRunAsync(ct);
        if (!acquired)
        {
            // Do not unlock another session's lock. Close this scope's unused connection.
            logger.LogInformation("Photo cleanup skipped: another application instance owns the run");
            return new(false, 0, 0, 0);
        }
        var deleted = 0; var skipped = 0; var failed = 0;
        try
        {
            var cutoffs = settings.At(clock.GetUtcNow());
            Guid? afterCompany = null;
            while (true)
            {
                var companies = await repository.CompaniesAsync(cutoffs, afterCompany, settings.BatchSize, ct);
                if (companies.Count == 0) break;
                foreach (var company in companies)
                {
                    Guid? afterPhoto = null;
                    while (true)
                    {
                        var batch = await repository.CandidatesAsync(company, cutoffs, afterPhoto, settings.BatchSize, ct);
                        if (batch.Count == 0) break;
                        foreach (var candidate in batch)
                        {
                            ct.ThrowIfCancellationRequested();
                            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                            timeout.CancelAfter(TimeSpan.FromSeconds(settings.DeletionTimeoutSeconds));
                            try
                            {
                                var removed = await repository.DeleteEligibleAsync(candidate, cutoffs, async (media, token) =>
                                {
                                    if (!RequestPhotoStorage.IsRequestPhotoKey(media.CompanyId, media.ServiceRequestId, media.Id, media.ObjectKey))
                                        throw new InvalidOperationException("Media key is not an owned request photo.");
                                    var objects = storage();
                                    // Reservation time precedes PUT. HEAD additionally protects objects
                                    // uploaded later than their reservation from premature orphan deletion.
                                    if (media.ServiceRequestId == null && await objects.GetLastModifiedAsync(media.ObjectKey, token) is {} modified
                                        && modified > cutoffs.OrphanBefore) return false;
                                    await objects.DeleteAsync(media.ObjectKey, token);
                                    return true;
                                }, timeout.Token);
                                if (removed) deleted++; else skipped++;
                            }
                            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                            catch (Exception error)
                            {
                                failed++;
                                logger.LogError(error, "Photo cleanup failed for company {CompanyId} media {MediaId} request {RequestId}; record retained for retry",
                                    company, candidate.Id, candidate.RequestId);
                            }
                        }
                        // Keyset cursor advances even on failure, so a failing object never starves later batches.
                        afterPhoto = batch[^1].Id;
                    }
                }
                afterCompany = companies[^1];
            }
            return new(true, deleted, skipped, failed);
        }
        finally
        {
            try { await repository.EndRunAsync(); }
            finally { logger.LogInformation("Photo cleanup finished: deleted {Deleted}, skipped {Skipped}, failed {Failed}", deleted, skipped, failed); }
        }
    }
}
