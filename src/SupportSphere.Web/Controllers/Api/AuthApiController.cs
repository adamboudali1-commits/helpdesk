using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SupportSphere.Infrastructure.Identity;
using SupportSphere.Infrastructure.Options;
using SupportSphere.Web;
using SupportSphere.Web.Models.Api;

namespace SupportSphere.Web.Controllers.Api;

[ApiController]
[Route("api/auth")]
public class AuthApiController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly JwtOptions _jwtOptions;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public AuthApiController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IOptions<JwtOptions> jwtOptions,
        IStringLocalizer<SharedResource> localizer)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _jwtOptions = jwtOptions.Value;
        _localizer = localizer;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterApiRequest request)
    {
        var existing = await _userManager.FindByEmailAsync(request.Email);
        if (existing != null)
        {
            return BadRequest(new { message = _localizer["Email already in use."] });
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            FullName = request.DisplayName,
            DisplayName = request.DisplayName,
            EmailConfirmed = false,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            IsDeleted = false
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            return BadRequest(new { message = string.Join("; ", createResult.Errors.Select(x => x.Description)) });
        }

        await _userManager.AddToRoleAsync(user, "Utilisateur");
        var confirmationToken = await _userManager.GenerateEmailConfirmationTokenAsync(user);

        return Ok(new
        {
            message = _localizer["User registered. Confirm email before login."],
            userId = user.Id,
            confirmationToken
        });
    }

    [HttpPost("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailApiRequest request)
    {
        if (!Guid.TryParse(request.UserId, out var userId))
        {
            return BadRequest(new { message = _localizer["Invalid user id."] });
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            return NotFound(new { message = _localizer["User not found."] });
        }

        var result = await _userManager.ConfirmEmailAsync(user, request.Token);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = string.Join("; ", result.Errors.Select(x => x.Description)) });
        }

        return Ok(new { message = _localizer["Email confirmed."] });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginApiRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null || !user.IsActive || user.IsDeleted)
        {
            return Unauthorized(new { message = _localizer["Invalid credentials."] });
        }

        if (!user.EmailConfirmed)
        {
            return Unauthorized(new { message = _localizer["Email is not confirmed."] });
        }

        var signInResult = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!signInResult.Succeeded)
        {
            return Unauthorized(new { message = _localizer["Invalid credentials."] });
        }

        var roles = await _userManager.GetRolesAsync(user);
        var token = BuildToken(user, roles);
        return Ok(token);
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordApiRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null)
        {
            return Ok(new { message = _localizer["If the email exists, a reset token has been generated."] });
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        return Ok(new
        {
            message = _localizer["Password reset token generated."],
            token
        });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordApiRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null)
        {
            return BadRequest(new { message = _localizer["Invalid request."] });
        }

        var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = string.Join("; ", result.Errors.Select(x => x.Description)) });
        }

        return Ok(new { message = _localizer["Password reset successful."] });
    }

    private TokenApiResponse BuildToken(ApplicationUser user, IEnumerable<string> roles)
    {
        var roleList = roles.ToList();
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Name, user.DisplayName)
        };

        claims.AddRange(roleList.Select(role => new Claim(ClaimTypes.Role, role)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtOptions.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(_jwtOptions.ExpiryMinutes);

        var jwtToken = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: credentials);

        return new TokenApiResponse
        {
            AccessToken = new JwtSecurityTokenHandler().WriteToken(jwtToken),
            ExpiresAtUtc = expires,
            UserId = user.Id.ToString(),
            Roles = roleList
        };
    }
}
