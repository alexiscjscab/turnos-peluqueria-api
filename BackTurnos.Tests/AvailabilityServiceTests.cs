using Microsoft.EntityFrameworkCore;
using Xunit;
using BackTurnos.Application.Domain;
using BackTurnos.Application.Services;
using BackTurnos.Infrastructure.Data;

namespace BackTurnos.Tests;

public sealed class AvailabilityServiceTests
{
    [Fact]
    public async Task GetSlots_ExcludesOverlappingAppointmentsAndBlockedTime()
    {
        var options = new DbContextOptionsBuilder<SalonDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new SalonDbContext(options);
        var professional = new StaffMember { Name = "Peluquero", Email = "p@example.test", Role = "Professional" };
        var service = new SalonService { Name = "Corte", DurationMinutes = 30, Price = 100 };
        db.Staff.Add(professional);
        db.Services.Add(service);
        db.Schedules.Add(new WeeklySchedule
        {
            ProfessionalId = professional.Id,
            DayOfWeek = DayOfWeek.Monday,
            OpensAt = TimeSpan.FromHours(9),
            ClosesAt = TimeSpan.FromHours(10).Add(TimeSpan.FromMinutes(15))
        });
        var date = new DateOnly(2026, 1, 5);
        db.Appointments.Add(new Appointment
        {
            ProfessionalId = professional.Id,
            ServiceId = service.Id,
            CustomerName = "Cliente",
            CustomerEmail = "client@example.test",
            StartsAtUtc = new DateTimeOffset(2026, 1, 5, 9, 0, 0, TimeSpan.Zero),
            EndsAtUtc = new DateTimeOffset(2026, 1, 5, 9, 30, 0, TimeSpan.Zero),
            ManagementTokenHash = "hash"
        });
        db.TimeBlocks.Add(new TimeBlock
        {
            ProfessionalId = professional.Id,
            StartsAtUtc = new DateTimeOffset(2026, 1, 5, 9, 30, 0, TimeSpan.Zero),
            EndsAtUtc = new DateTimeOffset(2026, 1, 5, 9, 45, 0, TimeSpan.Zero)
        });
        await db.SaveChangesAsync();

        var serviceUnderTest = new AvailabilityService(db, TimeZoneInfo.Utc, new FrozenTimeProvider(new DateTimeOffset(2026, 1, 5, 8, 0, 0, TimeSpan.Zero)));
        var result = await serviceUnderTest.GetSlotsAsync(date, service.Id, professional.Id, CancellationToken.None);

        Assert.Collection(result,
            slot => Assert.Equal(new DateTimeOffset(2026, 1, 5, 9, 45, 0, TimeSpan.Zero), slot.StartsAt));
    }

    private sealed class FrozenTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
