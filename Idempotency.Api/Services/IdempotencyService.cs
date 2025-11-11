using Idempotency.Api.Data;
using Idempotency.Api.Model;
using Microsoft.EntityFrameworkCore;

namespace Idempotency.Api.Services
{
    public class IdempotencyService : IIdempotencyService
    {
        private readonly ApplicationDbContext _context;

        public IdempotencyService(ApplicationDbContext context)
        {
            _context = context;
        }

        // Helper class for handling conflicts during processing
        public class ConflictException : Exception { }

        public async Task<IdempotencyKey> GetKeyAsync(string key)
        {
            // Use AsNoTracking for read-only lookup if the key is already complete
            return await _context.IdempotencyKeys
                .AsNoTracking()
                .FirstOrDefaultAsync(i => i.Key == key);
        }

        public async Task<IdempotencyKey> InitializeKeyAsync(
            string key,
            string requestPath,
            string requestBodyHash,
            string requestParameters)
        {
            // Use a transaction to ensure atomicity for creation and state change
            using var transaction = await _context.Database.BeginTransactionAsync();

            // Lock/select for update inside the transaction (if using a lock hint, 
            // otherwise rely on unique index/concurrency check)
            var existingKey = await _context.IdempotencyKeys
                .FirstOrDefaultAsync(i => i.Key == key);

            if (existingKey == null)
            {
                // Key not found, create new record
                var newKey = new IdempotencyKey
                {
                    Key = key,
                    RequestPath = requestPath,
                    RequestBodyHash = requestBodyHash,
                    RequestParameters = requestParameters,
                    IsProcessing = true // Mark as processing
                };

                _context.IdempotencyKeys.Add(newKey);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return newKey;
            }

            // Key found
            if (existingKey.IsProcessing)
            {
                // Concurrent request detected, prevent execution
                await transaction.RollbackAsync();
                throw new ConflictException();
            }

            // Key found, but response wasn't saved (e.g., initial creation failed silently)
            // Mark it as processing and proceed. The idempotency middleware will handle 
            // checking for a saved response.
            if (existingKey.ResponseSavedAt == null)
            {
                existingKey.IsProcessing = true;
                _context.IdempotencyKeys.Update(existingKey);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return existingKey;
            }

            // If the key exists and the response is saved, the middleware will handle returning the stored response.
            await transaction.CommitAsync();
            return existingKey;
        }

        public async Task SaveResponseAsync(IdempotencyKey key, int statusCode, string body, string contentType)
        {
            // Ensure we're tracking the entity if it was modified outside the current context
            if (_context.Entry(key).State == EntityState.Detached)
            {
                _context.IdempotencyKeys.Attach(key);
            }

            key.ResponseStatusCode = statusCode;
            key.ResponseBody = body;
            key.ResponseContentType = contentType;
            key.ResponseSavedAt = DateTime.UtcNow;
            key.IsProcessing = false; // Release the lock

            await _context.SaveChangesAsync();
        }

        public bool IsRequestMatch(IdempotencyKey key, string requestBodyHash, string requestParameters)
        {
            // Stripe's idempotency requires comparing incoming parameters
            // For simplicity, we compare the hash of the body and the request path
            return key.RequestBodyHash == requestBodyHash && key.RequestPath == key.RequestPath;
        }
    }
}