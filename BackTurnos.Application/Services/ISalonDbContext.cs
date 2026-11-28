using BackTurnos.Application.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace BackTurnos.Application.Services;

public interface ISalonDbContext
{
    DbSet<StaffMember> Staff { get; }
    DbSet<SalonService> Services { get; }
    DbSet<WeeklySchedule> Schedules { get; }
    DbSet<TimeBlock> TimeBlocks { get; }
    DbSet<Appointment> Appointments { get; }
    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
