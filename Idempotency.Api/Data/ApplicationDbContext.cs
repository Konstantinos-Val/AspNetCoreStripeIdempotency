using Idempotency.Api.Model;
using Microsoft.EntityFrameworkCore;

namespace Idempotency.Api.Data
{
    public class ApplicationDbContext : DbContext
    {
        public DbSet<IdempotencyKey> IdempotencyKeys { get; set; }

        // Essential constructor for EF Core tooling and DI
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<IdempotencyKey>()
                .HasKey(i => i.Key); // Set the Idempotency Key as the primary key

            // Ensure a unique index on Key for fast lookups and concurrent handling
            modelBuilder.Entity<IdempotencyKey>()
                .HasIndex(i => i.Key)
                .IsUnique();

            // Configure cleanup based on the 24-hour expiration (can use a background service or SQL job)
            // For demonstration, we'll rely on the application logic for pruning.
        }
    }
}
