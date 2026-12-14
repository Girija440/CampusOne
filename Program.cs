using System.Globalization;
using System.IO;
using CampusOne.Data;
using CampusOne.Models;
using CampusOne.Interfaces;
using Microsoft.EntityFrameworkCore;
using CampusOne.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.FileProviders;
using Resend;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// --------------------------------------------------
// 1. DATABASE CONNECTION
// --------------------------------------------------
var useSupabase = builder.Configuration.GetValue<bool>("DatabaseSettings:UseSupabase");
var connectionName = useSupabase ? "SupabaseConnection" : "DefaultConnection";
var connectionString = builder.Configuration.GetConnectionString(connectionName);

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        $"Connection string '{connectionName}' was not found or is empty. Configure it via User Secrets in Development or environment variables in Production.");
}

if (useSupabase)
{
    builder.Services.AddDbContext<ApplicationDbContext, PostgresApplicationDbContext>(options =>
        options.UseNpgsql(connectionString));
}
else
{
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseSqlServer(connectionString));
}


// --------------------------------------------------
// 2. IDENTITY CONFIGURATION
// --------------------------------------------------

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = 8;

    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;

    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
{
    options.TokenLifespan = TimeSpan.FromMinutes(30);
});


// --------------------------------------------------
// 3. COOKIE CONFIGURATION
// --------------------------------------------------

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";

    var isProd = !builder.Environment.IsDevelopment();
    options.Cookie.Name = "CampusOne.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = isProd ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;

    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(2);
});

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(5);
});

builder.Services.ConfigureExternalCookie(options =>
{
    options.Cookie.Name = "CampusOne.ExternalAuth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = !builder.Environment.IsDevelopment() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
});

var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    builder.Services.AddAuthentication()
        .AddGoogle(options =>
        {
            options.ClientId = googleClientId;
            options.ClientSecret = googleClientSecret;
            options.CallbackPath = "/signin-google";
            options.SaveTokens = false;
            options.CorrelationCookie.HttpOnly = true;
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                var isCancelled = string.Equals(
                    context.Request.Query["error"],
                    "access_denied",
                    StringComparison.OrdinalIgnoreCase);
                var reason = isCancelled ? "cancelled" : "failed";
                context.Response.Redirect($"/Account/ExternalLoginFailure?reason={reason}");
                return Task.CompletedTask;
            };
        });
}

// --------------------------------------------------
// 3A. FORWARDED HEADERS FOR LOCAL REVERSE PROXY (NGROK)
// --------------------------------------------------

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;

    // Preserve default loopback proxy trust (127.0.0.1 and ::1) for local ngrok agent;
    // in non-development hosting (e.g., Render), trust internal private reverse-proxy subnets.
    options.ForwardLimit = 2;
    options.RequireHeaderSymmetry = false;

    if (!builder.Environment.IsDevelopment())
    {
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.16.0.0/12"));
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("192.168.0.0/16"));
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("100.64.0.0/10"));
    }

    options.AllowedHosts.Add("localhost");
    options.AllowedHosts.Add("127.0.0.1");
    options.AllowedHosts.Add("[::1]");
    options.AllowedHosts.Add("*.onrender.com");
    options.AllowedHosts.Add("*.ngrok-free.dev");
    options.AllowedHosts.Add("*.ngrok-free.app");
    options.AllowedHosts.Add("*.ngrok.dev");
    options.AllowedHosts.Add("*.ngrok.app");
    options.AllowedHosts.Add("*.ngrok.io");

    var extraHosts = builder.Configuration["ReverseProxy:AllowedForwardedHosts"]?
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    if (extraHosts != null)
    {
        foreach (var h in extraHosts)
        {
            options.AllowedHosts.Add(h);
        }
    }
});


// --------------------------------------------------
// 4. SERVICE REGISTRATION
// --------------------------------------------------

builder.Services.AddScoped<IAdmissionService, AdmissionService>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<ITeacherService, TeacherService>();
builder.Services.AddScoped<IAcademicService, AcademicService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddScoped<ITimetableService, TimetableService>();
builder.Services.AddScoped<IAssignmentService, AssignmentService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<ICalendarService, CalendarService>();
builder.Services.AddScoped<IExamService, ExamService>();
builder.Services.AddScoped<IFeeService, FeeService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IAnnouncementService, AnnouncementService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<ILeaveService, LeaveService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();

var emailTimeoutSeconds = Math.Clamp(builder.Configuration.GetValue<int?>("EmailSettings:TimeoutSeconds") ?? 12, 3, 60);
builder.Services.AddResend(options =>
{
    options.ApiToken = builder.Configuration["RESEND_API_KEY"]?.Trim() ?? string.Empty;
    options.ThrowExceptions = false;
})
.ConfigureHttpClient(httpClient =>
{
    httpClient.Timeout = TimeSpan.FromSeconds(emailTimeoutSeconds);
});

builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<IEmailService>(sp => sp.GetRequiredService<EmailService>());
builder.Services.AddScoped<IEmailSender<ApplicationUser>>(sp => sp.GetRequiredService<EmailService>());


// --------------------------------------------------
// 5. LOCALIZATION
// --------------------------------------------------

builder.Services.AddLocalization(options =>
{
    options.ResourcesPath = "Resources";
});

builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization();


// --------------------------------------------------
// 6. BUILD APPLICATION
// --------------------------------------------------

var app = builder.Build();


// --------------------------------------------------
// 6A. REVERSE PROXY FORWARDED HEADERS (MUST PRECEDE REDIRECTS & AUTH)
// --------------------------------------------------

app.UseForwardedHeaders();


// --------------------------------------------------
// 6B. DATABASE MIGRATION & INITIALIZATION
// --------------------------------------------------

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        logger.LogInformation("Database provider selected: {Provider}. Checking pending migrations...",
            useSupabase ? "PostgreSQL (Supabase)" : "SQL Server");

        await context.Database.MigrateAsync();

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        await DbInitializer.InitializeAsync(
            context,
            roleManager,
            userManager,
            builder.Configuration,
            builder.Environment,
            logger);
    }
    catch (Exception ex)
    {
        logger.LogCritical(ex, "Database migration or initialization failed for provider {Provider}. Application startup aborted.",
            useSupabase ? "PostgreSQL (Supabase)" : "SQL Server");
        throw;
    }
}


// --------------------------------------------------
// 7. ERROR HANDLING AND HTTPS
// --------------------------------------------------

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "SAMEORIGIN";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});


// --------------------------------------------------
// 8. STATIC FILES (SERVED BEFORE ROUTING)
// --------------------------------------------------

// Separate root-level static folders first so /CSS/site.css is never shadowed by wwwroot/css/site.css on Windows
// (App_Data is intentionally excluded)
var staticFolders = new[]
{
    "CSS",
    "Script",
    "Images",
    "Icons",
    "Lib"
};

foreach (var folder in staticFolders)
{
    var folderPath = Path.Combine(
        builder.Environment.ContentRootPath,
        folder);

    if (!Directory.Exists(folderPath))
    {
        folderPath = Path.Combine(AppContext.BaseDirectory, folder);
    }

    if (Directory.Exists(folderPath))
    {
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(folderPath),
            RequestPath = "/" + folder,
            OnPrepareResponse = ctx =>
            {
                if (app.Environment.IsDevelopment())
                {
                    ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
                    ctx.Context.Response.Headers.Pragma = "no-cache";
                    ctx.Context.Response.Headers.Expires = "0";
                }
            }
        });
    }
}

// Standard wwwroot static files (e.g., /lib/...)
app.UseStaticFiles();


// --------------------------------------------------
// 9. ROUTING AND LOCALIZATION MIDDLEWARE
// --------------------------------------------------

app.UseRouting();

var supportedCultures = new[]
{
    new CultureInfo("en"),
    new CultureInfo("ta")
};

app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("en"),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures
});


// --------------------------------------------------
// 10. AUTHENTICATION AND AUTHORIZATION
// --------------------------------------------------

app.UseAuthentication();
app.UseAuthorization();


// --------------------------------------------------
// 11. MVC ROUTING
// --------------------------------------------------

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");


// --------------------------------------------------
// 12. RUN APPLICATION
// --------------------------------------------------

await app.RunAsync();
