namespace Idempotency.Api.Model
{
    public class IdempotencyKey
    {
        public string Key { get; set; } = null!; // The Idempotency-Key from the header (up to 255 chars)
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string RequestBodyHash { get; set; } = null!; // Hash of the request body/parameters
        public string RequestPath { get; set; } = null!;
        public string RequestParameters { get; set; } = null!; // Store key request parameters/body for comparison
        public int? ResponseStatusCode { get; set; }
        public string? ResponseBody { get; set; }
        public string? ResponseContentType { get; set; }
        public DateTime? ResponseSavedAt { get; set; }
        public bool IsProcessing { get; set; } = false; // To handle concurrent requests (Distributed Lock alternative)
    }
}
