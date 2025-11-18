# 🛡️ ASP.NET Core Stripe-like Idempotency Middleware

This project demonstrates a robust, production-ready implementation of an **Idempotency Middleware** for ASP.NET Core (using .NET 10), mirroring the functionality of the [Stripe API's idempotency key system](https://stripe.com/docs/api/idempotent_requests).

This system allows clients to safely retry requests (like payment creations) without risking duplicate operations, even in the event of transient network or server errors.

---

## 🚀 Demo Highlights

* **Idempotency Key Handling:** Intercepts the `Idempotency-Key` header for `POST`, `PUT`, and `PATCH` requests.
* **Database Persistence:** Uses **Entity Framework Core 10** and **SQL Server LocalDB** to store the request details and the final response (status code and body).
* **Response Replay:** For subsequent retries with the same key, it returns the **exact same stored response**, including success (`201 Created`) or internal server errors (`500 Internal Server Error`), without re-executing the controller logic.
* **Safety Check:** Compares the request body/parameters of the retry attempt against the original request and returns a **`400 Bad Request`** if they do not match, preventing accidental misuse.
* **Concurrency Control:** Utilizes database transactions and an `IsProcessing` flag to handle concurrent requests using the same key, returning a **`409 Conflict`** to the client.

---

## 🛠️ Technology Stack

* **Framework:** ASP.NET Core 10
* **Database:** SQL Server LocalDB
* **ORM:** Entity Framework Core 10
* **Implementation:** Custom ASP.NET Core Middleware and a dedicated `IIdempotencyService`.

---

## 🏁 Getting Started

### Prerequisites

* .NET 10 SDK (or compatible version)
* SQL Server LocalDB (usually installed with Visual Studio)

### Setup and Run

1.  **Clone the Repository:**
    ```bash
    git clone [YOUR_REPO_URL]
    cd AspNetCore-StripeIdempotency
    ```

2.  **Configure Connection String:**
    Ensure your `appsettings.json` file contains the LocalDB connection string used by the `ApplicationDbContext`.

    ```json
    "ConnectionStrings": {
      "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=AspNetCoreIdempotencyDB;Trusted_Connection=True;MultipleActiveResultSets=true"
    }
    ```

3.  **Apply Migrations:**
    Navigate to the project directory containing the `.csproj` file (e.g., `src/Idempotency.Api`) and run the migrations to create the database schema.

    ```bash
    # Replace 'src/Idempotency.Api' with your actual project path
    dotnet ef database update --project src/Idempotency.Api 
    ```

4.  **Run the Application:**
    ```bash
    dotnet run --project src/Idempotency.Api
    ```
    The API will start, typically on `https://localhost:7001` (or a similar port).

---

## 🧪 How to Test

The demo includes a `PaymentsController` with a single `POST /api/payments` endpoint that simulates business logic, including a special case for testing the 500 error replay.

Use a tool like **Postman** or **Insomnia** to send requests.

### 1. Successful Idempotent Request Replay

| Step | Action | Key | Body | Expected Result |
| :--- | :--- | :--- | :--- | :--- |
| **1 (Original)** | `POST /api/payments` | `test-key-1` | `{"Amount": 1000, "Currency": "USD"}` | **201 Created** (Controller runs) |
| **2 (Retry)** | `POST /api/payments` | `test-key-1` | `{"Amount": 1000, "Currency": "USD"}` | **201 Created** (Middleware replays stored response) |

### 2. Stored Error Idempotent Request Replay

The controller returns a **500 error** when the `Amount` is exactly `500` to simulate a transient failure.

| Step | Action | Key | Body | Expected Result |
| :--- | :--- | :--- | :--- | :--- |
| **1 (Original)** | `POST /api/payments` | `test-key-500` | `{"Amount": 500, "Currency": "USD"}` | **500 Internal Server Error** (Controller runs, Middleware saves 500) |
| **2 (Retry)** | `POST /api/payments` | `test-key-500` | `{"Amount": 500, "Currency": "USD"}` | **500 Internal Server Error** (Middleware replays stored 500 response) |

### 3. Safety Check: Parameter Mismatch

| Step | Action | Key | Body | Expected Result |
| :--- | :--- | :--- | :--- | :--- |
| **Retry** | `POST /api/payments` | `test-key-1` | `{"Amount": 2000, "Currency": "USD"}` | **400 Bad Request** (Middleware rejects due to body mismatch) |

---

## ⚙️ Key Implementation Files

| File | Description |
| :--- | :--- |
| `IdempotencyMiddleware.cs` | The main middleware component that intercepts requests, checks the database, and short-circuits execution. |
| `IIdempotencyService.cs` | Defines the repository pattern for database interactions. |
| `IdempotencyService.cs` | Handles database logic, including concurrency checks and atomic key initialization using transactions. |
| `IdempotencyKey.cs` | The EF Core model representing the stored idempotency record in SQL Server. |
| `PaymentsController.cs` | The sample API endpoint used to demonstrate the middleware's effectiveness. |

---

## 🤝 Contributing

Feel free to open issues or submit pull requests for improvements, such as adding a background service for key pruning (deleting keys older than 24 hours).