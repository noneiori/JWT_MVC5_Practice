using System.Security.Claims;
using System.Web.Mvc;
using JWT_MVC5.Filters;

namespace JWT_MVC5.Controllers
{
    [JwtAuthorize]
    public class AdminController : Controller
    {
        public ActionResult Index()
        {
            // 透過JwtAuthorize過濾器，這裡已經確保用戶已認證
            var username = User.Identity.Name;
            ViewBag.Username = username;
            return View();
        }
        
        [HttpPost]
        public ActionResult GetUserInfo()
        {
            // 透過JwtAuthorize過濾器，這裡已經確保用戶已認證
            var username = User.Identity.Name;
            return Json(new { 
                success = true, 
                username = username,
                message = "Authentication successful" 
            });
        }
    }
}