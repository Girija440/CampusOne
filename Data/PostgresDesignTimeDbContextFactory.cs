using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CampusOne.Data
{
    /// <summary>
    /// Enables EF Core CLI migration tooling for PostgresApplicationDbContext regardless of runtime DatabaseSettings:UseSupabase.
    /// </summary>
    public class PostgresDesignTimeDbContextFactory : IDesignTimeDbContextFactory<PostgresApplicationDbContext>
    {
        public PostgresApplicationDbContext CreateDbContext(string[] args)
        {
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

            var config = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: true)
                .AddJsonFile("appsettings.Development.json", optional: true)
                .AddUserSecrets<PostgresDesignTimeDbContextFactory>(optional: true)
                .AddEnvironmentVariables()
                .Build();

            var conn = config.GetConnectionString("SupabaseConnection");
            if (string.IsNullOrWhiteSpace(conn))
            {
                // Placeholder used strictly for offline EF migration scaffolding when SupabaseConnection is unset.
                conn = "Host=localhost;Database=campusone_design;Username=postgres;Password=postgres";
            }

            var optionsBuilder = new DbContextOptionsBuilder<PostgresApplicationDbContext>();
            optionsBuilder.UseNpgsql(conn);
            return new PostgresApplicationDbContext(optionsBuilder.Options);
        }
    }
}

