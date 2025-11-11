using Idempotency.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Idempotency.Api.BackgroundServices
{
    public class IdempotencyPruningService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<IdempotencyPruningService> _logger;
        private readonly TimeSpan _pruneInterval = TimeSpan.FromHours(1); // Check every hour
        private readonly TimeSpan _keyLifetime = TimeSpan.FromHours(24);  // Keys older than 24h are deleted

        public IdempotencyPruningService(
            IServiceProvider serviceProvider,
            ILogger<IdempotencyPruningService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Idempotency Pruning Service started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await PruneOldKeys(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "An error occurred while pruning idempotency keys.");
                }

                // Wait for the next interval
                await Task.Delay(_pruneInterval, stoppingToken);
            }

            _logger.LogInformation("Idempotency Pruning Service stopped.");
        }

        private async Task PruneOldKeys(CancellationToken stoppingToken)
        {
            // Use a scope to resolve DbContext, as background services run outside 
            // the standard request scope.
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var cutoffTime = DateTime.UtcNow.Subtract(_keyLifetime);

            // EF Core 7+ supports execute update/delete commands without loading entities, 
            // which is highly efficient for bulk deletion.
            var keysPruned = await context.IdempotencyKeys
                .Where(k => k.CreatedAt < cutoffTime)
                .ExecuteDeleteAsync(stoppingToken);

            if (keysPruned > 0)
            {
                _logger.LogInformation("Successfully pruned {Count} idempotency keys older than {Lifetime} hours.",
                    keysPruned, _keyLifetime.TotalHours);
            }
        }
    }
}
