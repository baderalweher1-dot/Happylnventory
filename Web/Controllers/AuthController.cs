using Domain.Interface;
using DTO;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;

namespace Web.Controllers
{
    [ApiController]
    [Route("api/[controller]/[action]")]
    public class AuthController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly IAuthService _authService;
        private readonly ILogger<AuthController> _logger;

        public AuthController(IConfiguration configuration, IAuthService authService, ILogger<AuthController> logger)
        {
            _configuration = configuration;
            _authService = authService;
            _logger = logger;
        }
        [HttpPost]
        public async Task<IActionResult> Login([FromBody] LoginUser model)
        {
            try
            {
                var login = await _authService.LoginUser(model);

                // Correct credentials but the account is switched off. No token is built.
                if (login.Reason == LoginFailureReason.AccountDisabled)
                    return StatusCode(403, new { reason = "AccountDisabled" });

                // Unknown email, wrong password or a deleted account all look the same.
                if (!login.IsSuccessfull)
                    return Unauthorized();

                var user = login.User;
                var tokenHandler = new JwtSecurityTokenHandler();
                var key = Encoding.ASCII.GetBytes(_configuration.GetSection("AppSettings:Token").Value);
                var tokenDescriptor = new SecurityTokenDescriptor
                {
                    Subject = new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                        new Claim(ClaimTypes.Role, user.RoleCode.ToString()),
                        new Claim(ClaimTypes.Name, JsonConvert.SerializeObject(user)),
                    }),
                    Expires = DateTime.Now.AddDays(1),
                    SigningCredentials = new SigningCredentials(
                        new SymmetricSecurityKey(key),
                        SecurityAlgorithms.HmacSha512Signature
                    )
                };
                var token = tokenHandler.CreateToken(tokenDescriptor);
                var tokenString = tokenHandler.WriteToken(token);
                var responseJson = new
                {
                    accessToken = tokenString,
                    expiresIn = tokenDescriptor.Expires,
                    userInfo = user,

                };
                return Ok(responseJson);
            }
            catch (Exception ex)
            {
                // Detail goes to the log, never to an unauthenticated caller.
                _logger.LogError(ex, "Login failed.");
                return StatusCode(500, new { message = "An unexpected error occurred." });
            }
        }
    }
}
