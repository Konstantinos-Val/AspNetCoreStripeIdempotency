using Idempotency.Api.Model;
using Idempotency.Api.Services;
using System.Security.Cryptography;
using System.Text;

namespace Idempotency.Api.MIddleware
{
    public class IdempotencyMiddleware
    {
        private const string IdempotencyHeaderKey = "Idempotency-Key";
        private readonly RequestDelegate _next;
        private readonly ILogger<IdempotencyMiddleware> _logger;

        public IdempotencyMiddleware(RequestDelegate next, ILogger<IdempotencyMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context, IIdempotencyService idempotencyService)
        {
            var request = context.Request;

            // 1. Check HTTP Method
            if (request.Method is not ("POST" or "PUT" or "PATCH"))
            {
                await _next(context);
                return;
            }

            // 2. Extract Key
            if (!request.Headers.TryGetValue(IdempotencyHeaderKey, out var headerValues) ||
                string.IsNullOrWhiteSpace(headerValues.ToString()))
            {
                // No idempotency key provided, proceed normally.
                await _next(context);
                return;
            }

            var idempotencyKey = headerValues.ToString();

            // 3. Buffer Request Body for Hashing and possible re-reading
            request.EnableBuffering();

            using var reader = new StreamReader(request.Body, Encoding.UTF8, true, 1024, true);
            var requestBody = await reader.ReadToEndAsync();
            request.Body.Position = 0; // Rewind the stream for the next middleware/controller

            // 4. Calculate Request Hash (or use the raw body for simplicity if it's small)
            var requestBodyHash = CalculateSha256Hash(requestBody);
            var requestPath = request.Path.Value;
            var requestParameters = requestBody; // Store the full body as parameters for comparison

            IdempotencyKey keyRecord;

            try
            {
                // Try to initialize the key record (will check for existing records and concurrent processing)
                keyRecord = await idempotencyService.InitializeKeyAsync(
                    idempotencyKey, requestPath, requestBodyHash, requestParameters);
            }
            catch (IdempotencyService.ConflictException)
            {
                // 409 Conflict: A concurrent request is currently processing this key.
                _logger.LogWarning("Concurrent request detected for Idempotency Key: {Key}", idempotencyKey);
                context.Response.StatusCode = StatusCodes.Status409Conflict;
                await context.Response.WriteAsync("A request with this key is already processing. Please retry later.");
                return;
            }
            catch (Exception ex)
            {
                // Handle database or unexpected errors
                _logger.LogError(ex, "Failed to initialize Idempotency Key: {Key}", idempotencyKey);
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                return;
            }

            // 5. Check if a successful or failed response is already saved
            if (keyRecord.ResponseSavedAt.HasValue)
            {
                // 5a. Compare incoming request parameters with stored parameters
                if (!idempotencyService.IsRequestMatch(keyRecord, requestBodyHash, requestParameters))
                {
                    // 400 Bad Request: Parameters don't match (Stripe's safeguard)
                    _logger.LogWarning("Request parameter mismatch for Idempotency Key: {Key}", idempotencyKey);
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    await context.Response.WriteAsync("The request parameters do not match the parameters of the original request for this Idempotency-Key.");
                    return;
                }

                // 5b. Return the stored response
                _logger.LogInformation("Returning stored response for Idempotency Key: {Key}", idempotencyKey);
                context.Response.StatusCode = keyRecord.ResponseStatusCode ?? StatusCodes.Status500InternalServerError;
                context.Response.ContentType = keyRecord.ResponseContentType ?? "application/json";

                if (!string.IsNullOrEmpty(keyRecord.ResponseBody))
                {
                    await context.Response.WriteAsync(keyRecord.ResponseBody);
                }
                return;
            }

            // --- Execute the API endpoint ---

            // Replace the response body stream to capture the output
            var originalBodyStream = context.Response.Body;
            using var responseBody = new MemoryStream();
            context.Response.Body = responseBody;

            try
            {
                await _next(context); // Execute the rest of the pipeline (controller action)

                // 6. Capture and save the final response (including success or 500 error)
                context.Response.Body.Seek(0, SeekOrigin.Begin);
                var responseReader = new StreamReader(context.Response.Body);
                var responseText = await responseReader.ReadToEndAsync();

                await idempotencyService.SaveResponseAsync(
                    keyRecord,
                    context.Response.StatusCode,
                    responseText,
                    context.Response.ContentType
                );

                // Copy the captured response back to the original response stream
                context.Response.Body.Seek(0, SeekOrigin.Begin);
                await responseBody.CopyToAsync(originalBodyStream);
            }
            catch (Exception ex)
            {
                // IMPORTANT: If an unhandled exception occurs *before* saving the response, 
                // the Key record remains in 'IsProcessing=true' or 'ResponseSavedAt=null' state.
                // This is acceptable, as the client can retry the request, and the key 
                // initialization will reuse the record and mark it as 'IsProcessing=true' 
                // again until a final response is saved. Stripe's documentation allows retries
                // if incoming parameters fail validation or conflict occurs *before* endpoint execution.
                _logger.LogError(ex, "Error occurred during API execution for Idempotency Key: {Key}", idempotencyKey);

                // Re-throw the exception to let the built-in ASP.NET error handling middleware (if any) handle it.
                throw;
            }
            finally
            {
                context.Response.Body = originalBodyStream; // Restore the original stream
            }
        }

        // Helper function to create a cryptographic hash of the request body
        private static string CalculateSha256Hash(string rawData)
        {
            using var sha256 = SHA256.Create();
            var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(rawData));
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }
    }
}
