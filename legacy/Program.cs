using System.Text;
using System.Security.Claims;
using JuniorHub.Api;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<AuthDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddIdentityCore<AppUser>(o =>
{
    o.User.RequireUniqueEmail = true;
    o.Lockout.AllowedForNewUsers = true;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
})
.AddRoles<IdentityRole<Guid>>()
.AddEntityFrameworkStores<AuthDbContext>()
.AddSignInManager();

var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is missing.");
if (Encoding.UTF8.GetByteCount(jwtKey) < 32) throw new InvalidOperationException("Jwt:Key must contain at least 32 UTF-8 bytes.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidateAudience = true, ValidAudience = builder.Configuration["Jwt:Audience"],
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30),
        RoleClaimType = ClaimTypes.Role, NameClaimType = ClaimTypes.NameIdentifier
    };
});
builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Junior Hub API", Version = "v1", Description = "واجهات الطالب التجريبية للتعلّم والإرشاد والمهام والمحاكاة الوظيفية" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization", Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
        In = ParameterLocation.Header, Description = "أدخل رمز الدخول فقط بدون كتابة كلمة Bearer."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = Array.Empty<string>()
    });
});
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? ["http://localhost:3000", "http://localhost:5173"])
    .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
    await db.Database.EnsureCreatedAsync();
    await db.Database.ExecuteSqlRawAsync("IF COL_LENGTH(N'dbo.AspNetUsers', N'LastLoginUtc') IS NULL ALTER TABLE dbo.AspNetUsers ADD LastLoginUtc datetimeoffset NULL;");
    await DomainSeeder.EnsureSchemaAsync(db);
    await DemoSeeder.SeedAsync(scope.ServiceProvider, builder.Configuration);
    await DomainSeeder.SeedAsync(db);
}
app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

static class DemoSeeder
{
    private static readonly Guid SchoolId = Guid.Parse("d6eb75db-9411-45aa-9de6-776c3c076243");
    private static readonly Guid StudentId = Guid.Parse("f6cf1bb9-5665-4429-b85a-14dd52ecc903");
    private static readonly Guid StudentRef = Guid.Parse("7013eb31-a250-453c-8c78-19799810a185");

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        var db = services.GetRequiredService<AuthDbContext>();
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        if (!await roles.RoleExistsAsync("Student"))
            (await roles.CreateAsync(new IdentityRole<Guid>("Student"))).EnsureSuccess();

        var email = config["DemoAccount:Email"] ?? throw new InvalidOperationException("DemoAccount:Email is missing.");
        var password = config["DemoAccount:Password"] ?? throw new InvalidOperationException("DemoAccount:Password is missing.");
        if (!await db.Schools.AnyAsync(s => s.Id == SchoolId))
            db.Schools.Add(new School { Id = SchoolId, Name = "Ahmed Maher Primary School", City = "Cairo", Country = "EG" });

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser
            {
                Id = StudentId, UserName = email, Email = email, EmailConfirmed = true, FullName = "Mohammed Yasser",
                LockoutEnabled = true, CreatedAt = DateTimeOffset.UtcNow
            };
            var created = await users.CreateAsync(user, password);
            created.EnsureSuccess();
            (await users.AddToRoleAsync(user, "Student")).EnsureSuccess();
        }

        if (!await db.Set<StudentProfile>().AnyAsync(s => s.Id == user.Id))
            db.Set<StudentProfile>().Add(new StudentProfile
            {
                Id = user.Id, SchoolId = SchoolId, Grade = 9, ClassName = "9A", StudentRef = StudentRef,
                TotalXp = 0, StreakDays = 0
            });

        await db.SaveChangesAsync();
    }
}

static class IdentityResultExtensions
{
    public static void EnsureSuccess(this IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}
