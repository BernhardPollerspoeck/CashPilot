# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

CashPilot is a budget planner for various income models (fixed salary, salary with bonuses, freelancer). Built with .NET 9, Blazor Server, SQLite, and Entity Framework Core. Deployed behind a gateway proxy (internal HTTP).

## Build and Run Commands

```bash
# Restore dependencies
dotnet restore

# Build the project
dotnet build

# Run the application
dotnet run

# Run with hot reload for development
dotnet watch run

# Run tests
dotnet test

# Run a specific test
dotnet test --filter "FullyQualifiedName~TestClassName.TestMethodName"

# Add a new migration
dotnet ef migrations add MigrationName --context ContextName
```

Migrations are applied automatically at startup.

## Architecture

### Multi-Tenancy with Per-User SQLite Databases
- **Central DB (Identity):** Stores user credentials and refresh tokens
- **User DBs:** Each user has their own SQLite file at `data/{userId}.db` containing all financial data
- Benefits: Data isolation, simple backup/export, no row-level security needed

### Authentication
- ASP.NET Identity with JWT Access Tokens (15 min) + Refresh Tokens (30 days, 90 with "Remember Me")
- Sliding refresh token expiration with silent refresh in Blazor client

### Currency Handling
- All amounts normalized to EUR and stored alongside original amount/currency/rate
- Exchange rates fetched from Frankfurter API (`https://api.frankfurter.dev/v1/{date}`)
- Rates cached in `ExchangeRateCache` table (min 24h validity)
- Fallback mechanism: uses last known rate with `ExchangeRateEstimated=true`, queues for retry in `PendingExchangeRateUpdate`

### Background Jobs
- `IHostedService` runs every 6 hours to retry pending exchange rate updates across all user DBs

### Key Entities
- `User`: IncomeModel (Fixed, FixedWithBonus, Freelancer)
- `Transaction`: Type (Income, Expense, OpeningBalance), IncomeType (Salary, Bonus, InvoicePayment, Other)
- `Invoice` / `InvoicePayment`: Freelancer invoice tracking with partial payments
- `Category`: User-customizable, Income or Expense type

### UI
- Dark mode only
- Desktop-optimized, tablet-compatible, basic mobile support
