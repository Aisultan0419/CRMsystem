using Microsoft.EntityFrameworkCore;
using CRMsystem.Models;

namespace CRMsystem.Data;

public sealed class CRMsystemDbContext(DbContextOptions<CRMsystemDbContext> options)
    : DbContext(options)
{
    public DbSet<Company> Companies => Set<Company>();

    public DbSet<RecoveryRateBucket> RecoveryRateBuckets => Set<RecoveryRateBucket>();

    public DbSet<User> Users => Set<User>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<ServiceBay> ServiceBays => Set<ServiceBay>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<ServiceRequestMedia> ServiceRequestMedia => Set<ServiceRequestMedia>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RecoveryRateBucket>().HasKey(x => x.Key);
        modelBuilder.Entity<Company>(entity =>
        {
            entity.ToTable("Companies");
            entity.HasKey(company => company.Id);
            entity.Property(company => company.Name).IsRequired();
            entity.Property(company => company.LastServiceRequestNumber).HasDefaultValue(0L);
        });

        modelBuilder.Entity<Branch>(entity =>
        {
            entity.HasKey(branch => new { branch.CompanyId, branch.Id });
            entity.HasOne<Company>().WithMany().HasForeignKey(branch => branch.CompanyId);
        });

        modelBuilder.Entity<ServiceBay>(entity =>
        {
            entity.HasKey(bay => new { bay.CompanyId, bay.Id });
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(bay => new { bay.CompanyId, bay.BranchId });
            entity.HasIndex(bay => new { bay.CompanyId, bay.BranchId, bay.Number }).IsUnique();
            entity.Property(bay => bay.IsBusy).HasDefaultValue(false);
        });

        modelBuilder.Entity<ServiceRequest>(entity =>
        {
            entity.HasKey(r => new { r.CompanyId, r.Id });
            entity.HasIndex(r => new { r.CompanyId, r.Number }).IsUnique();
            entity.HasIndex(r => new { r.CompanyId, r.Status, r.TerminalStatusAt });
            entity.HasOne(r => r.Branch).WithMany().HasForeignKey(r => new { r.CompanyId, r.BranchId });
        });
        modelBuilder.Entity<ServiceRequest>().Property(r => r.ClientTokenHash).HasMaxLength(32);
        modelBuilder.Entity<ServiceRequest>().HasOne<ServiceBay>().WithMany()
            .HasForeignKey(r => new { r.CompanyId, r.ServiceBayId }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ServiceBay>().HasOne<ServiceRequest>().WithMany()
            .HasForeignKey(b => new { b.CompanyId, b.OccupiedByRequestId }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ServiceRequestEmployee>(entity =>
        {
            entity.HasKey(e => new { e.CompanyId, e.ServiceRequestId, e.EmployeeId });
            entity.HasOne<ServiceRequest>().WithMany(r => r.Employees)
                .HasForeignKey(e => new { e.CompanyId, e.ServiceRequestId });
            entity.HasOne(e => e.Employee).WithMany().HasPrincipalKey(u => new { u.CompanyId, u.Id })
                .HasForeignKey(e => new { e.CompanyId, e.EmployeeId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ServiceRequestEvent>(entity =>
        {
            entity.HasKey(e => new { e.CompanyId, e.Id });
            entity.HasOne<ServiceRequest>().WithMany(r => r.Events)
                .HasForeignKey(e => new { e.CompanyId, e.ServiceRequestId });
            entity.HasOne(e => e.Employee).WithMany().HasPrincipalKey(u => new { u.CompanyId, u.Id })
                .HasForeignKey(e => new { e.CompanyId, e.EmployeeId }).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ServiceRequestMedia>(entity =>
        {
            entity.HasKey(m => new { m.CompanyId, m.Id });
            entity.Property(m => m.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(m => new { m.CompanyId, m.CreatedAt }).HasFilter("\"ServiceRequestId\" IS NULL");
            entity.HasOne<Company>().WithMany().HasForeignKey(m => m.CompanyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(m => m.ServiceRequest).WithMany(r => r.Media)
                .HasForeignKey(m => new { m.CompanyId, m.ServiceRequestId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(user => user.Id);
            entity.HasIndex(user => new { user.CompanyId, user.Id }).IsUnique();
            entity.Property<string>("NormalizedEmail")
                .HasComputedColumnSql("lower(btrim(\"Email\"))", stored: true);
            entity.HasIndex("NormalizedEmail").IsUnique();
            entity.Property(user => user.FullName).IsRequired();
            entity.Property(user => user.Email).IsRequired();
            entity.Property(user => user.PasswordHash).IsRequired();
            entity.Property(user => user.Role).HasConversion<int>().IsRequired();
            entity.Property(user => user.IsActive).IsRequired();
            entity.HasOne<Company>()
                .WithMany()
                .HasForeignKey(user => user.CompanyId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
