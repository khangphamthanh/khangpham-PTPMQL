# DemoMVC Project Summary

## Overview

`DemoMVC` is an ASP.NET Core MVC web application for managing university student information. It stores students and three lookup domains in SQL Server:

- Students
- Departments (khoa)
- Disciplines/majors (nganh hoc)
- Forms of training (he dao tao)

The application provides server-rendered Razor views, conventional MVC routing, Entity Framework Core persistence, validation through data annotations, and AJAX-powered modal CRUD with search and pagination. ASP.NET Core Identity supplies registration, email confirmation, sign-in, password recovery, role management, and dynamic action permissions. Excel import supports the four business tables only. User-facing messages are primarily Vietnamese, while some page labels remain English.

## Technology and dependencies

Defined in [`DemoMVC.csproj`](D:/ptpmql/DemoMVC/DemoMVC.csproj):

| Dependency | Version | Role |
|---|---:|---|
| .NET / ASP.NET Core | `net10.0` | Web application runtime and MVC framework |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | `10.0.12` | Identity EF Core stores and schema |
| `Microsoft.AspNetCore.Identity.UI` | `10.0.12` | Default Identity UI |
| `Microsoft.EntityFrameworkCore.Design` | `10.0.12` | EF Core design-time support, including migrations |
| `Microsoft.EntityFrameworkCore.SqlServer` | `10.0.12` | SQL Server provider |
| `Microsoft.EntityFrameworkCore.Tools` | `10.0.12` | EF Core CLI/package tooling |
| `Microsoft.VisualStudio.Web.CodeGeneration.Design` | `10.0.2` | MVC scaffolding/code generation |
| `ClosedXML` | `0.105.1` | `.xlsx` templates and business-data imports |
| Bootstrap | 5.x assets; CDN reference 5.3.3 | Layout, modal, toast, form, table, and pagination styling |
| jQuery | bundled under `wwwroot/lib/jquery` | AJAX and DOM event handling |
| jQuery Validation / Unobtrusive | bundled under `wwwroot/lib` | Client-side validation support |

Nullable reference types and implicit usings are enabled. There is no separate test project or test suite visible in the repository.

## Important paths

### Application startup and configuration

- [`Program.cs`](D:/ptpmql/DemoMVC/Program.cs): configures SQL Server, Identity UI and roles, email delivery, the global dynamic permission filter, MVC, Razor Pages, and startup database initialization.
- [`Services/LoggingEmailSender.cs`](D:/ptpmql/DemoMVC/Services/LoggingEmailSender.cs): fallback email sender logs recipient and subject without logging message bodies or tokens.
- [`Services/SmtpEmailSender.cs`](D:/ptpmql/DemoMVC/Services/SmtpEmailSender.cs): sends Identity email through configured SMTP settings.
- [`Data/DbInitializer.cs`](D:/ptpmql/DemoMVC/Data/DbInitializer.cs): applies pending migrations and seeds `Admin`, `NhanVien`, the default administrator, and discovered admin action permissions.
- [`appsettings.json`](D:/ptpmql/DemoMVC/appsettings.json): contains the `DefaultConnection`, SMTP settings placeholders, and default admin email. Supply secrets through environment variables/user secrets.
- [`appsettings.Development.json`](D:/ptpmql/DemoMVC/appsettings.Development.json): development-only configuration.
- [`Properties/launchSettings.json`](D:/ptpmql/DemoMVC/Properties/launchSettings.json): local HTTP URL `http://localhost:5187` and HTTPS URL `https://localhost:7283`.

### Data layer

- [`Data/ApplicationDbContext.cs`](D:/ptpmql/DemoMVC/Data/ApplicationDbContext.cs): `IdentityDbContext<ApplicationUser>` exposing the Identity store and `DbSet<Student>`, `DbSet<Department>`, `DbSet<Discipline>`, and `DbSet<FormOfTraining>`.
- [`Migrations/`](D:/ptpmql/DemoMVC/Migrations/): EF Core migration chain and `ApplicationDbContextModelSnapshot.cs`. `AddIdentitySchema` adds Identity tables without changing the existing student-domain tables; earlier migrations remain unchanged.

### Models

- [`Models/Student.cs`](D:/ptpmql/DemoMVC/Models/Student.cs): `Students` table entity. Primary key is string `StudentId`; includes `FullName`, `Address`, `University`, `EntryYear`, and foreign-key IDs for department, discipline, and training form.
- [`Models/Department.cs`](D:/ptpmql/DemoMVC/Models/Department.cs): `Departments` entity with string `DepartmentId`, `DepartmentName`, and an optional student collection.
- [`Models/Discipline.cs`](D:/ptpmql/DemoMVC/Models/Discipline.cs): `Disciplines` entity with string `DisciplineId`, `DisciplineName`, and an optional student collection.
- [`Models/FormOfTraining.cs`](D:/ptpmql/DemoMVC/Models/FormOfTraining.cs): `FormOfTrainings` entity with string `FormId`, `FormName`, and an optional student collection.
- [`Models/ErrorViewModel.cs`](D:/ptpmql/DemoMVC/Models/ErrorViewModel.cs): request ID model used by the shared error page.
- [`Models/ApplicationUser.cs`](D:/ptpmql/DemoMVC/Models/ApplicationUser.cs): Identity user type inheriting from `IdentityUser` without extra fields.

### Controllers and endpoints

- [`Controllers/StudentController.cs`](D:/ptpmql/DemoMVC/Controllers/StudentController.cs): student list, search, pagination, modal partial endpoints, create/edit/delete, lookup-list population, and EF error handling.
- [`Controllers/DepartmentController.cs`](D:/ptpmql/DemoMVC/Controllers/DepartmentController.cs): CRUD plus details, search, pagination, duplicate-name checks, and related-student loading.
- [`Controllers/DisciplineController.cs`](D:/ptpmql/DemoMVC/Controllers/DisciplineController.cs): CRUD plus details, search, pagination, and duplicate-name checks.
- [`Controllers/FormOfTrainingController.cs`](D:/ptpmql/DemoMVC/Controllers/FormOfTrainingController.cs): CRUD plus details, search, pagination, and duplicate-name checks.
- [`Controllers/HomeController.cs`](D:/ptpmql/DemoMVC/Controllers/HomeController.cs): home, privacy, and production error actions.
- [`Controllers/RoleController.cs`](D:/ptpmql/DemoMVC/Controllers/RoleController.cs): role CRUD, user-role assignment, and role permission management.
- [`Controllers/ExcelImportController.cs`](D:/ptpmql/DemoMVC/Controllers/ExcelImportController.cs): business-table Excel templates, upload preview, and overwrite/append confirmation.
- [`Controllers/DemoController.cs`](D:/ptpmql/DemoMVC/Controllers/DemoController.cs): simple demonstration actions; not part of the main data workflow.
- [`Controllers/LessonController.cs`](D:/ptpmql/DemoMVC/Controllers/LessonController.cs): educational/demo page explaining MVC and EF setup steps.

The default conventional route is:

```text
/{controller=Home}/{action=Index}/{id?}
```

Representative URLs:

```text
GET  /Student/Index?searchString=An&page=1&pageSize=5
GET  /Student/Table?searchString=An&page=1&pageSize=5
GET  /Student/Create
POST /Student/Create
GET  /Student/Edit?id=<student-id>
POST /Student/Edit?id=<student-id>
GET  /Student/Delete?id=<student-id>
POST /Student/DeleteConfirmed?id=<student-id>
```

The department, discipline, and training-form controllers follow the same `Index`, `Table`, `Create`, `Edit`, `Details`, `Delete`, and `DeleteConfirmed` pattern.

### Razor views and client assets

- [`Views/Student/Index.cshtml`](D:/ptpmql/DemoMVC/Views/Student/Index.cshtml): student search UI, AJAX table refresh, modal create/edit/delete workflow, pagination event handlers, and toast notifications.
- [`Views/Student/_StudentTable.cshtml`](D:/ptpmql/DemoMVC/Views/Student/_StudentTable.cshtml): student table and pagination partial.
- [`Views/Student/_Create.cshtml`](D:/ptpmql/DemoMVC/Views/Student/_Create.cshtml): student form with department, discipline, and training-form select lists.
- `Views/Student/_Edit.cshtml` and `Views/Student/_Delete.cshtml`: modal form partials for edit and delete.
- `Views/Department/`, [`Views/Discipline/`](D:/ptpmql/DemoMVC/Views/Discipline), and [`Views/FormOfTraining/`](D:/ptpmql/DemoMVC/Views/FormOfTraining): analogous full-page and partial CRUD views for lookup entities.
- [`Views/Shared/_Layout.cshtml`](D:/ptpmql/DemoMVC/Views/Shared/_Layout.cshtml): common HTML shell, Bootstrap/jQuery script and stylesheet references, navigation, footer, and optional scripts section.
- [`Views/Shared/_ValidationScriptsPartial.cshtml`](D:/ptpmql/DemoMVC/Views/Shared/_ValidationScriptsPartial.cshtml): client validation scripts.
- [`Views/_ViewImports.cshtml`](D:/ptpmql/DemoMVC/Views/_ViewImports.cshtml): common model namespace and MVC tag helpers.
- [`wwwroot/css/`](D:/ptpmql/DemoMVC/wwwroot/css): site and custom CSS.
- [`wwwroot/js/site.js`](D:/ptpmql/DemoMVC/wwwroot/js/site.js): shared client-side JavaScript.
- [`wwwroot/lib/`](D:/ptpmql/DemoMVC/wwwroot/lib): checked-in Bootstrap, jQuery, and validation assets.

## Architecture and component interaction

1. A browser requests an MVC controller action through conventional routing.
2. The controller receives `ApplicationDbContext` through dependency injection.
3. EF Core composes SQL Server queries using `AsNoTracking`, filtering, ordering, `Include`, `Skip`, and `Take`.
4. Full-page actions return an `Index`/`Details` Razor view. `Table` and modal actions return partial views.
5. Razor tag helpers generate form actions, field names, validation attributes, and anti-forgery tokens.
6. The student index page uses jQuery AJAX to load partial HTML into a table or modal. Successful writes return JSON with a `success` flag and message; validation failures return the form partial with HTTP 400; database conflicts generally return HTTP 409.
7. Entity relationships are represented by string foreign-key properties on `Student` and navigation properties to the lookup entities.

The application is a conventional controller-centric MVC design. Its Identity system uses a global MVC authorization filter backed by `IdentityRoleClaim` permission claims (`Controller.Action`). The import service allowlists Students, Departments, Disciplines, and FormOfTrainings; it does not expose Identity tables.

## Implementation patterns and conventions

- Controller actions are asynchronous and use EF Core async APIs (`ToListAsync`, `CountAsync`, `FindAsync`, `SaveChangesAsync`).
- Read-only queries commonly use `AsNoTracking()`.
- List endpoints normalize invalid page/page-size values, calculate `TotalPages`, and expose pagination state through `ViewBag` (`CurrentPage`, `TotalPages`, `TotalRecords`, `PageSize`, `SearchString`).
- Search is implemented with `Contains` over the relevant string fields.
- Create/edit/delete POST actions use `[ValidateAntiForgeryToken]`.
- Model validation uses `System.ComponentModel.DataAnnotations`; student names have a regular-expression restriction.
- Lookup create/edit actions perform application-level duplicate-name checks before saving.
- Database exceptions are converted into user-facing validation or conflict responses rather than exposed directly.
- Partial view names are underscore-prefixed and are loaded into Bootstrap modals or table containers.
- The codebase uses nullable reference types inconsistently: some key/foreign-key strings are nullable in lookup models and non-nullable in `Student`, while collection navigations are nullable.
- Naming is mixed Vietnamese/English: domain names and success messages are Vietnamese, while controller/action and many UI labels are English.

### Current caveats for coding assistants

- The connection string is machine-specific and should be overridden with user secrets, environment variables, or deployment configuration rather than committed changes.
- `StudentController.Create` uses [`Helpers/StringHelpers.cs`](D:/ptpmql/DemoMVC/Helpers/StringHelpers.cs) to generate the year/form/discipline prefix and selects the next four-digit sequence within that prefix. Database uniqueness conflicts are still reported to the user for concurrent creates.
- The seeded administrator email defaults to `admin@ptpmql.com`. Set `SeedAdmin__Password` before first startup to seed an initial password; if the account already exists without one, the configured password is added on startup. Do not commit that password.
- Configure `Smtp__Host`, `Smtp__Port`, `Smtp__UserName`, `Smtp__Password`, `Smtp__EnableSsl`, `Smtp__FromEmail`, and optionally `Smtp__FromName` to send confirmation/reset emails. Without a complete SMTP host/port/sender, Identity email falls back to logging.
- Student lookup data is placed in `ViewData` and consumed as `ViewBag.Departments`, `ViewBag.Disciplines`, and `ViewBag.FormOfTraining` by the partial form.
- `_Layout.cshtml` references both local Bootstrap assets and the Bootstrap CDN, and both local and CDN Bootstrap bundles are included. Avoid adding another copy without first deciding which source should be authoritative.
- No explicit uniqueness indexes are currently enabled for lookup names; duplicate prevention is implemented in controller queries and can still be subject to races. Database constraints should be considered for production hardening.
- The repository contains generated `bin/` and `obj/` output; source changes should normally target project files, `Controllers`, `Models`, `Data`, `Views`, `Migrations`, `Helpers`, and `wwwroot`.

## Development workflow

### Run locally

From `D:\ptpmql\DemoMVC`:

```powershell
dotnet restore
dotnet build
dotnet run
```

Use the URLs in `Properties/launchSettings.json`, normally `http://localhost:5187` or `https://localhost:7283`.

The application needs a reachable SQL Server matching `ConnectionStrings:DefaultConnection`. Prefer a local override such as user secrets or an environment-specific settings file.

For a usable seeded administrator, set `SeedAdmin__Password` in a secure environment variable or user secret before startup. Configure the SMTP environment variables above to receive registration confirmation and password-reset links.

### EF Core migrations

The project uses EF Core migrations. Typical commands from the project directory are:

```powershell
dotnet ef migrations list
dotnet ef migrations add DescriptiveMigrationName
dotnet ef database update
```

Review the generated migration and snapshot before applying it. Existing migrations are already committed under `Migrations`; do not edit old applied migrations to change schema history.

### Change workflow recommendations

1. Inspect the related controller, model, full-page view, partial views, and table partial together.
2. Preserve the existing async/controller and partial-AJAX patterns unless introducing a deliberate architectural change.
3. Add or update data annotations and server-side validation together; keep anti-forgery protection on every state-changing POST.
4. If a model relationship or schema changes, add a new migration and review its `Up` and `Down` methods.
5. Run `dotnet build` after C# or Razor changes and manually exercise the affected CRUD flow against a development database.
6. Check both normal HTML navigation and AJAX status handling (200, 400 validation, 404 missing entity, and 409 database conflict).
7. Keep machine-specific connection settings out of source control.

## Extension points

- Add a service layer or application-specific repositories if controller logic becomes difficult to test or is duplicated across the four CRUD controllers.
- Introduce strongly typed view models for pagination, lookup options, and AJAX responses instead of relying on `ViewBag`.
- Centralize pagination/search/query composition to reduce repeated controller code.
- Extract student ID generation into the existing helper or a dedicated domain service, define collision behavior, and add tests for year and sequence boundaries.
- Add database unique indexes for lookup names and appropriate foreign-key delete behavior.
- Configure a non-default administrator password and working SMTP credentials before exposing the app outside a trusted local environment.
- Add automated integration tests for controllers, EF Core mappings, migrations, and the AJAX response contract.
- Replace duplicate local/CDN asset references with a single managed asset strategy.
- Add structured logging around database conflicts and validation failures.
- Add seed data or an administrative import path for departments, disciplines, and forms of training.
- Add API/minimal-API endpoints if other clients need access; keep their contracts separate from Razor partial HTML.

## Quick assistant checklist

When modifying this project:

- Start with the relevant controller and all views under its matching `Views/<Controller>` directory.
- Confirm the entity and relationship names in `ApplicationDbContext` and the model classes.
- For list changes, update both the full `Index` action/view and the `Table` action/table partial.
- For modal changes, preserve anti-forgery tokens, HTTP 400 partial responses, JSON success responses, and HTTP 409 conflict handling.
- For schema changes, create a new EF migration and verify the SQL relationship/delete behavior.
- Validate with `dotnet build`; use a reachable SQL Server for end-to-end CRUD verification.
