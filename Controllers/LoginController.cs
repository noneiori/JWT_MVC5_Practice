using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Web.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Configuration;

namespace JWT_MVC5.Controllers
{
    public class LoginController : Controller
    {
        private readonly string _secretKey = ConfigurationManager.AppSettings["JwtSecretKey"] ?? "YourSecretKeyHereShouldBeLongEnough123456789";
        private readonly string _issuer = ConfigurationManager.AppSettings["JwtIssuer"] ?? "JWT_MVC5";
        private readonly string _audience = ConfigurationManager.AppSettings["JwtAudience"] ?? "JWT_MVC5_Users";

        public ActionResult Index()
        {
            return View();
        }

        [HttpPost]
        public ActionResult Login(string username, string password)
        {
            if (ValidateUser(username, password))
            {
                var token = GenerateJwtToken(username);
                
                return Json(new { 
                    success = true, 
                    token = token,
                    message = "登入成功" 
                });
            }

            return Json(new { 
                success = false, 
                message = "使用者名稱或密碼錯誤" 
            });
        }

        private bool ValidateUser(string username, string password)
        {
            // 這裡應該實作真實的使用者驗證邏輯
            // 例如：從資料庫查詢使用者資料
            // 目前使用簡單的示例驗證
            return username == "admin" && password == "password";
        }

        private string GenerateJwtToken(string username)
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.ASCII.GetBytes(_secretKey);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, username),
                new Claim(ClaimTypes.NameIdentifier, username),
                new Claim("username", username)
            };

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddHours(24),
                Issuer = _issuer,
                Audience = _audience,
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(key),
                    SecurityAlgorithms.HmacSha256Signature)
            };

            var token = tokenHandler.CreateToken(tokenDescriptor);
            return tokenHandler.WriteToken(token);
        }

        [HttpPost]
        public ActionResult ValidateToken(string token)
        {
            try
            {
                var tokenHandler = new JwtSecurityTokenHandler();
                var key = Encoding.ASCII.GetBytes(_secretKey);

                var validationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ValidateIssuer = true,
                    ValidIssuer = _issuer,
                    ValidateAudience = true,
                    ValidAudience = _audience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                };

                SecurityToken validatedToken;
                var principal = tokenHandler.ValidateToken(token, validationParameters, out validatedToken);

                return Json(new { 
                    success = true, 
                    username = principal.Identity.Name,
                    message = "Token 有效" 
                });
            }
            catch (Exception ex)
            {
                return Json(new { 
                    success = false, 
                    message = "Token 無效: " + ex.Message 
                });
            }
        }
    }
}