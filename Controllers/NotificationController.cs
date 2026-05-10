using LinkUp.Models.Domain;
using LinkUp.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LinkUp.Controllers
{
    [Authorize]
    public class NotificationController : Controller
    {
        private readonly INotificationService _notificationService;
        private readonly UserManager<AppUser> _userManager;

        public NotificationController(
            INotificationService notificationService,
            UserManager<AppUser> userManager)
        {
            _notificationService = notificationService;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User)!;
            var notifications = await _notificationService.GetNotificationsAsync(userId, 50);
            var unreadCount = await _notificationService.GetUnreadCountAsync(userId);

            var vm = new LinkUp.Models.ViewModels.NotificationIndexViewModel
            {
                Notifications = notifications,
                UnreadCount = unreadCount
            };

            await _notificationService.MarkAllAsReadAsync(userId);
            return View(vm);
        }

        [HttpPost]
        public async Task<IActionResult> MarkRead(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            await _notificationService.MarkAsReadAsync(id, userId);
            return Json(new { success = true });
        }

        [HttpGet]
        public async Task<IActionResult> GetUnreadCount()
        {
            var userId = _userManager.GetUserId(User)!;
            var count = await _notificationService.GetUnreadCountAsync(userId);
            return Json(new { count });
        }

        [HttpGet]
        public async Task<IActionResult> GetRecent()
        {
            var userId = _userManager.GetUserId(User)!;
            var notifications = await _notificationService.GetNotificationsAsync(userId, 10);
            return Json(notifications);
        }
    }
}