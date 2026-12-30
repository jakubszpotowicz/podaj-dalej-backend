using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PodajDalej.Application.Abstractions;
using PodajDalej.Application.Accounts;
using PodajDalej.Application.Photos;
using PodajDalej.Infrastructure.Email;
using PodajDalej.Infrastructure.Identity;
using PodajDalej.Infrastructure.Persistence;
using PodajDalej.Infrastructure.Photos;

namespace PodajDalej.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Missing ConnectionStrings:DefaultConnection configuration.");

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
            }));

        // Read the user from the "Authorization: Bearer <access token>" header.
        var jwtKey = AccessTokenGenerator.CreateKey(configuration["Jwt:Key"], isDevelopment);
        services.AddSingleton(new AccessTokenGenerator(jwtKey));
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false; // Keep short claim names such as "sub".
                options.TokenValidationParameters = AccessTokenGenerator.CreateValidationParameters(jwtKey);
            });
        services.AddAuthorization();

        // Base Identity persistence and policy.
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            // The user name is the email, so allow every character valid in an email address.
            options.User.AllowedUserNameCharacters = "";
            options.SignIn.RequireConfirmedEmail = true;

            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;

            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.Lockout.AllowedForNewUsers = true;
        })
        .AddRoles<IdentityRole<Guid>>()
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddSignInManager()
        .AddDefaultTokenProviders();

        // How long links from emails work.
        services.Configure<DataProtectionTokenProviderOptions>(options =>
            options.TokenLifespan = TimeSpan.FromHours(24));

        services.Configure<EmailOptions>(configuration.GetSection("Email"));
        services.Configure<FrontendOptions>(configuration.GetSection("Frontend"));
        services.Configure<PhotoStorageOptions>(configuration.GetSection("PhotoStorage"));
        services.AddSingleton<IPhotoStorage, S3PhotoStorage>();
        services.AddScoped<IPhotoService, PhotoService>();
        services.AddTransient<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<ISessionService, SessionService>();

        return services;
    }
}
