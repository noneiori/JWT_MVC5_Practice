using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Web;
using System.Web.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.Configuration;

namespace JWT_MVC5.Filters
{
    public class JwtAuthorizeAttribute : AuthorizeAttribute
    {
        private readonly string _secretKey = ConfigurationManager.AppSettings["JwtSecretKey"] ?? "YourSecretKeyHereShouldBeLongEnough123456789";
        private readonly string _issuer = ConfigurationManager.AppSettings["JwtIssuer"] ?? "JWT_MVC5";
        private readonly string _audience = ConfigurationManager.AppSettings["JwtAudience"] ?? "JWT_MVC5_Users";

        public override void OnAuthorization(AuthorizationContext filterContext)
        {
            try
            {
                var token = GetTokenFromRequest(filterContext.HttpContext.Request);
                
                if (string.IsNullOrEmpty(token))
                {
                    System.Diagnostics.Debug.WriteLine("[JwtAuthorize] No token found in request");
                    HandleUnauthorizedRequest(filterContext);
                    return;
                }

                var username = ValidateTokenAndGetUsername(token);
                System.Diagnostics.Debug.WriteLine($"[JwtAuthorize] Authorized user: {username}");
                
                // 設定當前用戶資訊到Controller中
                var identity = new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.Name, username),
                    new Claim(ClaimTypes.NameIdentifier, username)
                }, "jwt");
                
                filterContext.HttpContext.User = new ClaimsPrincipal(identity);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[JwtAuthorize] Token validation failed: {ex.Message}");
                HandleUnauthorizedRequest(filterContext);
            }
        }

        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            if (filterContext.HttpContext.Request.IsAjaxRequest())
            {
                // AJAX請求返回JSON
                filterContext.Result = new JsonResult
                {
                    Data = new { success = false, message = "Unauthorized. Please login." },
                    JsonRequestBehavior = JsonRequestBehavior.AllowGet
                };
                filterContext.HttpContext.Response.StatusCode = 401;
            }
            else
            {
                // 一般請求重導向到登入頁面
                filterContext.Result = new RedirectResult("/Login");
            }
        }

        private string GetTokenFromRequest(HttpRequestBase request)
        {
            var authHeader = request.Headers["Authorization"];
            if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer "))
            {
                return authHeader.Substring(7);
            }
            return null;
        }

        private string ValidateTokenAndGetUsername(string token)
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

            var usernameClaim = principal.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Name);
            return usernameClaim?.Value ?? "Unknown";
        }
    }
}