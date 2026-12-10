using Microsoft.EntityFrameworkCore;
using CRMsystem.Models;

namespace CRMsystem.Data;

public sealed class CRMsystemDbContext(DbContextOptions<CRMsystemDbContext> options)
    : DbContext(options)
{
    public DbSet<Company> Companies => Set<Company>();

    public DbSet<User> Users => Set<User>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<ServiceBay> ServiceBays => Set<ServiceBay>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Company>(entity =>
        {
            entity.ToTable("Companies");
            entity.HasKey(company => company.Id);
            entity.Property(company => company.Name).IsRequired();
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
