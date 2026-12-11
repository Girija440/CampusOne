# CampusOne — School Management Platform

**Your Entire Campus. One Intelligent Platform.**

CampusOne is a full-stack ASP.NET Core MVC (.NET 10) school management system built for Indian schools (**1st Standard through 12th Standard** with Higher Secondary streams), powered by Entity Framework Core, SQL Server LocalDB, ASP.NET Core Identity, and optional Google OAuth 2.0 sign-in.

---

## Technology Stack

- **Framework**: ASP.NET Core MVC (.NET 10)
- **Language**: C#, Razor Views, HTML5, CSS3, Vanilla JavaScript
- **ORM & Database**: Entity Framework Core `10.0.15` + Microsoft SQL Server (`CampusOneDB`)
- **Authentication**: ASP.NET Core Identity + Google OAuth 2.0 (`Microsoft.AspNetCore.Authentication.Google`)
- **UI System**: Custom Midnight Purple responsive theme (`CSS/`, `Script/`, `Images/`, `Icons/`)

---

## Core Modules

1. **Authentication & Security**
   - Email/Password Sign-In, Self-Service Parent Registration, Password Reset (`ForgotPassword` / `ResetPassword`), Change Password, Profile management, and Google OAuth 2.0 sign-in & secure account linking.
2. **Role-Based Portals (`Admin`, `Teacher`, `Parent`, `Student`)**
   - Strictly enforced server-side authorization and relational data scoping.
3. **Admissions & People Management**
   - Public online admission application with private document storage (`App_Data/AdmissionDocuments/`), application tracking tokens, concurrency-safe application numbers (`AdmissionSequences`), atomic approval into `Student` + `Parent` records, and full Student/Teacher/Parent directories.
4. **Academic Management (1st–12th Standard)**
   - Academic Years, Standards (`AcademicClasses`), Higher Secondary Streams (`AcademicGroups`), Sections with assigned Class Teachers, Subjects, and Teacher Subject Allocations.
5. **Timetable Management**
   - Academic-year-aware Weekly Grid & List views with Print support, Admin CRUD, role-scoped visibility, and conflict detection (teacher double-booking, class/section period overlap, room collision, timing bounds).
6. **Homework & Assignments (`Assignment` & `AssignmentSubmission`)**
   - Teacher assignment creation with private supporting resources (`App_Data/AssignmentResources/`), student submissions (`App_Data/AssignmentSubmissions/`) preventing duplicates and enforcing due dates, teacher marks evaluation & feedback, parent monitoring, and school-wide Admin overview.
7. **Attendance, Examinations & Report Cards**
   - Class attendance marking, exam setup & subject papers, teacher marks entry, Admin result publishing, and printable Student Report Cards.
8. **Fee Management, Payment History & Official Receipts (`PaymentSequence`)**
   - Fee structure creation, class/student fee invoicing, pending dues monitoring, manual verified payment recording, atomic concurrency-safe receipt numbers (`CO-REC-YYYY-00001`), printable/Save-as-PDF CampusOne receipts, and CSV payment export.
9. **Centralized Notifications & Header Bell**
   - Topbar unread count badge & preview dropdown, mark-read/mark-all-read controls, Admin targeted broadcasts, and automated notifications for assignments, attendance alerts, published exam results, fee payments, calendar events, announcements, and leave decisions.
10. **Reports & Analytics**
    - Role-scoped real database reports (Student Strength, Attendance, Subject Performance, Assignments, Fees) with date/academic-year/class/section/subject filters, interactive charts, Microsoft Excel-compatible CSV downloads, and print-to-PDF layouts.
11. **Academic Calendar (`AcademicEvent`)**
    - Monthly grid + upcoming milestones list integrating custom holidays, PTMs, school events, published exam dates, and assignment deadlines with role and class targeting.

---

## Local Development Setup

### Prerequisites
- .NET 10 SDK
- Visual Studio 2022/2026 (or VS Code / CLI)
- SQL Server LocalDB instance `(localdb)\GirijaSQL`

### 1. Database Configuration & Migrations
The default development connection string in `appsettings.json` is:
```json
"DefaultConnection": "Server=(localdb)\\GirijaSQL;Database=CampusOneDB;Trusted_Connection=True;TrustServerCertificate=True;"
```

To apply pending EF Core migrations without altering existing records:
```powershell
dotnet ef database update
```

### 2. Configuring User Secrets (Do Not Commit Secrets)
Configure development test credentials, Google OAuth, and optional SMTP settings via ASP.NET Core User Secrets:
```powershell
dotnet user-secrets set "TestAccounts:AdminPassword" "<your-local-admin-password>"
dotnet user-secrets set "TestAccounts:TeacherPassword" "<your-local-teacher-password>"
dotnet user-secrets set "TestAccounts:ParentPassword" "<your-local-parent-password>"
dotnet user-secrets set "TestAccounts:StudentPassword" "<your-local-student-password>"

# Optional Google OAuth 2.0
dotnet user-secrets set "Authentication:Google:ClientId" "<your-google-client-id>"
dotnet user-secrets set "Authentication:Google:ClientSecret" "<your-google-client-secret>"

# Optional SMTP / PickupDirectory for Forgot Password email delivery
dotnet user-secrets set "EmailSettings:SmtpHost" "<smtp-host>"
dotnet user-secrets set "EmailSettings:SmtpPort" "587"
dotnet user-secrets set "EmailSettings:EnableSsl" "true"
dotnet user-secrets set "EmailSettings:SenderEmail" "<sender-email>"
dotnet user-secrets set "EmailSettings:Username" "<smtp-username>"
dotnet user-secrets set "EmailSettings:Password" "<smtp-password>"
```

### 3. Demo Account Roles (Development)
After seeding via `DbInitializer`, these role accounts are available using the passwords stored in your local User Secrets:
- **Admin**: `admin@campusone.local`
- **Teacher**: `teacher@campusone.local`
- **Parent**: `parent@campusone.local`
- **Student**: `student@campusone.local`

### 4. Running the Application
- Open `CampusOne.sln` / `CampusOne.csproj` in Visual Studio and press **Ctrl + F5**, OR run:
```powershell
dotnet run --launch-profile https
```
Default HTTPS development URL: `https://localhost:7091`

---

## Project Folder Structure

Root-level asset directories (`CSS/`, `Script/`, `Images/`, `Icons/`, `Lib/`) and private upload directories (`App_Data/`) are intentionally preserved outside `wwwroot/` via `Program.cs` static file configuration:
- `Controllers/`, `Models/`, `ViewModels/`, `Interfaces/`, `Services/`, `Data/`, `Migrations/`, `Views/`
- `CSS/`, `Script/`, `Images/`, `Icons/`, `Lib/`
- `App_Data/AdmissionDocuments/`, `App_Data/AssignmentResources/`, `App_Data/AssignmentSubmissions/` *(private — never served statically)*

---

## Testing & Verification Checklist

1. **Build Check**:
   ```powershell
   dotnet build CampusOne.csproj --no-restore -m:1
   ```
2. **Role Smoke Matrix**:
   - Sign in with each role (`Admin`, `Teacher`, `Parent`, `Student`) and verify Dashboard, Timetable, Homework & Assignments, Reports & Analytics, Notifications Bell, Payments/Receipts, and Academic Calendar.
   - Verify negative authorization checks (Students/Parents/Teachers cannot open `/Timetable/Create`, `/Calendar/Create`, `/Payment/Record`, `/UserManagement`, or another user's private submissions/receipts/notifications).
3. **Production Deployment Notes**:
   - Store `ConnectionStrings:DefaultConnection`, `Authentication:Google:*`, and `EmailSettings:*` in secure environment variables or Key Vault (never in `appsettings.json`).
   - Run behind HTTPS reverse proxy with configured `ReverseProxy:AllowedForwardedHosts`.
   - Back up `CampusOneDB` prior to applying any additive migrations (`dotnet ef migrations script --idempotent`).

