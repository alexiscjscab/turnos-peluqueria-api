using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BackTurnos.Infrastructure.Data;

public sealed class DesignTimeSalonDbContextFactory : IDesignTimeDbContextFactory<SalonDbContext>
{
    public SalonDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Server=localhost;Database=SalonTurnos;Integrated Security=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<SalonDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        return new SalonDbContext(options);
    }
}
