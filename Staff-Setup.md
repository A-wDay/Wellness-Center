# Wellness Center • US-10, US-13, US-15 and US-16

## Start here
1. Extract the complete ZIP separately. Open WellnessCenterManagementSystem/WellnessCenterManagementSystem.slnx in Visual Studio with .NET 10. Set the web project as startup. Use fictional data. Back up existing SQLite data before running. Startup automatically applies the migrations.
2. Run the site and register a dedicated test account for the first administrator. Verify its email and stop the application. From the folder containing WellnessCenterManagementSystem.csproj run the command below using that exact registered email. Use the same database for both launches. The command refuses to run if an administrator exists.

    dotnet run --no-launch-profile -- --bootstrap-admin admin@example.com

3. Restart and sign in again. Open Account → Employees. Create an employee and check Front Desk Employee and Wellness Specialist. Any employee can hold one to five roles. Only administrators can change roles. Reload Account after saving. Identity stores all roles. Employee.Role retains one label for older screens. Removing Wellness Specialist clears assignments. Removing other roles preserves them.
4. As front desk, select Account → Customers. Create a customer, try a duplicate email, then search and edit the customer. The updated email becomes the login.
5. As administrator open Client assignments and assign the client. As specialist open Assigned clients. Add progress notes, a recommendation, or both. Edit the entry. As member open Progress records to view it. Revoke the assignment and verify specialist access ends.
6. As administrator open Services and prices. Create and edit a service and refresh /services. Remove and restore the listing. Open appointments block removal. Completed and canceled appointments retain history.

## Merge with teammates
The baseline is Wellness-Center-main.zip. On an unchanged copy, extract the changes ZIP into the folder containing both project directories. For newer work, create a branch and merge the seven existing files using the code guide. Add the new source files at matching paths. Keep credentials, databases and build artifacts out of Git.
If you previously added the US-10 draft, remove Services/ClientSetup.cs and replace its command block in Program.cs. Use the administrator assignment screen. The ClientRecords migration keeps its ID. Earlier demo specialists without linked Employee profiles need deliberate linking or new demo accounts. Never assume matching email proves staff identity.
If teammates added other migrations, keep their current snapshot and generate a combined migration from the merged models instead of copying conflicting generated migrations. Avoid applying duplicate migrations.

## Verification
From the web project directory, run the following. The HTTP test uses Python 3 with requests and beautifulsoup4 and a temporary database.

    dotnet test WellnessCenterManagementSystem.slnx
    dotnet build WellnessCenterManagementSystem.csproj
    python ../verify_stories.py

Initial passwords are set by staff in this classroom build. Invitations and forced password resets are outside these stories. FitnessInstructor and ChildcareCoordinator are roles for teammates' future pages.
