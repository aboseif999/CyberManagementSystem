# Cyber Management System

Web application for an internet cafe / gaming lounge. ASP.NET Core 8 MVC (C#), Entity Framework Core, SQLite, Bootstrap, ClosedXML (Excel), QuestPDF (PDF), xUnit tests.
Built from the three project documents: SRS (FR-01..FR-27 + non-functional), Use Cases, Class diagram + ERD (8 tables, 3NF).

## 1. Install the .NET 8 SDK
1. Download the **.NET 8 SDK** from https://dotnet.microsoft.com/download/dotnet/8.0 (choose "SDK", not "Runtime") and install it.
2. Open a new terminal and check: `dotnet --version` (must start with `8.`).
3. Install the EF tool once: `dotnet tool install --global dotnet-ef --version 8.*`
No database server is needed: the app uses a SQLite file (`cyber.db`) that is created automatically.

## 2. Run
```
cd cyber-management-system/CyberManagementSystem
dotnet restore
dotnet ef database update      # creates cyber.db from the migration (the app also does this by itself at start)
dotnet run
```
Open **http://localhost:5030** in the browser. The first start creates the database and the seed data.
Run the tests from the root folder: `dotnet test` (34 tests).

## 3. Seeded logins (log in with the e-mail or with the numeric user ID)
| Role | ID | E-mail | Password |
|---|---|---|---|
| Admin | 1 | admin@cyber.local | Admin@123 |
| Staff | 2 | staff1@cyber.local | Staff@123 |
| Staff | 3 | staff2@cyber.local | Staff@123 |
| Customer (250 pts) | 4 | omar@mail.com | Cust@123 |
| Customer (120 pts) | 5 | mona@mail.com | Cust@123 |
| Customer (40 pts) | 6 | youssef@mail.com | Cust@123 |
| Customer (500 pts) | 7 | nour@mail.com | Cust@123 |
| Customer (0 pts) | 8 | karim@mail.com | Cust@123 |

Seed also has 10 devices (PC-01..PC-07, PS5-01..PS5-03), 3 plans (Regular 20, VIP 35, Gaming 50 EGP/hour) and 8 products.

## 4. Quick demo for the oral discussion
1. Log in as staff (2). Dashboard -> **Start** on PC-01 -> customer `4` -> plan Regular -> 2 prepaid minutes -> Confirm.
2. In a second browser / private window log in as customer `omar@mail.com`: live countdown + bill. After 2 minutes the **lock overlay** covers the screen.
3. Customer orders a Cola -> staff dashboard shows the request -> **Add**.
4. Staff: Pause / Resume / Move / **Close** -> payment screen -> redeem loyalty points -> Confirm -> **Print receipt**.
5. Log in as admin: Reports -> Daily / Financial / Hardware -> Export Excel / PDF. Admin -> Audit log.

## 5. Architecture (layers)
```
Controllers/   thin: read the request, call a service, return a view         (MVC "C")
Services/      ALL business rules (sessions, billing, payments, reports...)
Data/          AppDbContext (EF Core = repository layer), DbSeeder
Models/        entities = the 8 ERD tables, ViewModels/ = screen models      (MVC "M")
Views/         Razor pages with Bootstrap                                    (MVC "V")
Helpers/       password hashing, role rules, clock, BusinessRuleException
```
Rule: controllers never contain business logic. **All billing maths is in one class: `Services/BillingService.cs`.**
`BillingService` has no database access, so it is easy to unit test.

Billing formula: `billed seconds = (end or now) - start - paused seconds`; `time cost = seconds x price_per_hour / 3600` (rounded to 2 decimals); `bill = time cost + sum(quantity x unit_price)`; `to pay = bill - loyalty discount`.

## 6. FR -> file mapping
| FR | What | Implemented in |
|---|---|---|
| FR-01 | Login with unique ID + password | `Controllers/AccountController.cs`, `Services/AuthService.cs`, `Views/Account/Login.cshtml` |
| FR-02 | Permissions by role | `Helpers/AccessControl.cs`, policies in `Program.cs`, `[Authorize(Policy=...)]` on every controller |
| FR-03 | Admin manages employees | `Controllers/EmployeesController.cs`, `Services/UserService.cs`, `Views/Employees/` |
| FR-04 | Members + loyalty points | `Controllers/MembersController.cs`, `Services/UserService.cs`, `Views/Members/` |
| FR-05 | Live device dashboard | `Controllers/DashboardController.cs` (`Live`), `Views/Dashboard/Index.cshtml` + `_Live.cshtml` (refresh every 5 s) |
| FR-06 | Change device status | `DashboardController.ChangeStatus`, `Services/DeviceService.cs` (`ChangeStatusAsync`) |
| FR-07 | Hardware inventory | `Controllers/HardwareController.cs`, `DeviceService.cs`, `Views/Hardware/` |
| FR-08 | Maintenance logs | `HardwareController.Logs/AddLog`, `DeviceService.cs`, `Views/Hardware/Logs.cshtml` |
| FR-09 | Open session by customer ID or name | `Controllers/SessionsController.cs` (`Start`), `Services/SessionService.StartAsync`, `Views/Sessions/Start.cshtml` |
| FR-10 | No session on busy / maintenance device | `SessionService.StartAsync` (checks device status) |
| FR-11 | Pause / resume | `SessionService.PauseAsync / ResumeAsync` |
| FR-12 | Close session, stop timer, bill | `SessionService.CloseAsync`, then `PaymentsController.Pay` |
| FR-13 | Move session to another PC | `SessionService.MoveAsync`, `Views/Sessions/Move.cshtml` |
| FR-14 | Auto lock when time ends | `BillingService.IsTimeUp`, `PortalController.Status`, lock overlay in `Views/Portal/Index.cshtml` |
| FR-15 | Real-time countdown | `Views/Portal/Index.cshtml` (JavaScript) + `PortalController.Status` |
| FR-16 | Customer requests items | `PortalController.RequestItem`, `Services/RequestQueueService.cs`, approved in `DashboardController.ApproveItem` |
| FR-17 | Remaining time + current bill | `PortalController.Status`, `BillingService.GetRemaining / Calculate` |
| FR-18 | Request technical support | `PortalController.RequestSupport`, `RequestQueueService.cs`, shown on dashboard |
| FR-19 | Automatic bill to the second | `Services/BillingService.cs` |
| FR-20 | Configure pricing plans | `Controllers/PricingController.cs`, `Services/PricingService.cs`, `Views/Pricing/` |
| FR-21 | POS for snacks / drinks | `Controllers/PosController.cs`, `Services/PosService.cs`, `Views/Pos/Index.cshtml` |
| FR-22 | Record payment + receipt | `Controllers/PaymentsController.cs`, `Services/PaymentService.cs`, `Views/Payments/Receipt.cshtml` (print CSS in `wwwroot/css/site.css`) |
| FR-23 | Redeem loyalty points | `BillingService.Quote`, `PaymentService.PayAsync`, `Views/Payments/Pay.cshtml` |
| FR-24 | Daily report | `ReportService.DailyAsync`, `Controllers/ReportsController.cs` |
| FR-25 | Financial report / revenue history | `ReportService.FinancialAsync` (admin only) |
| FR-26 | Hardware usage + maintenance report | `ReportService.HardwareAsync` |
| FR-27 | Export Excel / PDF | `Services/ExportService.cs` (ClosedXML + QuestPDF), `ReportsController.Export` |

Non-functional requirements
| NFR | How |
|---|---|
| Performance < 1 s | Small indexed queries (indexes in `AppDbContext`), split queries, one `SaveChanges` per action; `Program.cs` logs any request slower than 1 s as `SLOW` |
| Security | PBKDF2-SHA256 salted hash (`Helpers/Infrastructure.cs`), cookie login, role policies, anti-forgery token on every POST |
| Audit | `Services/AuditService.cs` writes `logs/audit-<date>.log`: logins, session start/pause/resume/close/move, POS, payments, device status changes, admin edits. Admin page: Admin -> Audit log |
| Backup | `scripts/backup.ps1` (Windows) and `scripts/backup.sh` (Linux/macOS) |
| Usability | Bootstrap screens, one dashboard for all daily work |
| Scalability / maintainability | Layered MVC, services behind one `AppDbContext`; adding PCs = adding rows in Hardware inventory |
| 24/7 reliability | Business errors are caught and shown as messages (`BaseController.TryAsync`); the app has no in-memory state except pending customer requests |

### Daily backup
Windows Task Scheduler, run once in a terminal (daily at 03:00):
`schtasks /create /sc daily /st 03:00 /tn "CyberBackup" /tr "powershell -ExecutionPolicy Bypass -File C:\path\cyber-management-system\scripts\backup.ps1"`

## 7. Contradictions, gaps and what we assumed (nothing was changed silently)
1. **Database engine.** SRS says MySQL/PostgreSQL; the project brief says SQL Server LocalDB or SQLite. **We used SQLite** (works everywhere, no install). The ERD is unchanged. LocalDB is Windows-only.
2. **ERD has no "booked time" column**, but FR-14/FR-15 need a countdown. **Assumption:** while a session is Active/Paused, `end_time` = planned end (start + prepaid minutes); `NULL` = open-ended session (no countdown, pay for what is used). After close, `end_time` = real end.
3. **ERD has no "pause started at" column**, needed to freeze the clock correctly. **This is the one deviation from the ERD:** we added one nullable column `paused_at` to SESSION. Without it a pause would be lost if the server restarts. Everything else is exactly the 8 tables / columns of the ERD.
4. **ENUM values are not listed.** Assumed: role Admin/Staff/Customer; device type PC/Console; device status Available/Busy/Maintenance; session status Active/Paused/Closed; payment method Cash/Card.
5. **Class diagram vs ERD:** the class diagram has User with 3 subclasses, the ERD one USER table. Implemented as one `user` table with `role` (as in the ERD).
6. **No table for customer requests (FR-16, FR-18) and no table for the audit log.** To keep exactly 8 tables, requests wait in memory (`RequestQueueService`, lost if the server restarts) and the audit log is a text file.
7. **Loyalty rules are not defined.** Assumed: customer earns 1 point per 10 EGP paid; 1 point is worth 0.10 EGP on redemption; points cannot exceed the bill. Constants are in `BillingService`.
8. **PAYMENT.total** is assumed to be the amount actually paid (after the discount); `discount` = value of redeemed points.
9. **"Unique ID" login (FR-01):** user_id or e-mail both work.
10. **"Lock PC" on the web** cannot lock the real operating system. We show a full-screen overlay that covers the page and ask the customer to see the front desk (as the brief says). For a real lounge run the browser in kiosk mode. The SRS mentions "client software on each PC": here the browser is the client.
11. **Time up does not auto-close the session**: the PC locks, staff close it and take payment. Billing never counts time after the planned end.
12. **"Encrypted passwords"** (SRS) is implemented as a one-way salted hash, which is the correct practice.
13. **Currency** is assumed EGP. Dates are stored in UTC and shown in the PC's local time.
14. A pricing plan price change also affects the bill of sessions not yet paid (bill uses the current plan price). Plans / devices / members with history cannot be deleted (history must stay).
15. The SRS says staff can set a device to "Busy": we allow it only when no session is running, because opening a session sets Busy automatically.

## 8. Tests (`CyberManagementSystem.Tests`, 34 tests)
Billing to the second, paused time, prepaid cap, items, loyalty limits; busy/maintenance device refusal; pause/resume; close; move; one payment per session; points redemption and earning; POS stock; role matrix; password hashing; login by ID/e-mail; duplicate e-mail; device-status audit.
