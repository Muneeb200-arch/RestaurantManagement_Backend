# Restaurant Management System: Backend API

The API behind the restaurant app. It handles login, the menu, orders, billing and payments for customers, staff and admins.

Built with ASP.NET Core Web API (C#), Entity Framework Core, PostgreSQL, ASP.NET Core Identity with JWT, and Stripe for card payments. The app that uses it is in the [frontend](https://github.com/Muneeb200-arch/Restaurant-Management-System).

## What it does

- **Accounts and roles:** register and login with JWT. Roles are `Admin`, `Staff` and `Customer`.
- **Menu:** categories and menu items. Staff can switch an item's availability.
- **Orders:** customers place dine-in, takeaway or delivery orders. Admin and staff update the status (Pending, Confirmed, Preparing, Ready, Completed, Cancelled).
- **Billing:** every order creates a bill and a pending payment in one database transaction. Receipts are issued when a payment is paid.
- **Payments:**
  - Cash on delivery: staff confirm the cash.
  - Card (Stripe): the payment form is shown inside the app, and the server checks with Stripe before marking it paid.
- **Delivery rules:** a delivery charge for delivery orders only, free delivery above an amount, and a minimum order for delivery.

All prices and payment decisions are made on the server. The app never sends an amount.

## Requirements

- [.NET SDK](https://dotnet.microsoft.com/download) (the version this project targets)
- PostgreSQL
- The `dotnet-ef` tool: `dotnet tool install --global dotnet-ef`
- A Stripe account

## Set up

### 1. Configure

Put non-secret settings in `appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=restaurant;Username=postgres;Password=YOUR_PASSWORD"
  },
  "Jwt": {
    "Issuer": "RestaurantManagement.API",
    "Audience": "RestaurantManagement.App"
  },
  "Delivery": {
    "Fee": 150,
    "FreeDeliveryThreshold": 2000,
    "MinimumOrderAmount": 500
  },
  "Stripe": {
    "PublishableKey": "pk_test_...",
    "Currency": "pkr",
    "UiMode": "embedded_page"
  }
}
```

- `Delivery`: set `FreeDeliveryThreshold` or `MinimumOrderAmount` to `0` to turn that rule off. Changes apply without restarting.
- `Stripe:Currency`: if Stripe rejects `pkr` for your test account, use `usd` while testing.

Keep secrets out of the repository by using user-secrets:

```bash
dotnet user-secrets set "Jwt:Key" "a-long-random-secret-at-least-32-characters"
dotnet user-secrets set "Stripe:SecretKey" "sk_test_..."
dotnet user-secrets set "Stripe:WebhookSecret" "whsec_..."
```

The first admin account is created on startup by `AdminSeeder`. Check that class for the settings it reads.

### 2. Create the database

```bash
dotnet ef database update
```

### 3. Run

```bash
dotnet run
```

The API listens on `http://0.0.0.0:5194`. In development, Swagger is at `http://localhost:5194/swagger`. Use the **Authorize** button there with a JWT.

## Card payments in development

Stripe tells the server when a payment succeeds through a webhook. To receive it on your computer, install the [Stripe CLI](https://docs.stripe.com/stripe-cli) and run:

```bash
stripe listen --forward-to http://localhost:5194/api/payments/stripe/webhook
```

It prints a `whsec_...` value. Save it as `Stripe:WebhookSecret` (above) and restart the API.

## Main endpoints

| Area | Endpoint | Who |
| --- | --- | --- |
| Orders | `GET /api/orders`, `GET /api/orders/{id}` | Any signed-in user (customers see only their own) |
| | `GET /api/orders/delivery-info` | Any signed-in user |
| | `POST /api/orders` | Customer |
| | `PATCH /api/orders/{id}/status` | Admin, Staff |
| Billing | `GET /api/billing`, `/api/billing/{id}`, `/api/billing/order/{orderId}` | Signed-in users (customers see only their own) |
| Payments | `GET /api/payments`, `GET /api/payments/{id}` | Signed-in users (customers see only their own) |
| | `PUT /api/payments/{id}/confirm` | Admin, Staff (cash only) |
| Card payments | `GET /api/payments/stripe/config` | Customer |
| | `POST /api/payments/stripe/checkout-session` | Customer |
| | `POST /api/payments/stripe/confirm` | Customer |
| | `POST /api/payments/stripe/switch-to-cash` | Customer |
| | `POST /api/payments/stripe/webhook` | Stripe only (checked by signature) |

Categories, menu items, staff and login endpoints are also available. See Swagger for the full list.

## How payments stay safe

- The amount charged always comes from the bill in the database.
- A card payment is only marked paid after the server asks Stripe whether the session was paid.
- The app and the webhook can both finish a payment. It is safe if both do, and only one receipt is created.
- Cancelled orders cannot be paid, in cash or by card.
- Staff can only confirm cash payments. Card payments are settled through Stripe.
