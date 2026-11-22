using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using TaskManagerLE.Authorization;
using TaskManagerLE.Data;
using TaskManagerLE.Models;
using TaskManagerLE.Services;

var builder = WebApplication.CreateBuilder(args);

// Inject Services
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ProjectService>();
builder.Services.AddScoped<TaskService>();
builder.Services.AddScoped<TrashService>();
builder.Services.AddScoped<DashboardService>();

// Email: real SMTP in Production, console log everywhere else (Development, integration tests).
// Registered before AddIdentity so Identity's no-op default doesn't win.
if (builder.Environment.IsProduction()) {
    // ValidateOnStart: a missing or invalid Smtp setting stops the app at startup,
    // instead of failing later when the first email is sent.
    builder.Services.AddOptions<SmtpOptions>()
        .Bind(builder.Configuration.GetSection(SmtpOptions.SectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();
    builder.Services.AddTransient<IEmailSender, SmtpEmailSender>();
}
else {
    builder.Services.AddTransient<IEmailSender, LoggingEmailSender>();
}

// Authorization
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.ProjectOwner, policy => policy.Requirements.Add(new ProjectOwnerRequirement()));
builder.Services.AddScoped<IAuthorizationHandler, ProjectOwnerHandler>();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"), sql => sql.EnableRetryOnFailure()));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
        options.User.AllowedUserNameCharacters =
            "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_";
    })
    .AddErrorDescriber<FriendlyIdentityErrorDescriber>()
    .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.AddControllersWithViews();

var app = builder.Build();

// User Seeding
using (var scope = app.Services.CreateScope()) {
    DatabaseFacade database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database;
    // Integration tests run on SQLite, which can't run the SQL Server migrations, so build the tables from the model instead.
    if (app.Environment.IsEnvironment("Testing"))
        await database.EnsureCreatedAsync();
    else
        await database.MigrateAsync();
    await UserSeeder.SeedAsync(scope.ServiceProvider, app.Configuration);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment()) {
    // Unhandled exceptions are logged, then the request is re-run against the friendly 500 page.
    // In Development the detailed developer exception page is shown instead.
    app.UseExceptionHandler("/Home/Error");

    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

// {0} is replaced with the status code, so HomeController.Status can tell a 404 from e.g. a 400.
app.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}");

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
