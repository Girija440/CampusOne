# CampusOne — Visual Asset Manifest

This manifest documents the verified brand identity assets, custom SVG icon system, profile placeholders, and editorial illustrations created for **CampusOne**.

---

## 1. Official Brand Colour Palette

| Role | Name | Hex |
|---|---|---|
| Primary Brand | Deep Navy | `#17263C` |
| Secondary Brand | Secondary Navy | `#243B55` |
| Primary Light Background | Warm Ivory | `#F8F6F0` |
| Secondary Light Surface | Soft Cream | `#F1EDE3` |
| Primary Accent | Champagne Gold | `#C6A66B` |
| Secondary Accent | Muted Gold | `#A88B56` |
| Body / Dark Neutral | Charcoal | `#30343B` |
| Subtle Divider / Border | Soft Grey | `#E8E7E2` |
| Card Surface | White | `#FFFFFF` |
| Status — Success | Success Green | `#427A61` |
| Status — Warning | Warning Amber | `#B9893D` |
| Status — Error | Error Red | `#B85C5C` |

---

## 2. Brand Logo Assets

All logo variations share the exact same geometric symbol (Deep Navy/White architectural **C-arch** enclosing a Champagne Gold numeral **1** pillar) and clean `Campus` / `One` wordmark proportions.

| Filename | Format | Location | Dimensions | Intended Purpose & Usage |
|---|---|---|---|---|
| `campusone-logo.svg` | SVG | `Images/` | `264 × 64` (scalable) | Primary horizontal logo for light backgrounds (public headers, light cards, printable headers) |
| `campusone-logo-white.svg` | SVG | `Images/` | `264 × 64` (scalable) | White/gold horizontal logo for dark navy backgrounds (`_Sidebar.cshtml`, dark auth panels) |
| `campusone-symbol.svg` | SVG | `Images/` | `64 × 64` (scalable) | Standalone brand symbol (collapsed sidebar mark, compact mobile header, watermarks) |
| `campusone-favicon.svg` | SVG | `Icons/` | `64 × 64` (scalable) | Rounded `#17263C` browser tab favicon (`<link rel="icon" type="image/svg+xml" href="~/Icons/campusone-favicon.svg" />`) |
| `campusone-logo-horizontal.png` | PNG (RGBA transparent) | `Images/` | `1056 × 256` | High-resolution horizontal transparent PNG for emails, PDFs, and legacy fallbacks |
| `campusone-logo-transparent.png` | PNG (RGBA transparent) | `Images/` | `800 × 600` | Stacked centered transparent PNG for report cards, certificates, modals, and general branding |

---

## 3. Custom SVG Icon System (`Icons/`)

**Naming convention:** lowercase, hyphenated descriptors (`<name>.svg`).  
**Style specification:** `24 × 24` `viewBox`, transparent background, `fill="none"`, `stroke="currentColor"`, `stroke-width="1.8"`, `stroke-linecap="round"`, `stroke-linejoin="round"`. Recolour via CSS `color` property (`#17263C`, `#FFFFFF`, `#C6A66B`, etc.). Readable at `16px`, `20px`, and `24px`.

### Navigation & Module Icons
| Filename | Intended Purpose | Recommended Usage |
|---|---|---|
| `dashboard.svg` | Dashboard | Main sidebar & breadcrumb (`18px`–`20px`) |
| `admission.svg` | Student Admission | Sidebar & admission action buttons |
| `students.svg` | Students | Sidebar & student directory headers |
| `teachers.svg` | Teachers | Sidebar & faculty directory |
| `parents.svg` | Parents | Sidebar & guardian cards |
| `academic-management.svg` | Academic Management | Sidebar section/overview |
| `classes.svg` | Classes | Sidebar & class cards |
| `sections.svg` | Sections | Sidebar & section hierarchy |
| `subjects.svg` | Subjects | Sidebar & curriculum tables |
| `attendance.svg` | Attendance | Sidebar & attendance marking |
| `timetable.svg` | Timetable | Sidebar & schedule headers |
| `examinations.svg` | Examinations | Sidebar & exam schedules |
| `results.svg` | Results | Sidebar & report cards |
| `fees.svg` | Fees | Sidebar & fee structure views |
| `payments.svg` | Payments | Sidebar & payment receipts |
| `announcements.svg` | Announcements | Sidebar & notice boards |
| `notifications.svg` | Notifications | Sidebar & top header bell |
| `leave-requests.svg` | Leave Requests | Sidebar & leave approval queue |
| `reports.svg` | Reports | Analytics & exportable reports |
| `settings.svg` | Settings | System & account settings |
| `user-profile.svg` | User Profile | Top header account menu & profile |
| `logout.svg` | Logout | Sidebar bottom sign-out action |
| `help-support.svg` | Help and Support | Footer / support drawer |

### Action, Utility & Status Icons
| Filename | Intended Purpose | Recommended Usage |
|---|---|---|
| `search.svg` | Search | Table toolbars & global search input |
| `menu.svg` | Menu | Mobile/desktop sidebar toggle button |
| `close.svg` | Close | Modal dialogs, alerts & mobile drawer close |
| `calendar.svg` | Calendar | Date inputs & academic calendar |
| `upload.svg` | Upload | Admission document upload step |
| `download.svg` | Download | Document & report card downloads |
| `edit.svg` | Edit | Table row & form edit buttons |
| `delete.svg` | Delete | Delete/remove confirmation actions |
| `view-details.svg` | View Details | Record detail navigation links |
| `add-new.svg` | Add New | Primary create buttons |
| `filter.svg` | Filter | Status & class filter controls |
| `print.svg` | Print | Printable receipts & report cards |
| `documents.svg` | Documents | Uploaded document lists |
| `check.svg` | Check | Approval & step completion indicators |
| `warning.svg` | Warning | Validation & pending alert banners |
| `information.svg` | Information | Helper tooltips & info callouts |
| `lock.svg` | Lock | Security, login & restricted access screens |
| `eye.svg` | Eye | Show password / quick preview |
| `eye-off.svg` | Eye Off | Hide password toggle |

**Review Helper:** `Icons/icon-preview.html` renders all 42 icons at `24px`, `20px`, and `16px` for visual inspection (not an MVC application route).

---

## 4. Images, Placeholders & Illustrations (`Images/`)

**Naming convention:** lowercase, hyphenated descriptors (`<category>-<subject>.webp`).

| Filename | Format | Dimensions | Intended Purpose & Recommended Usage |
|---|---|---|---|
| `auth-background.webp` | WebP | `1600 × 1200` | Low-contrast warm ivory architectural backdrop for login/register layouts |
| `forgot-password.webp` | WebP | `900 × 700` | Account security & password recovery illustration |
| `register-illustration.webp` | WebP | `900 × 700` | Registration / onboarding illustration |
| `student-placeholder.webp` | WebP | `600 × 600` | Neutral default avatar for student profiles |
| `teacher-placeholder.webp` | WebP | `600 × 600` | Neutral default avatar for teacher profiles |
| `parent-placeholder.webp` | WebP | `600 × 600` | Neutral default avatar for parent/guardian profiles |
| `admin-placeholder.webp` | WebP | `600 × 600` | Distinct deep-navy default avatar for administrator profiles |
| `empty-students.webp` | WebP | `900 × 700` | Empty state for Student Directory |
| `empty-admissions.webp` | WebP | `900 × 700` | Empty state for Admission Applications |
| `empty-attendance.webp` | WebP | `900 × 700` | Empty state for Attendance records |
| `empty-results.webp` | WebP | `900 × 700` | Empty state for Examination Results / Report Cards |
| `empty-payments.webp` | WebP | `900 × 700` | Empty state for Fee Payments / History |
| `empty-notifications.webp` | WebP | `900 × 700` | Empty state for Notifications / Announcements |
| `empty-documents.webp` | WebP | `900 × 700` | Empty state for Document Repository |
| `empty-search.webp` | WebP | `900 × 700` | Empty state for zero search/filter results |
| `academic-pattern.webp` | WebP | `1200 × 1200` | Subtle warm-ivory geometric pattern for banners and section backgrounds |
| `success-illustration.webp` | WebP | `900 × 700` | Admission submission & action confirmation visual |
| `error-illustration.webp` | WebP | `900 × 700` | Error / access-denied visual |
| `maintenance-illustration.webp` | WebP | `900 × 700` | Maintenance / "Coming Soon" module state visual |

---

## 5. Assets Not Generated (Pending Image Model Capacity)

The following **7 photographic / realistic campus environment assets** require the raster image generation model (`gemini-3.1-flash-image`), which returned `HTTP 503 UNAVAILABLE: No capacity available on the server` during generation. Per quality rules, no synthetic/fake SVG substitutes were created for these photographs:

1. `Images/login-hero.webp` (recommended `1600 × 1200`) — Natural daylight school campus courtyard/entrance photograph
2. `Images/login-decoration.webp` (recommended `1200 × 900`) — Academic desk & sunlit window still-life photograph
3. `Images/dashboard-welcome.webp` (recommended `1600 × 900`) — Warm natural school environment welcome banner
4. `Images/school-campus.webp` (recommended `1600 × 1000`) — Modern school campus exterior photograph
5. `Images/classroom.webp` (recommended `1400 × 1000`) — Bright, organized classroom photograph
6. `Images/library.webp` (recommended `1400 × 1000`) — Calm, sunlit school library photograph
7. `Images/school-building.webp` (recommended `1600 × 1000`) — Educational building exterior photograph

These 7 assets can be generated as soon as `gemini-3.1-flash-image` capacity recovers (or supplied from licensed real campus photography and converted to `.webp`).

