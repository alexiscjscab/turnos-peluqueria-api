using BackTurnos.Application.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BackTurnos.Infrastructure.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SalonDbContext>();
        await db.Database.MigrateAsync(cancellationToken);

        if (await db.Staff.AnyAsync(x => x.Role == "Owner", cancellationToken)) return;

        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var email = configuration["Owner:Email"]?.Trim().ToLowerInvariant();
        var password = configuration["Owner:Password"];
        var name = configuration["Owner:Name"]?.Trim();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || password.Length < 12 || string.IsNullOrWhiteSpace(name))
        {
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer")
                .LogWarning("No existe un usuario dueño. Configure Owner__Email, Owner__Password (mínimo 12 caracteres) y Owner__Name para el primer inicio.");
            return;
        }

        var owner = new StaffMember { Name = name, Email = email, Role = "Owner" };
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<StaffMember>>();
        owner.PasswordHash = hasher.HashPassword(owner, password);
        db.Staff.Add(owner);
        await db.SaveChangesAsync(cancellationToken);
    }
}
