using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Infrastructure.Extensions;
using SupportSphere.Infrastructure.Options;
using SupportSphere.Web.Helpers;
using SupportSphere.Web;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSupportSphereInfrastructure(builder.Configuration);
builder.Services.AddDatabaseDeveloperPageExceptionFilter();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserContext, HttpCurrentUserContext>();

builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
    {
        options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource));
    });
builder.Services.AddRazorPages();

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
builder.Services.AddAuthentication()
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ClockSkew = TimeSpan.FromMinutes(2)
        };
    });

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
    options.SlidingExpiration = true;
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AgentOnly", policy => policy.RequireRole("Agent technique", "Agent helpdesk"));
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Agent helpdesk"));
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<SupportSphereDbContext>();
    // await dbContext.Database.MigrateAsync(); // Removed to allow EnsureCreatedAsync to work
}

await app.Services.SeedSupportSphereAsync();

var supportedCultures = new[]
{
    new CultureInfo("fr")
};

var localizationOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("fr"),
    ApplyCurrentCultureToResponseHeaders = true,
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures
};
localizationOptions.RequestCultureProviders =
[
    new CookieRequestCultureProvider(),
    new QueryStringRequestCultureProvider(),
    new AcceptLanguageHeaderRequestCultureProvider()
];

app.UseRequestLocalization(localizationOptions);

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

var identityControllerAliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "Dashboard",
    "Tickets",
    "AgentWorkspace",
    "KnowledgeBase",
    "Automation",
    "SlaSettings",
    "Reports",
    "UserManagement",
    "Home"
};

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/Identity", out var remainder)
        && !string.IsNullOrWhiteSpace(remainder.Value))
    {
        var firstSegment = remainder.Value.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(firstSegment) && identityControllerAliases.Contains(firstSegment))
        {
            context.Response.Redirect($"{remainder}{context.Request.QueryString}");
            return;
        }
    }

    await next();
});

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Tickets}/{action=Index}/{id?}");

app.MapControllers();
app.MapRazorPages();

app.Run();
