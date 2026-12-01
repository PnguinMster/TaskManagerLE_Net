# TaskManagerLE

A full-stack project and task manager built with **ASP.NET Core MVC (.NET 10)**, **EF Core**, and **ASP.NET Core Identity**, deployed to **Azure** through **GitHub Actions**.

**Live demo:** <https://taskmanagerle-def3ghh6htb0hjdt.australiasoutheast-01.azurewebsites.net> · ![CI](https://github.com/PnguinMster/TaskManagerLE_Net/actions/workflows/ci.yml/badge.svg)

<!-- ![Screenshot](docs/screenshots/board.png) -->

## Features
- **Projects and tasks** with statuses, priorities, due dates, and progress tracking
- **Task board** for each project (To Do → In Progress → Review → Done)
- **Dashboard** with overdue and due-today counts, recent projects, and upcoming tasks
- **Tasks page** with search, filters, and grouping, all in the browser
- **Trash** with restore, purge, and undo (soft delete)
- **Accounts:** register, login with lockout, password reset by email, Admin/User roles

## Tech Stack
ASP.NET Core MVC · C# · EF Core · SQL Server · Identity · Razor · vanilla JS/CSS · xUnit · GitHub Actions · Azure App Service

## Highlights
- **Ownership authorization:** a custom policy and handler; another user's item returns **404**, so the app never confirms it exists
- **Clean layering:** thin controllers, a service layer for business logic, and view models (entities are never bound from requests)
- **Soft delete** with EF Core global query filters, and transactional bulk purge
- **Testable time** through an injected `TimeProvider`
- **94 automated tests:** unit tests, service tests on SQLite in-memory, and integration tests with `WebApplicationFactory`
- **CI/CD:** every push builds and runs the tests; `main` deploys to Azure only if the tests pass

## Run Locally
Requires the .NET 10 SDK and SQL Server LocalDB.
```bash
git clone https://github.com/PnguinMster/TaskManagerLE_Net.git
cd TaskManagerLE_Net/TaskManagerLE
dotnet run    # applies migrations and seeds roles on startup
dotnet test   # run from the solution folder
```
To create an admin account, set the `SeedAdmin:UserName`, `SeedAdmin:Email`, and `SeedAdmin:Password` user-secrets. In development, emails are written to the console.
