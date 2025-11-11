using Microsoft.AspNetCore.Mvc;

namespace Idempotency.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PaymentsController : ControllerBase
    {
        private readonly ILogger<PaymentsController> _logger;

        public PaymentsController(ILogger<PaymentsController> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Represents the simple request body for a payment.
        /// </summary>
        public record PaymentRequest(int Amount, string Currency, string Description);

        /// <summary>
        /// Processes a new payment attempt. This endpoint is protected by IdempotencyMiddleware.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CreatePayment([FromBody] PaymentRequest request)
        {
            // Simulate a delay (e.g., calling a third-party payment gateway)
            await Task.Delay(500);

            _logger.LogInformation("Processing payment for Amount: {Amount}", request.Amount);

            // --- Simulated Idempotency Testing Logic ---

            // 1. Simulate a transient 500 error that should be saved and replayed
            if (request.Amount == 500)
            {
                _logger.LogError("Simulated transient 500 error for key replay.");
                // The Idempotency Middleware will capture this 500 status and save it.
                // Subsequent requests with the same key will replay this 500 error.
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    Error = "payment_processing_failure",
                    Message = "Simulated transient failure during payment gateway communication."
                });
            }

            // 2. Simulate a successful creation (201 Created)
            if (request.Amount > 0)
            {
                var response = new
                {
                    Id = Guid.NewGuid().ToString(),
                    Status = "succeeded",
                    Amount = request.Amount,
                    Currency = request.Currency,
                    Created = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };

                _logger.LogInformation("Payment succeeded. ID: {Id}", response.Id);
                return StatusCode(StatusCodes.Status201Created, response);
            }

            // 3. Simulated validation failure (happens before the successful path)
            return BadRequest(new
            {
                Error = "invalid_request",
                Message = "Amount must be greater than zero."
            });
        }
    }
}
