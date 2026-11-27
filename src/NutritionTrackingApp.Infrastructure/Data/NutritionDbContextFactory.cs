using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace NutritionTrackingApp.Infrastructure.Data;

public class NutritionDbContextFactory : IDesignTimeDbContextFactory<NutritionDbContext>
{
    private const string DefaultDesignTimeConnectionString =
        "Server=(localdb)\\mssqllocaldb;Database=NutritionTrackingDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

    public NutritionDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? DefaultDesignTimeConnectionString;

        var optionsBuilder = new DbContextOptionsBuilder<NutritionDbContext>();
        optionsBuilder.UseSqlServer(
            connectionString,
            sqlOptions => sqlOptions.MigrationsAssembly(typeof(NutritionDbContext).Assembly.FullName));

        return new NutritionDbContext(optionsBuilder.Options);
    }
}
