using System.Globalization;
using System.IO;
using CampusOne.Data;
using CampusOne.Filters;
using CampusOne.Models;
using CampusOne.Interfaces;
using Microsoft.EntityFrameworkCore;
using CampusOne.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.FileProviders;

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
    options.ValidationInterval = TimeSpan.FromMinutes(1);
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
            options.ClaimActions.MapJsonKey("email_verified", "email_verified");
            options.CorrelationCookie.HttpOnly = true;
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = !builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.Always
                : CookieSecurePolicy.SameAsRequest;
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
// 3A. REVERSE PROXY FORWARDED HEADERS
// --------------------------------------------------

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;

    // Limit to 1 trusted edge proxy hop by default so client-supplied X-Forwarded-For values cannot spoof RemoteIpAddress
    options.ForwardLimit = builder.Configuration.GetValue<int?>("ReverseProxy:ForwardLimit") ?? 1;
    options.RequireHeaderSymmetry = false;

    if (builder.Environment.IsDevelopment())
    {
        options.AllowedHosts.Add("localhost");
        options.AllowedHosts.Add("127.0.0.1");
        options.AllowedHosts.Add("[::1]");
        options.AllowedHosts.Add("*.ngrok-free.dev");
        options.AllowedHosts.Add("*.ngrok-free.app");
        options.AllowedHosts.Add("*.ngrok.dev");
        options.AllowedHosts.Add("*.ngrok.app");
        options.AllowedHosts.Add("*.ngrok.io");
    }
    else
    {
        // Configurable Render/reverse-proxy CIDRs when pinning exact infrastructure networks
        var configuredCidrs = builder.Configuration["ReverseProxy:KnownProxyCidrs"]?
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (configuredCidrs != null && configuredCidrs.Length > 0)
        {
            foreach (var cidr in configuredCidrs)
            {
                if (System.Net.IPNetwork.TryParse(cidr, out var network))
                {
                    options.KnownIPNetworks.Add(network);
                }
            }
        }
        else
        {
            // Render internal reverse-proxy subnets (only 1 hop accepted due to ForwardLimit = 1)
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.16.0.0/12"));
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("100.64.0.0/10"));
        }

        var renderExternalHost = builder.Configuration["RENDER_EXTERNAL_HOSTNAME"];
        if (!string.IsNullOrWhiteSpace(renderExternalHost))
        {
            options.AllowedHosts.Add(renderExternalHost.Trim());
        }
        options.AllowedHosts.Add("campusone-8xkc.onrender.com");
    }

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
// 3B. DATA PROTECTION KEY PERSISTENCE
// --------------------------------------------------

var dataProtectionPath = builder.Configuration["DataProtection:KeysPath"];
if (string.IsNullOrWhiteSpace(dataProtectionPath))
{
    dataProtectionPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "DataProtection-Keys");
}
Directory.CreateDirectory(dataProtectionPath);

builder.Services.AddDataProtection()
    .SetApplicationName("CampusOne")
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath));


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
builder.Services.AddScoped<IPortalUserResolver, PortalUserResolver>();
builder.Services.AddMemoryCache(options =>
{
    options.SizeLimit = 10_000;
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAdminPasswordResetService, AdminPasswordResetService>();


// --------------------------------------------------
// 5. LOCALIZATION
// --------------------------------------------------

builder.Services.AddLocalization(options =>
{
    options.ResourcesPath = "Resources";
});

builder.Services.AddScoped<EnforcePasswordChangeFilter>();
builder.Services.AddControllersWithViews(options =>
    {
        options.Filters.AddService<EnforcePasswordChangeFilter>();
    })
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
    headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "script-src 'self'; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; " +
        "font-src 'self'; " +
        "connect-src 'self'; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "frame-ancestors 'self'; " +
        "form-action 'self' https://accounts.google.com";
    await next();
});

if (!app.Environment.IsDevelopment())
{
    // Block non-production developer preview assets and source maps in Production
    app.Use(async (context, next) =>
    {
        var reqPath = context.Request.Path.Value;
        if (!string.IsNullOrEmpty(reqPath) &&
            (reqPath.Equals("/Icons/icon-preview.html", StringComparison.OrdinalIgnoreCase) ||
             reqPath.EndsWith(".map", StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        await next();
    });
}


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
