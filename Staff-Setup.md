# Wellness Center • US-10, US-12, US-13, US-15 and US-16

## Start here
1. Extract the complete ZIP separately. Open WellnessCenterManagementSystem/WellnessCenterManagementSystem.slnx in Visual Studio with .NET 10. Set the web project as startup. Use fictional data. Back up existing SQLite data before running. Startup automatically applies the migrations.
2. Run the site and register a dedicated test account for the first administrator. Verify its email and stop the application. From the folder containing WellnessCenterManagementSystem.csproj run the command below using that exact registered email. Use the same database for both launches. The command refuses to run if an administrator exists.

    dotnet run --no-launch-profile -- --bootstrap-admin admin@example.com

3. Restart and sign in again. Open Account → Employees. Create an employee and check Front Desk Employee and Wellness Specialist. Any employee can hold one to five roles. Only administrators can change roles. Reload Account after saving. Identity stores all roles. Employee.Role retains one label for older screens. Removing Wellness Specialist clears assignments. Removing other roles preserves them.
4. As front desk, select Account → Customers. Create a customer, try a duplicate email, then search and edit the customer. The updated email becomes the login.
5. As administrator open Client assignments and assign the client. As specialist open Assigned clients. Add progress notes, a recommendation, or both. Edit the entry. As member open Progress records to view it. Revoke the assignment and verify specialist access ends.
6. As administrator open Services and prices. Create and edit a service and refresh /services. Remove and restore the listing. Open appointments block removal. Completed and canceled appointments retain history.

## US-12 childcare attendance

1. Grant a staff account the Childcare Coordinator role. Create a separate customer account for the guardian. A paid plan is optional.
2. Sign in as the coordinator. Open Account → Child attendance. Choose the guardian by name and email and verify their identity and adult status in person. Member accounts do not record birth dates.
3. Enter the child's name, birth date, contact phone and one authorized pickup name per line. Include the guardian on that list if authorized to collect the child. Use fictional details for demonstrations.
4. Select the child and check in. The guardian can open or refresh Account to see their own children and current status. Check that a second customer cannot see the same children.
5. At checkout, compare the person's identification with the approved list. If unsure, stop and follow center procedures. Confirm the match, select the authorized person and submit. The system records times in UTC, the selected name and the coordinator account IDs. It does not validate ID documents.
6. For records from before the upgrade, choose the existing child, review the previous pickup list and link a verified guardian. Unlinked records retain history and cannot be checked in or out. Resolve conflicting duplicate legacy registrations with the team before linking. Never guess based on names.

This page uses the existing child registration. Activity scheduling, capacity and event enrollment belong to US-11.

## Merge with teammates

The US-12 update targets the team snapshot ad993af. Apply the changed files at the repository root on a separate branch. If other migrations were added, reconcile the snapshot with the team's changes first. Back up App_Data with the app stopped before launching. The new migration runs on startup. Keep local databases and build files out of Git.

## Verification
From the web project directory, run the following. The HTTP test uses Python 3 with requests and beautifulsoup4 and a temporary database.

    dotnet test WellnessCenterManagementSystem.slnx
    dotnet build WellnessCenterManagementSystem.csproj
    python ../verify_stories.py
    python ../verify_childcare.py

Initial passwords are set by staff in this classroom build. Invitations and forced password resets are outside these stories.
