using BackTurnos.Application.Domain;
using BackTurnos.Application.Services;
using Microsoft.EntityFrameworkCore;

namespace BackTurnos.Infrastructure.Data;

public sealed class SalonDbContext(DbContextOptions<SalonDbContext> options) : DbContext(options), ISalonDbContext
{
    public DbSet<StaffMember> Staff => Set<StaffMember>();
    public DbSet<SalonService> Services => Set<SalonService>();
    public DbSet<WeeklySchedule> Schedules => Set<WeeklySchedule>();
    public DbSet<TimeBlock> TimeBlocks => Set<TimeBlock>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StaffMember>().HasIndex(x => x.Email).IsUnique();
        modelBuilder.Entity<StaffMember>().Property(x => x.Email).HasMaxLength(320);
        modelBuilder.Entity<StaffMember>().Property(x => x.Name).HasMaxLength(120);
        modelBuilder.Entity<StaffMember>().Property(x => x.Role).HasMaxLength(24);
        modelBuilder.Entity<SalonService>().Property(x => x.Name).HasMaxLength(120);
        modelBuilder.Entity<SalonService>().Property(x => x.Price).HasPrecision(10, 2);
        modelBuilder.Entity<WeeklySchedule>().HasIndex(x => new { x.ProfessionalId, x.DayOfWeek }).IsUnique();
        modelBuilder.Entity<TimeBlock>().HasIndex(x => new { x.ProfessionalId, x.StartsAtUtc, x.EndsAtUtc });
        modelBuilder.Entity<Appointment>().HasIndex(x => new { x.ProfessionalId, x.StartsAtUtc, x.EndsAtUtc, x.Status });
        modelBuilder.Entity<Appointment>().HasIndex(x => x.ManagementTokenHash);
        modelBuilder.Entity<Appointment>().Property(x => x.CustomerName).HasMaxLength(120);
        modelBuilder.Entity<Appointment>().Property(x => x.CustomerEmail).HasMaxLength(320);
        modelBuilder.Entity<Appointment>().Property(x => x.CustomerPhone).HasMaxLength(32);
        modelBuilder.Entity<Appointment>().Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
    }
}
