using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using JuniorHub.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace JuniorHub.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(UserManager<AppUser> users, SignInManager<AppUser> signIn, AuthDbContext db, IConfiguration config) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
            return BadRequest(new { message = "أدخل البريد الإلكتروني وكلمة المرور." });
        var user = await users.FindByEmailAsync(req.Email.Trim());
        if (user is null) return Unauthorized(new { message = "البريد الإلكتروني أو كلمة المرور غير صحيحة." });
        var check = await signIn.CheckPasswordSignInAsync(user, req.Password, lockoutOnFailure: true);
        if (check.IsLockedOut) return StatusCode(StatusCodes.Status423Locked, new { message = "تم إيقاف المحاولات مؤقتًا. حاول مرة أخرى بعد 10 دقائق." });
        if (!check.Succeeded) return Unauthorized(new { message = "البريد الإلكتروني أو كلمة المرور غير صحيحة." });
        var student = await users.Users.Include(x => x.Student!).ThenInclude(x => x.School).SingleOrDefaultAsync(x => x.Id == user.Id);
        if (student?.Student is null) return StatusCode(StatusCodes.Status403Forbidden, new { message = "هذا الحساب غير مربوط بملف طالب." });
        await users.ResetAccessFailedCountAsync(user);
        var now = DateTime.UtcNow;
        user.LastLoginUtc = new DateTimeOffset(now, TimeSpan.Zero);
        var saved = await users.UpdateAsync(user);
        if (!saved.Succeeded) return Problem("تعذر حفظ وقت تسجيل الدخول. حاول مرة أخرى.", statusCode: StatusCodes.Status500InternalServerError);
        var expires = now.Add(req.RememberMe ? TimeSpan.FromDays(14) : TimeSpan.FromHours(1));
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()), new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email!), new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, "Student"), new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"], claims, now, expires,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!)), SecurityAlgorithms.HmacSha256));
        return Ok(new { accessToken = new JwtSecurityTokenHandler().WriteToken(token), tokenType = "Bearer", expiresAt = expires,
            user = new { user.Id, user.FullName, user.Email, role = "Student", student.Student.SchoolId, school = student.Student.School.Name,
                student.Student.Grade, student.Student.ClassName, student.Student.StudentRef } });
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => new
        {
            u.Id, u.FullName, u.Email, student = u.Student == null ? null : new
            {
                u.Student.SchoolId, school = u.Student.School.Name, u.Student.Grade, u.Student.ClassName,
                u.Student.StudentRef, u.Student.TotalXp, u.Student.StreakDays, u.Student.ActiveTrackId
            }
        }).SingleOrDefaultAsync();
        return user is null ? NotFound() : Ok(new { user.Id, user.FullName, user.Email, role = "Student", user.student });
    }
}

public sealed record LoginRequest(string? Email, string? Password, bool RememberMe = false);
