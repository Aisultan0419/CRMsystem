# Automatic request-photo cleanup

The ASP.NET Core `PhotoCleanupBackgroundService` runs once on startup and then on a UTC-independent 24-hour periodic timer. A slow run does not overlap the next run within an instance. Each run creates its own dependency-injection scope.

## Policy and configuration

`CRMsystem/appsettings.json`:

```json
"PhotoCleanup": {
  "Enabled": true,
  "CompletedRetentionDays": 180,
  "RejectedRetentionDays": 30,
  "OrphanRetentionHours": 24,
  "IntervalHours": 24,
  "BatchSize": 100,
  "DeletionTimeoutSeconds": 30
}
```

The same parameters can be set as environment variables, e.g. `PhotoCleanup__CompletedRetentionDays=180`. Values are validated on startup. Limits: retention days 1–36500, orphan hours 1–876000, interval hours 0.01–8760, batch size 1–1000, deletion timeout 1–300 seconds. To disable the job use `PhotoCleanup__Enabled=false`.

- `Closed` and `RemotelySolved` count as completed: retention starts at their actual terminal transition.
- `Rejected`: retention starts at rejection.
- `New`, `UnderReview`, `AwaitingCustomer`, `Scheduled` and `InProcess` are never eligible, even if an old terminal timestamp is present.
- An exact retention boundary is eligible; younger photos are preserved. Deletion occurs at the first scheduled run after the boundary, not necessarily at that exact instant.
- Avatars and unrelated object namespaces are excluded.

All timestamps and comparisons use UTC. `ServiceRequests.TerminalStatusAt` is set in the existing locked workflow repository when status changes to a terminal status. A nonterminal transition clears it. Another terminal episode starts a new retention period. Events which do not change status, such as releasing a bay, do not reset it. No reopening endpoint was added; tests exercise the repository's common transition path for future reopening support.

## Durable upload tracking

Previously, the application recorded media only after PUT. Crashes could leave objects with no database owner. The implementation now extends the existing media entity rather than adding another business entity:

- `ServiceRequestMedia.ServiceRequestId` is nullable while an upload is pending.
- `CreatedAt` records the UTC reservation time.
- Ownership, media ID and exact R2 object key are committed before PUT.
- The existing upload/create transaction locks all reservations before uploading, and holds them through request creation and attachment. If a reservation has already been removed, upload stops before PUT.
- After a failure, immediate compensation still deletes R2 first and then its pending record. A failed compensation or process crash leaves the pending row for later retries.
- Once a reservation is at least 24 hours old, cleanup also reads the R2 object's actual last-modified timestamp. This prevents premature deletion if PUT happened substantially later than registration. A missing/invalid metadata timestamp is an error, not permission to delete early.

Only registered keys under `companies/{CompanyId}/requests/{RequestId}/{MediaId}.{allowed-extension}` are considered. Each key must match the media ID and company; attached photos must also match the request ID.

**Legacy orphan limitation:** objects left unregistered by the old upload flow cannot be safely associated with an owner. The job does not list or guess ownership of these objects and does not delete them. They require a separately reviewed inventory. New uploads are tracked durably.

## Concurrency, retries and isolation

The coordinator takes a PostgreSQL session advisory lock so only one application instance owns a run. Use the normal direct/session-affine PostgreSQL connection; transaction-pooling proxies are unsuitable for session advisory locks. Per-photo transactions additionally use row locks and `SKIP LOCKED`:

1. EF Core selects only eligible candidates, with bounded company and photo pages and keyset cursors.
2. For attached photos, the job locks the tenant-scoped parent request and rechecks its current status and transition timestamp.
3. It locks and revalidates the media row. Upload/attachment cannot modify a locked reservation. A stale pending candidate is skipped once attached.
4. The existing R2 storage service deletes the object while those locks remain held.
5. Only after R2 success is the media row removed and the transaction committed.

A reopening operation that acquires the request lock first protects the photo; one arriving during a deletion waits until that eligible deletion commits. Every request/media lookup and delete includes `CompanyId`; there is no background "current user". A direct company FK protects ownership of pending records, and attached media retain the composite request FK.

R2 and PostgreSQL do not share a transaction. If R2 deletion succeeds but the database transaction fails, the row remains; retrying the missing object is successful and then removes the row. `NoSuchKey`/object `NotFound` is accepted, but a missing bucket or other storage failure is not. Each failed row remains for later runs; keyset paging advances so it cannot starve other photos. Per-object timeouts, host cancellation, structured failure logs and per-run result counts are included. Unknown or unsafe keys remain untouched and are logged.

The job deletes neither requests nor history and does not change avatar retention. Existing R2 lifecycle rules need no changes.

The configured R2 credentials must allow object metadata reads (HEAD) and object deletion in the application's bucket. Missing permissions are logged as failures and preserve the database record for retry.

## Migration and deployment

Migration: `20261218184434_RequestPhotoCleanup`.

It adds `ServiceRequests.TerminalStatusAt`, makes the media request FK optional, adds media `CreatedAt`, a company FK and eligibility indexes. Existing attached media receive the migration-time default for `CreatedAt`; that timestamp is not used for their terminal-status retention.

Terminal timestamps are backfilled only from a provable last status transition in `ServiceRequestEvent`. Later events with the same status are ignored. Missing/inconsistent histories and conflicting statuses at the same timestamp are preserved with a null terminal timestamp; their photos are not automatically deleted. Creation time is never substituted for completion time.

Apply the migration **before** starting the updated backend against the target database:

```powershell
dotnet ef database update --project CRMsystem/CRMsystem.csproj
```

Then deploy/restart the backend. The first run can remove already eligible historical photos. Rollback is deliberately blocked while pending media rows exist, preserving their ownership records instead of coercing their request IDs to invalid values.

The implementation work applied migrations only to disposable local test databases, not production. Production R2 objects and lifecycle rules were not changed.

## Tests

The existing console-check project has a new isolated mode:

```powershell
dotnet build tests/PasswordRecovery.Check/check.csproj
dotnet tests/PasswordRecovery.Check/bin/Debug/net10.0/check.dll --photo-cleanup-check
```

Run from the repository root. It requires a dedicated local PostgreSQL on `127.0.0.1:55441` with user `security_test` and permission to create databases. It creates a random `photo_check_*` database, migrates and tests it, then drops only that database. It never reads production connection strings. An overridden AWS S3 client replaces all storage operations; no real R2 requests or deletions occur.

Coverage includes migration backfill, UTC boundaries, all active statuses, uncertain terminal dates, remote completion, orphan age/last-modified checks, unrelated/unregistered objects, tenant collisions, failed/missing objects and missing buckets, per-object timeouts, repeated execution, recovery after DB failure, concurrent workers/reopening/attachment, durable registration, compensation, cancellation, configurable policy and actual startup/scheduled scope execution.

Validation result: 55 cleanup checks passed, along with 46 existing API/security checks and 9 no-native-library startup checks. Backend/test builds completed with zero errors and warnings. EF's pending-model-changes check confirms that the model and migration snapshot agree.
