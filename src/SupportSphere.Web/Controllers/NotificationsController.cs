using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Application.Abstractions.Services;

namespace SupportSphere.Web.Controllers;

[Authorize]
[Route("notifications")]
public class NotificationsController : Controller
{
    private readonly INotificationService _notificationService;
    private readonly ICurrentUserContext _currentUser;

    public NotificationsController(INotificationService notificationService, ICurrentUserContext currentUser)
    {
        _notificationService = notificationService;
        _currentUser = currentUser;
    }

    [HttpGet("unread")]
    public async Task<IActionResult> Unread()
    {
        var data = await _notificationService.GetUnreadAsync(_currentUser.UserId, 12, HttpContext.RequestAborted);
        return Json(data);
    }

    [HttpPost("mark-read/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(Guid id)
    {
        await _notificationService.MarkAsReadAsync(id, _currentUser.UserId, HttpContext.RequestAborted);
        return Redirect(Request.Headers.Referer.ToString());
    }
}
