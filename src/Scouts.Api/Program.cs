using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = IdentityConstants.BearerScheme;
    options.DefaultChallengeScheme = IdentityConstants.BearerScheme;
    options.DefaultScheme = IdentityConstants.BearerScheme;
}).AddBearerToken(IdentityConstants.BearerScheme);

builder.Services.AddAuthorization(options => options.AddPolicy(AppPolicies.ManageUsers,
    policy => policy.RequireAuthenticatedUser().AddRequirements(new ManageUsersRequirement())));
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ManageUsersHandler>();
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<AppDbContext>()
.AddSignInManager()
.AddDefaultTokenProviders()
.AddApiEndpoints();

builder.Services.AddSingleton<IEmailSender<ApplicationUser>, DevelopmentEmailSender>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ScopeAccessService>();
builder.Services.AddScoped<FileStorageService>();
builder.Services.AddScoped<DatabaseSeeder>();
// Every error leaves the API as ProblemDetails JSON (never an HTML page or a stack trace): see GlobalExceptionHandler.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddCors(options => options.AddPolicy("Client", policy =>
{
    var origins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
}));

var app = builder.Build();
app.UseExceptionHandler();   // first: catches exceptions from everything below
app.UseStatusCodePages();    // empty 4xx/5xx bodies (Forbid(), NotFound()) become ProblemDetails too
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseCors("Client");
app.UseAuthentication();
app.UseAuthorization();
app.MapGroup("/identity").MapIdentityApi<ApplicationUser>();
app.MapControllers();
// Used by the client while it shows the "server unavailable" banner (ServerStatus): healthy only when the DB answers too,
// otherwise the client would flip back to "online" while every real call still fails with 503.
app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "healthy", utc = DateTime.UtcNow })
        : Results.Problem(title: "The database is temporarily unavailable.", statusCode: StatusCodes.Status503ServiceUnavailable));

using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();

await app.RunAsync();

public partial class Program;
