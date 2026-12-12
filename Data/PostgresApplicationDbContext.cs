using Microsoft.EntityFrameworkCore;

namespace CampusOne.Data
{
    /// <summary>
    /// PostgreSQL / Supabase provider DbContext sharing the full domain model with ApplicationDbContext
    /// while isolating PostgreSQL migrations under Migrations/PostgreSql.
    /// </summary>
    public class PostgresApplicationDbContext : ApplicationDbContext
    {
        public PostgresApplicationDbContext(DbContextOptions<PostgresApplicationDbContext> options)
            : base(options)
        {
        }
    }
}

