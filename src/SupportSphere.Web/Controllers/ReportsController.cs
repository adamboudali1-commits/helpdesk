using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SupportSphere.Web.Controllers;

[Authorize(Policy = "AgentOnly")]
public class ReportsController : Controller
{
    public IActionResult Index() => View();
}
