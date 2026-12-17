# CSCI 213 Final Project

## Run the application

Install the .NET 10 SDK, then run these commands from the repository folder:

```powershell
dotnet restore
dotnet run --project WellnessCenterManagementSystem
```

The application applies its additive EF Core migrations and creates a local SQLite database at `WellnessCenterManagementSystem/App_Data/wellness-center.db`. That database is local application data and is not part of the source changes.

Run the automated tests with:

```powershell
dotnet test
```

## Included in this increment

- Members can register, sign in, and view or update their own name, email, and optional phone number. Profile changes update the sign-in email and username together with the member profile.
- Members can view the read-only catalog seeded from the Team Research document. Yoga and Pilates keep their approved non-member drop-in prices while remaining included with the $40 monthly membership.
- A member can activate a monthly membership for demonstration. Activation records dates only: no payment is processed, no card information is requested, and no money is collected.
- Existing accounts in the `Employee` role can sign in through the shared login page and reach a neutral employee landing page.

## Catalog values from Team Research

| Service | Price | Schedule | Duration | Membership |
|---|---:|---|---|---|
| Strength Training | $15/session | Monday-Friday, 6 AM-8 PM | 30-60 minutes | — |
| Personal Training | $30/session | Monday-Saturday 6 AM-8 PM | 1-2 Hours | — |
| Swimming Lessons | $25/session | Monday-Saturday, 9 AM-6 PM | 30-60 minutes | — |
| Yoga | $10/session | Monday-Saturday, 9 AM-6 PM | 60 minutes | Included; price is non-member drop-in |
| Pilates | $15/class | Monday-Saturday, 9 AM-6 PM | 60 minutes | Included; price is non-member drop-in |
| Gymnasiums | Free with membership | Monday-Friday, 6 AM-8 PM | Not specified | Included |
| Childcare Events | $10/child | Select days | 1-2 Hours | — |
| Nutrition Counseling | $30/session | Monday-Saturday, 9 AM-6 PM | 30-60 Minutes | — |
| Fitness Counseling | $30/session | Monday-Saturday, 9 AM-6 PM | 30-60 Minutes | — |
| Physical Therapy | $75/session | Monday-Saturday, 9 AM-6 PM | 60-90 Minutes | — |
| Massage Therapy | $40/session | Monday-Saturday, 9 AM-6 PM | 30-60 Minutes | — |
| Sauna | Free with membership | Monday-Saturday, 9 AM-6 PM | Not specified | Included |
| Gym Access | Free with membership | Monday-Friday, 6 AM-8 PM | Not specified | Included |

Durations not listed in the source are left unspecified. Ranges are shown as ranges rather than reduced to a single duration.

## Scope and known gaps

This increment covers Stories 2 (Manage Account), 3 (Purchase Membership), 4 (View Services and Prices), and 17 (Login to Account), within the agreed boundaries. The membership activation is intentionally simulated; payment processing and its related SRS payment step belong to the separately assigned Story 6 and are not implemented here. Accordingly, the full paid purchase flow is not complete.

Employee sign-in is supported for accounts already provisioned with the `Employee` role, but this increment does not create employee accounts, assign roles, or implement an employee workspace. Employee workflow completion depends on integration with the owners of those features. Service administration, appointment booking, and other delegated stories are also outside this increment.
