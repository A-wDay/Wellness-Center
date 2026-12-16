# Wellness Center Management System

A C#/.NET 10 Blazor Web App milestone based on the Wellness Center SRS and team research. It establishes local SQLite persistence, a source-verified public catalog, member account registration and sign-in, and a simulated monthly membership activation. The app does not process payments.

## Run in VS Code

Install the .NET 10 SDK and the C# Dev Kit extension, then open the `Wellness-Center-main` folder in VS Code. In the integrated PowerShell terminal:

```powershell
dotnet restore .\WellnessCenterManagementSystem\WellnessCenterManagementSystem.slnx
dotnet build .\WellnessCenterManagementSystem\WellnessCenterManagementSystem.slnx
dotnet test .\WellnessCenterManagementSystem.slnx
dotnet run --project .\WellnessCenterManagementSystem
```

Open the HTTP or HTTPS address shown in the terminal (the launch profiles use `http://localhost:5236` and `https://localhost:7061`). On first run, the app applies the checked-in EF Core migration, creates the local database, ensures the `Member` role exists, and seeds the catalog. The database is stored at `WellnessCenterManagementSystem\App_Data\wellness-center.db`; it is local and ignored by Git. Keep that file to retain local accounts and membership activations. Delete it only when you intentionally want to reset the demo data.

The public pages are `/services` and `/membership`. Register at `/account/register`, sign in at `/account/login`, and view the signed-in member profile at `/account`. Passwords are handled by ASP.NET Core Identity and are never stored in the `Member` domain entity.

## Database and migrations

`ApplicationDbContext` uses EF Core and SQLite. The initial migration creates the existing domain tables, Identity tables, the member-account link, catalog metadata, and dated membership-subscription records. The app applies pending migrations at startup. To inspect or create migrations, run these from the `Wellness-Center-main` directory:

```powershell
dotnet ef migrations list --project .\WellnessCenterManagementSystem --startup-project .\WellnessCenterManagementSystem
dotnet ef migrations add DescribeSchemaChange --project .\WellnessCenterManagementSystem --startup-project .\WellnessCenterManagementSystem
```

The EF Core CLI (`dotnet-ef` 10.x) must be installed. Do not edit an already-applied migration to change the database schema; add a new migration.

## Scope and business rules in this increment

- The catalog uses the confirmed research values: monthly membership **$40/month**, Yoga **$10/session**, and Pilates **$15/class**. The requested interpretation is reflected in the UI: group fitness is included with an active monthly membership, while those listed class prices are non-member drop-in rates. The team research lists both classes as 60 minutes and available Monday-Saturday, 9 AM-6 PM; the catalog displays those source-provided schedule details.
- A new account creates a separate `Member` profile linked to its ASP.NET Core Identity user. The link is unique and credentials remain outside the domain model. Self-registration assigns only the `Member` role; staff and administrator account workflows are not part of this milestone.
- An activation creates a `MembershipSubscription` with a start date based on the server's local calendar date, an inclusive end date one calendar month later (the day before the next monthly anniversary), and an explicit status. The SRS does not define a center time zone. The subscription record is authoritative for active membership; the older `Member.MembershipId` field remains only as a plan reference for compatibility.
- Activation is explicitly simulated: no money is collected and no card details are requested. Booking and enforcement of class entry at a venue are not implemented yet.
- This milestone does not implement appointments, class/event booking, childcare, staff/admin workflows, email confirmation, membership cancellation, or real payment processing. It uses only invented example account data during testing.

## Requirements and assignment review

The implementation was checked against `SRS Document (7).pdf`, `Team Research Doc.pdf`, `Wellness_Center_SRS_Completion_Audit_Final.docx`, and `FinalProjectWithRubric (3).docx`. The SRS's account, service/price catalog, and membership requirements inform this increment; broader scheduling, role-specific operations, childcare, and payments remain later milestones. The local peer-review documents are blank assessment-question forms, not teacher-specific implementation feedback.

The final-project rubric explicitly requires **Java with PostgreSQL** and **handwritten SQL rather than ORM-generated SQL**. That conflicts with the user's confirmed requirement to keep this project in **C#**. This implementation therefore remains C#/.NET with EF Core and SQLite and does **not** satisfy those rubric-specific stack or handwritten-SQL requirements. The rubric also lists views and many-to-many relationships; neither is introduced by this milestone. Confirm with the instructor/team how the stack conflict should be handled before submission.

The separate `Requirements Rubric - Spring 2025.docx` grades requirements-phase deliverables such as the SRS, backlog, personas, and project-management artifacts; this implementation increment does not replace those documents. No separate teacher-specific feedback note was found among the available project files.
