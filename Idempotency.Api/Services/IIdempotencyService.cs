using Idempotency.Api.Model;

namespace Idempotency.Api.Services
{
    public interface IIdempotencyService
    {
        // Fetches an existing key record.
        Task<IdempotencyKey> GetKeyAsync(string key);

        // Checks key existence and concurrency, then creates a new record if not found.
        // Throws a ConflictException if the key is already processing.
        Task<IdempotencyKey> InitializeKeyAsync(string key, string requestPath, string requestBodyHash, string requestParameters);

        // Updates the key with the final response details.
        Task SaveResponseAsync(IdempotencyKey key, int statusCode, string body, string contentType);

        // Compares the current request with the stored request.
        bool IsRequestMatch(IdempotencyKey key, string requestBodyHash, string requestParameters);
    }
}
