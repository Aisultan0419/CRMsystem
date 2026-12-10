using Microsoft.EntityFrameworkCore;
using CRMsystem.Models;

namespace CRMsystem.Data;

public sealed class CRMsystemDbContext(DbContextOptions<CRMsystemDbContext> options)
    : DbContext(options)
{
    public DbSet<Company> Companies => Set<Company>();

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Company>(entity =>
        {
            entity.ToTable("Companies");
            entity.HasKey(company => company.Id);
            entity.Property(company => company.Name).IsRequired();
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
