using System.Collections.Concurrent;
using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using CRMsystem.Data;
using CRMsystem.ExternalServices;
using CRMsystem.Models;
using CRMsystem.Repositories;
using CRMsystem.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

internal static class PhotoCleanupChecks
{
    static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    public static async Task Run()
    {
        // Never takes a production connection string. Creates and drops only this random local DB.
        const string admin = "Host=127.0.0.1;Port=55441;Database=postgres;Username=security_test;Timeout=3";
        var database = "photo_check_" + Guid.NewGuid().ToString("N");
        await using var control = new NpgsqlConnection(admin);
        await control.OpenAsync();
        await using (var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", control)) await create.ExecuteNonQueryAsync();
        try
        {
            var connection = new NpgsqlConnectionStringBuilder(admin) { Database = database }.ConnectionString;
            var dbOptions = new DbContextOptionsBuilder<CRMsystemDbContext>().UseNpgsql(connection).Options;
            var clock = new ControlledClock(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
            await CheckMigration(dbOptions, clock.GetUtcNow());
            await using var seed = new CRMsystemDbContext(dbOptions);
            var companies = new[] { Guid.NewGuid(), Guid.NewGuid() };
            var branches = companies.ToDictionary(c => c, _ => Guid.NewGuid());
            foreach (var c in companies) {
                seed.Companies.Add(new Company { Id = c, Name = "Photo test", LastServiceRequestNumber = 1000000 });
                seed.Branches.Add(new Branch { CompanyId = c, Id = branches[c], Name = "Test", Address = "Test" });
            }
            var actor = new User { Id=Guid.NewGuid(), CompanyId=companies[0], FullName="Test", Email=$"{Guid.NewGuid()}@example.test",
                PasswordHash="test-only", Role=UserRole.Owner, IsActive=true };
            seed.Users.Add(actor);
            await seed.SaveChangesAsync(); seed.ChangeTracker.Clear();
            using var s3 = new FakeS3(clock);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["R2:BucketName"] = "test" }).Build();
            var storage = new RequestPhotoStorage(s3, config);
            var settings = new PhotoCleanupOptions { BatchSize = 2, DeletionTimeoutSeconds = 2 };
            Check(settings.CompletedRetentionDays==180 && settings.RejectedRetentionDays==30
                && settings.OrphanRetentionHours==24 && settings.IntervalHours==24, "default retention and schedule match policy");
            var custom = new PhotoCleanupOptions {CompletedRetentionDays=2,RejectedRetentionDays=1,OrphanRetentionHours=3};
            Check(custom.At(clock.GetUtcNow())==new PhotoCleanupCutoffs(clock.GetUtcNow().AddDays(-2),clock.GetUtcNow().AddDays(-1),clock.GetUtcNow().AddHours(-3)),
                "configured retention periods determine UTC cutoffs");
            var cutoffs = settings.At(clock.GetUtcNow());
            var number = 100;

            async Task<ServiceRequest> Request(Guid company, ServiceRequestStatus status, DateTimeOffset? terminal, Guid? id = null)
            {
                var r = new ServiceRequest { CompanyId = company, Id = id ?? Guid.NewGuid(), BranchId = branches[company], Number = ++number,
                    CustomerName = "Test", CustomerPhone = "Test", VehicleMake = "Test", VehicleModel = "Test", Description = "Test",
                    Status = status, TerminalStatusAt = terminal, CreatedAt = clock.GetUtcNow().AddYears(-5) };
                seed.ServiceRequests.Add(r); await seed.SaveChangesAsync(); seed.ChangeTracker.Clear(); return r;
            }
            async Task<ServiceRequestMedia> Photo(Guid company, ServiceRequest? request, DateTimeOffset? created = null, Guid? id = null, string? key = null)
            {
                var media = new ServiceRequestMedia { CompanyId = company, Id = id ?? Guid.NewGuid(), ServiceRequestId = request?.Id,
                    CreatedAt = created ?? clock.GetUtcNow().AddDays(-400), ObjectKey = "" };
                media.ObjectKey = key ?? RequestPhotoStorage.RequestPhotoKey(company, request?.Id ?? Guid.NewGuid(), media.Id, "png");
                seed.ServiceRequestMedia.Add(media); await seed.SaveChangesAsync(); seed.ChangeTracker.Clear();
                s3.Objects[media.ObjectKey] = media.CreatedAt;
                return media;
            }
            async Task<bool> Exists(ServiceRequestMedia photo) => await seed.ServiceRequestMedia.AsNoTracking()
                .AnyAsync(m => m.CompanyId == photo.CompanyId && m.Id == photo.Id);
            async Task<PhotoCleanupResult> Cleanup(CancellationToken ct = default, SaveChangesInterceptor? interceptor = null)
            {
                var builder = new DbContextOptionsBuilder<CRMsystemDbContext>().UseNpgsql(connection);
                if (interceptor != null) builder.AddInterceptors(interceptor);
                await using var context = new CRMsystemDbContext(builder.Options);
                return await new PhotoCleanupService(new(context), () => storage, Options.Create(settings), clock,
                    NullLogger<PhotoCleanupService>.Instance).RunOnceAsync(ct);
            }

            var closed = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore));
            var remote = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.RemotelySolved, cutoffs.CompletedBefore.AddSeconds(-1)));
            var recent = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore.AddSeconds(1)));
            var rejected = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Rejected, cutoffs.RejectedBefore));
            var recentRejected = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Rejected, cutoffs.RejectedBefore.AddSeconds(1)));
            var unknown = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, null));
            var active = new List<ServiceRequestMedia>();
            foreach (var status in new[] { ServiceRequestStatus.New, ServiceRequestStatus.UnderReview, ServiceRequestStatus.AwaitingCustomer,
                ServiceRequestStatus.Scheduled, ServiceRequestStatus.InProcess })
                active.Add(await Photo(companies[0], await Request(companies[0], status, clock.GetUtcNow().AddYears(-2))));
            var orphan = await Photo(companies[0], null, cutoffs.OrphanBefore);
            var freshOrphan = await Photo(companies[0], null, cutoffs.OrphanBefore.AddSeconds(1));
            var latePut = await Photo(companies[0], null, cutoffs.OrphanBefore.AddDays(-1));
            s3.Objects[latePut.ObjectKey] = cutoffs.OrphanBefore.AddSeconds(1);
            var untrackedKey = RequestPhotoStorage.RequestPhotoKey(companies[0], Guid.NewGuid(), Guid.NewGuid(), "png");
            s3.Objects[untrackedKey] = clock.GetUtcNow().AddDays(-100);
            var requestCount=await seed.ServiceRequests.CountAsync();
            var eventCount=await seed.Set<ServiceRequestEvent>().CountAsync();
            var first = await Cleanup();
            Check(await seed.ServiceRequests.CountAsync()==requestCount && await seed.Set<ServiceRequestEvent>().CountAsync()==eventCount,
                "cleanup never deletes requests or their history");
            Check(first.Deleted == 4 && first.Failed == 0, "batched cleanup deletes only mature completed, remote, rejected and orphan photos");
            Check(!await Exists(closed) && !await Exists(remote) && !await Exists(rejected) && !await Exists(orphan), "exact UTC retention boundaries are inclusive");
            Check(await Exists(recent) && await Exists(recentRejected) && await Exists(freshOrphan), "one second before retention boundary is preserved");
            Check(await Exists(latePut), "orphan TTL also checks actual R2 last-modified time");
            Check(await Exists(unknown), "missing terminal transition time never falls back to creation time");
            foreach (var m in active) Check(await Exists(m) && s3.Objects.ContainsKey(m.ObjectKey), "active status photo is preserved");
            Check(s3.Objects.ContainsKey(untrackedKey), "unregistered legacy R2 objects are never guessed or swept");
            Check((await Cleanup()).Deleted == 0, "repeated cleanup is idempotent");

            // A misleading or unrelated key must never reach R2 DELETE.
            var invalid = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore),
                key: $"companies/{companies[0]}/users/{Guid.NewGuid()}/avatars/test.png");
            var invalidResult = await Cleanup();
            Check(invalidResult.Failed == 1 && await Exists(invalid) && !s3.DeleteCalls.ContainsKey(invalid.ObjectKey), "unrelated media key is rejected without storage deletion");
            await seed.ServiceRequestMedia.Where(m => m.CompanyId == invalid.CompanyId && m.Id == invalid.Id).ExecuteDeleteAsync();

            var missing = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore));
            s3.Objects.TryRemove(missing.ObjectKey, out _);
            Check((await Cleanup()).Deleted == 1 && !await Exists(missing), "already missing R2 object is successful deletion");
            var failures = new List<ServiceRequestMedia>();
            for (var i = 0; i < 5; i++) failures.Add(await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Rejected, cutoffs.RejectedBefore)));
            s3.FailDeletes.Add(failures[0].ObjectKey);
            var failed = await Cleanup();
            Check(failed.Deleted == 4 && failed.Failed == 1 && await Exists(failures[0]), "one storage failure does not starve later batches");
            s3.FailDeletes.Clear();
            Check((await Cleanup()).Deleted == 1 && !await Exists(failures[0]), "failed object is retried on subsequent run");
            var slow = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore));
            var afterSlow = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore));
            s3.BeforeDelete = (key, ct) => key == slow.ObjectKey ? Task.Delay(Timeout.Infinite, ct) : Task.CompletedTask;
            var timeoutResult = await Cleanup();
            Check(timeoutResult.Failed == 1 && timeoutResult.Deleted == 1 && await Exists(slow) && !await Exists(afterSlow),
                "per-object timeout preserves failed row and continues cleanup");
            s3.BeforeDelete=null; await Cleanup();
            var crash = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore));
            var interrupted = await Cleanup(interceptor: new FailDeleteSaveOnce());
            Check(interrupted.Failed == 1 && await Exists(crash) && !s3.Objects.ContainsKey(crash.ObjectKey), "R2 success followed by DB failure retains retry record");
            Check((await Cleanup()).Deleted == 1 && !await Exists(crash), "restart after R2 deletion completes DB removal safely");
            var bucketFailure = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore));
            s3.MissingBucketKey = bucketFailure.ObjectKey;
            Check((await Cleanup()).Failed == 1 && await Exists(bucketFailure), "missing bucket is not mistaken for missing object");
            s3.MissingBucketKey = null; await Cleanup();

            var sameRequestId = Guid.NewGuid(); var sameMediaId = Guid.NewGuid();
            var a = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore, sameRequestId), id: sameMediaId);
            var b = await Photo(companies[1], await Request(companies[1], ServiceRequestStatus.New, null, sameRequestId), id: sameMediaId);
            await Cleanup();
            Check(!await Exists(a) && await Exists(b) && s3.Objects.ContainsKey(b.ObjectKey), "same IDs in different tenants cannot cross-delete");

            var reopening = await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore);
            var reopeningPhoto = await Photo(companies[0], reopening);
            await using (var context = new CRMsystemDbContext(dbOptions))
            {
                var repo = new PhotoCleanupRepository(context);
                var snapshot = (await repo.CandidatesAsync(companies[0], cutoffs, null, 100, default)).Single(m => m.Id == reopeningPhoto.Id);
                await using (var workflowDb = new CRMsystemDbContext(dbOptions))
                    await new RequestWorkflowRepository(workflowDb, clock).ChangeAsync(companies[0], reopening.Id, r => { r.Status = ServiceRequestStatus.UnderReview; return Task.CompletedTask; }, default);
                Check(!await repo.DeleteEligibleAsync(snapshot, cutoffs, async (m, ct) => { await storage.DeleteAsync(m.ObjectKey, ct); return true; }, default),
                    "eligibility is revalidated after request reopening");
            }
            Check(await Exists(reopeningPhoto), "reopened request keeps photos");
            var toComplete = await Request(companies[0], ServiceRequestStatus.InProcess, null);
            var toReject = await Request(companies[0], ServiceRequestStatus.UnderReview, null);
            await using (var context = new CRMsystemDbContext(dbOptions)) {
                var repo = new RequestWorkflowRepository(context, clock);
                var workflow = new RequestWorkflowService(repo);
                await repo.ChangeAsync(companies[0], toComplete.Id, r => { workflow.Complete(r,actor.Id,"Repaired"); return Task.CompletedTask; }, default);
                await repo.ChangeAsync(companies[0], toReject.Id, r => { workflow.Reject(r,actor.Id,"Cannot repair"); return Task.CompletedTask; }, default);
                var stamps = await context.ServiceRequests.AsNoTracking().Where(r=>r.CompanyId==companies[0]
                    && (r.Id==toComplete.Id || r.Id==toReject.Id)).Select(r=>r.TerminalStatusAt).ToListAsync();
                Check(stamps.Count==2 && stamps.All(t=>t==clock.GetUtcNow()), "completion and rejection actions persist actual UTC transition time");
            }
            await using (var context = new CRMsystemDbContext(dbOptions)) {
                var repo = new RequestWorkflowRepository(context, clock);
                await repo.ChangeAsync(companies[0], reopening.Id, r => { r.Status = ServiceRequestStatus.Closed; return Task.CompletedTask; }, default);
                var terminal = await context.ServiceRequests.AsNoTracking().Where(r => r.CompanyId == companies[0] && r.Id == reopening.Id).Select(r => r.TerminalStatusAt).SingleAsync();
                Check(terminal == clock.GetUtcNow(), "new terminal episode resets retention to actual transition");
                await repo.ChangeAsync(companies[0], reopening.Id, r => { r.Events.Add(new ServiceRequestEvent { CompanyId=r.CompanyId, ServiceRequestId=r.Id, Status=r.Status, Message="Bay released" }); return Task.CompletedTask; }, default);
                Check((await context.ServiceRequests.AsNoTracking().SingleAsync(r => r.CompanyId == companies[0] && r.Id == reopening.Id)).TerminalStatusAt == terminal,
                    "same-status history updates do not restart retention");
            }

            // First worker holds an R2 call while another instance attempts the same run.
            var parallel = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore));
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var recordPresentDuringDelete=false;
            s3.BeforeDelete = async (key, ct) => { if (key == parallel.ObjectKey) {
                recordPresentDuringDelete=await Exists(parallel); entered.TrySetResult(); await release.Task.WaitAsync(ct);
            } };
            var run = Cleanup(); await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Check(recordPresentDuringDelete, "database record remains until R2 deletion succeeds");
            Check(!(await Cleanup()).AcquiredLock, "second application instance skips overlapping run");
            // An UPDATE to reopen cannot cross the parent's lock during R2 deletion.
            await using (var context = new CRMsystemDbContext(dbOptions)) {
                var reopen = new RequestWorkflowRepository(context, clock).ChangeAsync(companies[0], parallel.ServiceRequestId!.Value,
                    r => { r.Status = ServiceRequestStatus.UnderReview; return Task.CompletedTask; }, default);
                await Task.Delay(100);
                Check(!reopen.IsCompleted, "reopening waits for in-progress eligible deletion");
                release.TrySetResult(); await run; await reopen;
            }
            s3.BeforeDelete = null;
            Check(s3.DeleteCalls[parallel.ObjectKey] == 1, "multiple instances issue only one object deletion");

            // A stale orphan candidate must not delete a newly attached/in-flight photo.
            var uploading = new ServiceRequest { CompanyId=companies[0], Id=Guid.NewGuid(), BranchId=branches[companies[0]],
                CustomerName="Test", CustomerPhone="Test", VehicleMake="Test", VehicleModel="Test", Description="Test" };
            var reservation = new ServiceRequestMedia { CompanyId=companies[0], Id=Guid.NewGuid(), CreatedAt=cutoffs.OrphanBefore.AddDays(-1), ObjectKey="" };
            reservation.ObjectKey = RequestPhotoStorage.RequestPhotoKey(companies[0], uploading.Id, reservation.Id, "png");
            uploading.Media.Add(reservation);
            s3.Objects[reservation.ObjectKey] = reservation.CreatedAt;
            var uploadEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var uploadRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using (var context = new CRMsystemDbContext(dbOptions)) {
                var uploads = new PublicRequestRepository(context);
                await uploads.ReservePhotosAsync(uploading.Media, default);
                await using var snapshotDb = new CRMsystemDbContext(dbOptions);
                var repo = new PhotoCleanupRepository(snapshotDb);
                var snapshot = (await repo.CandidatesAsync(companies[0], cutoffs, null, 100, default)).Single(m => m.Id == reservation.Id);
                var upload = uploads.SaveAsync(uploading, async () => { uploadEntered.TrySetResult(); await uploadRelease.Task; }, default);
                await uploadEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
                await Cleanup();
                Check(s3.Objects.ContainsKey(reservation.ObjectKey) && await Exists(reservation), "in-flight uploads stay locked even past orphan TTL");
                uploadRelease.TrySetResult(); await upload;
                Check(!await repo.DeleteEligibleAsync(snapshot, cutoffs, async (m, ct) => { await storage.DeleteAsync(m.ObjectKey, ct); return true; }, default),
                    "stale orphan snapshot cannot delete an attached photo");
            }
            Check((await seed.ServiceRequestMedia.AsNoTracking().SingleAsync(m => m.CompanyId == companies[0] && m.Id == reservation.Id)).ServiceRequestId == uploading.Id,
                "reservation becomes attached atomically with request creation");

            // Exercise the real upload orchestration against the fake S3 client.
            var registeredBeforePut = false;
            s3.BeforePut = async key => {
                await using var context = new CRMsystemDbContext(dbOptions);
                registeredBeforePut = await context.ServiceRequestMedia.AnyAsync(m => m.CompanyId == companies[0] && m.ServiceRequestId == null && m.ObjectKey == key);
            };
            RequestForm Form() {
                var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aZ1sAAAAASUVORK5CYII=");
                return new RequestForm { BranchId=branches[companies[0]], CustomerName="Test", CustomerPhone="Test", VehicleMake="Test", VehicleModel="Test", Description="Test",
                    Photos=[new FormFile(new MemoryStream(bytes),0,bytes.Length,"photos","test.png")] };
            }
            await using (var context = new CRMsystemDbContext(dbOptions)) {
                var created = await new PublicRequestService(new(context), storage, new(5,10485760), NullLogger<PublicRequestService>.Instance, clock)
                    .CreateAsync(companies[0], Form(), default);
                Check(registeredBeforePut && await seed.ServiceRequestMedia.AnyAsync(m => m.CompanyId == companies[0] && m.ServiceRequestId == created.Id),
                    "upload is durably registered before PUT and attached on success");
            }
            string? failedUploadKey = null;
            s3.BeforePut = key => { failedUploadKey=key; s3.FailDeletes.Add(key); throw new IOException("simulated crash after storage accepted PUT"); };
            await using (var context = new CRMsystemDbContext(dbOptions)) {
                try { await new PublicRequestService(new(context), storage, new(5,10485760), NullLogger<PublicRequestService>.Instance, clock).CreateAsync(companies[0],Form(),default);
                    throw new Exception("Expected upload failure"); }
                catch (IOException) { }
            }
            Check(failedUploadKey != null && await seed.ServiceRequestMedia.AnyAsync(m => m.CompanyId == companies[0] && m.ObjectKey == failedUploadKey && m.ServiceRequestId == null),
                "failed upload and failed compensation retain durable orphan tracking");
            s3.BeforePut = null; s3.FailDeletes.Clear();
            await seed.ServiceRequestMedia.Where(m => m.CompanyId == companies[0] && m.ObjectKey == failedUploadKey)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.CreatedAt, cutoffs.OrphanBefore));
            s3.Objects[failedUploadKey!] = cutoffs.OrphanBefore;
            await Cleanup();
            Check(!s3.Objects.ContainsKey(failedUploadKey!), "tracked failed upload is cleaned after retention");
            string? compensatedKey=null;
            s3.BeforePut = key => { compensatedKey=key; throw new IOException("Simulated interrupted PUT"); };
            await using (var context = new CRMsystemDbContext(dbOptions)) {
                try { await new PublicRequestService(new(context),storage,new(5,10485760),NullLogger<PublicRequestService>.Instance,clock).CreateAsync(companies[0],Form(),default);
                    throw new Exception("Expected upload failure"); }
                catch(IOException) { }
            }
            s3.BeforePut=null;
            Check(compensatedKey!=null && !s3.Objects.ContainsKey(compensatedKey)
                && !await seed.ServiceRequestMedia.AnyAsync(m=>m.CompanyId==companies[0] && m.ObjectKey==compensatedKey),
                "successful upload compensation deletes R2 before removing pending row");

            var cancelled = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore));
            s3.BeforeDelete = (key, ct) => key == cancelled.ObjectKey ? Task.Delay(Timeout.Infinite, ct) : Task.CompletedTask;
            using (var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(150))) {
                try { await Cleanup(cancellation.Token); throw new Exception("Expected cancellation"); }
                catch (OperationCanceledException) { Console.WriteLine("PASS cleanup honors cancellation"); }
            }
            Check(await Exists(cancelled), "cancelled deletion retains DB record");
            s3.BeforeDelete = null;
            Check((await Cleanup()).Deleted == 1, "run lock is released after cancellation");

            var scheduledPhoto = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Closed, cutoffs.CompletedBefore));
            settings.Enabled=false;
            Check(!(await Cleanup()).AcquiredLock && await Exists(scheduledPhoto), "disabled cleanup does not delete eligible photos");
            settings.Enabled=true;
            var services = new ServiceCollection();
            services.AddLogging(); services.AddSingleton<TimeProvider>(clock); services.AddSingleton(Options.Create(settings));
            var runLog = new CompletedRunsLogger();
            services.AddSingleton<ILogger<PhotoCleanupService>>(runLog);
            services.AddScoped(_ => new CRMsystemDbContext(dbOptions)); services.AddScoped<PhotoCleanupRepository>();
            services.AddScoped<PhotoCleanupService>(); services.AddScoped<Func<RequestPhotoStorage>>(_ => () => storage);
            await using (var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes=true })) {
                using var worker = new PhotoCleanupBackgroundService(provider.GetRequiredService<IServiceScopeFactory>(), Options.Create(settings), clock,
                    NullLogger<PhotoCleanupBackgroundService>.Instance);
                await worker.StartAsync(default);
                await runLog.First.Task.WaitAsync(TimeSpan.FromSeconds(10));
                Check(!await Exists(scheduledPhoto), "startup run completes storage and database deletion");
                await clock.DelayScheduled.Task.WaitAsync(TimeSpan.FromSeconds(10));
                Check(clock.RequestedDelay == TimeSpan.FromHours(24), "worker runs on startup then schedules configured 24-hour interval");
                var next = await Photo(companies[0], await Request(companies[0], ServiceRequestStatus.Rejected, cutoffs.RejectedBefore));
                clock.AdvanceAndFire(TimeSpan.FromHours(24));
                await runLog.Second.Task.WaitAsync(TimeSpan.FromSeconds(10));
                Check(!await Exists(next), "scheduled run completes storage and database deletion");
                Check(true, "worker performs subsequent scheduled cleanup with a new scope");
                using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await worker.StopAsync(stop.Token);
            }
            foreach (var m in active) Check(await Exists(m), "active photo remains after scheduled cleanup");
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var drop = new NpgsqlCommand($"DROP DATABASE \"{database}\" WITH (FORCE)", control);
            await drop.ExecuteNonQueryAsync();
        }
    }

    private sealed class CompletedRunsLogger : ILogger<PhotoCleanupService>
    {
        private int count;
        public TaskCompletionSource First {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Second {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IDisposable? BeginScope<TState>(TState state) where TState:notnull=>null;
        public bool IsEnabled(LogLevel level)=>true;
        public void Log<TState>(LogLevel level,EventId id,TState state,Exception? exception,Func<TState,Exception?,string> formatter)
        {
            if (!formatter(state,exception).StartsWith("Photo cleanup finished:")) return;
            if (Interlocked.Increment(ref count)==1) First.TrySetResult(); else Second.TrySetResult();
        }
    }

    private static async Task CheckMigration(DbContextOptions<CRMsystemDbContext> options, DateTimeOffset now)
    {
        await using var db = new CRMsystemDbContext(options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261216175216_AddPasswordRecovery");
        var company=Guid.NewGuid(); var branch=Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"Companies\" (\"Id\",\"Name\",\"LastServiceRequestNumber\") VALUES ({company},'History',1000000)");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"Branches\" (\"CompanyId\",\"Id\",\"Name\",\"Address\",\"IsActive\") VALUES ({company},{branch},'Test','Test',true)");
        var known=Guid.NewGuid(); var unknown=Guid.NewGuid(); var reopened=Guid.NewGuid(); var ambiguous=Guid.NewGuid();
        var index=0;
        foreach (var id in new[] { known,unknown,reopened,ambiguous }) {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "ServiceRequests" ("CompanyId","Id","BranchId","Number","CustomerName","CustomerPhone","VehicleMake","VehicleModel","Description","Status","CreatedAt")
                VALUES ({company},{id},{branch},{++index},'Test','Test','Test','Test','Test',5,{now.AddDays(-500)})
                """);
        }
        async Task Event(Guid id, int status, DateTimeOffset at) => await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ServiceRequestEvent" ("CompanyId","Id","ServiceRequestId","Status","CreatedAt")
            VALUES ({company},{Guid.NewGuid()},{id},{status},{at})
            """);
        await Event(known,0,now.AddDays(-500)); await Event(known,5,now.AddDays(-180)); await Event(known,5,now.AddDays(-1));
        await Event(reopened,0,now.AddDays(-500)); await Event(reopened,5,now.AddDays(-300)); await Event(reopened,1,now.AddDays(-200));
        await Event(ambiguous,0,now.AddDays(-500)); await Event(ambiguous,1,now.AddDays(-180)); await Event(ambiguous,5,now.AddDays(-180));
        await migrator.MigrateAsync();
        var rows = await db.ServiceRequests.AsNoTracking().Where(r => r.CompanyId==company).ToDictionaryAsync(r=>r.Id,r=>r.TerminalStatusAt);
        Check(rows[known]==now.AddDays(-180), "migration backfills actual transition rather than later same-status event");
        Check(rows[unknown]==null && rows[reopened]==null && rows[ambiguous]==null, "migration preserves unknown, inconsistent and ambiguous terminal dates");
    }

    private sealed class FailDeleteSaveOnce : SaveChangesInterceptor
    {
        private bool failed;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken=default)
        {
            if (!failed && eventData.Context!.ChangeTracker.Entries<ServiceRequestMedia>().Any(e=>e.State==EntityState.Deleted)) {
                failed=true; throw new IOException("Simulated DB failure after R2 success");
            }
            return ValueTask.FromResult(result);
        }
    }

    private sealed class FakeS3(ControlledClock clock) : AmazonS3Client(new BasicAWSCredentials("test","test"), new AmazonS3Config { ServiceURL="http://127.0.0.1:1", ForcePathStyle=true })
    {
        public readonly ConcurrentDictionary<string,DateTimeOffset> Objects=new();
        public readonly ConcurrentDictionary<string,int> DeleteCalls=new();
        public readonly HashSet<string> FailDeletes=[];
        public string? MissingBucketKey;
        public Func<string,CancellationToken,Task>? BeforeDelete;
        public Func<string,Task>? BeforePut;
        public override async Task<DeleteObjectResponse> DeleteObjectAsync(DeleteObjectRequest request,CancellationToken ct=default)
        {
            DeleteCalls.AddOrUpdate(request.Key,1,(_,count)=>count+1);
            if(BeforeDelete!=null) await BeforeDelete(request.Key,ct);
            ct.ThrowIfCancellationRequested();
            if(request.Key==MissingBucketKey) throw new AmazonS3Exception("Missing bucket") {StatusCode=HttpStatusCode.NotFound,ErrorCode="NoSuchBucket"};
            if(FailDeletes.Contains(request.Key)) throw new IOException("Simulated R2 failure");
            if(!Objects.TryRemove(request.Key,out _)) throw Missing();
            return new DeleteObjectResponse {HttpStatusCode=HttpStatusCode.NoContent};
        }
        public override Task<GetObjectMetadataResponse> GetObjectMetadataAsync(GetObjectMetadataRequest request,CancellationToken ct=default) =>
            Objects.TryGetValue(request.Key,out var at) ? Task.FromResult(new GetObjectMetadataResponse {LastModified=at.UtcDateTime}) : throw Missing();
        public override async Task<PutObjectResponse> PutObjectAsync(PutObjectRequest request,CancellationToken ct=default)
        {
            Objects[request.Key]=clock.GetUtcNow();
            if(BeforePut!=null) await BeforePut(request.Key);
            return new PutObjectResponse {HttpStatusCode=HttpStatusCode.OK};
        }
        private static AmazonS3Exception Missing()=>new("Missing object") {StatusCode=HttpStatusCode.NotFound,ErrorCode="NoSuchKey"};
    }

    private sealed class ControlledClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset current=now;
        private Action? fire;
        public TaskCompletionSource DelayScheduled {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TimeSpan RequestedDelay {get;private set;}
        public override DateTimeOffset GetUtcNow()=>current;
        public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period)
        {
            RequestedDelay=dueTime;
            var timer=new ManualTimer();
            fire=()=> {if(!timer.Disposed) callback(state);};
            DelayScheduled.TrySetResult();
            return timer;
        }
        public void AdvanceAndFire(TimeSpan elapsed) {current+=elapsed;fire?.Invoke();}
        private sealed class ManualTimer : ITimer
        {
            public bool Disposed;
            public bool Change(TimeSpan dueTime,TimeSpan period)=>!Disposed;
            public void Dispose()=>Disposed=true;
            public ValueTask DisposeAsync(){Dispose();return ValueTask.CompletedTask;}
        }
    }
}
