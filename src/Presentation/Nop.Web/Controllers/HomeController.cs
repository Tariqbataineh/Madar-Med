using Microsoft.AspNetCore.Mvc;
using Nop.Web.Framework.Mvc.Filters;

namespace Nop.Web.Controllers;

public partial class HomeController : BasePublicController
{
    [SaveLastContinueShoppingPage]
    public virtual IActionResult Index()
    {
        return View();
    }

    [HttpGet("~/departments")]
    public virtual IActionResult Departments() => View("~/Themes/NabdMed/Views/Home/Departments.cshtml");

    [HttpGet("~/help")]
    public virtual IActionResult Help() => View("~/Themes/NabdMed/Views/Home/Help.cshtml");
}
