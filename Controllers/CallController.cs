using LinkUp.Data;
using LinkUp.Models.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LinkUp.Controllers
{
    [Authorize]
    public class CallController : Controller
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly AppDbContext _db;

        public CallController(UserManager<AppUser> userManager, AppDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        // 1-on-1 call page
        public async Task<IActionResult> OneToOne(string friendId, string callType = "video")
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return RedirectToAction("Login", "Account");

            var friend = await _userManager.FindByIdAsync(friendId);
            if (friend == null) return NotFound();

            ViewBag.CurrentUserId = currentUser.Id;
            ViewBag.CurrentUserName = $"{currentUser.FirstName} {currentUser.LastName}";
            ViewBag.CurrentUserAvatar = currentUser.ProfilePicture;
            ViewBag.FriendId = friendId;
            ViewBag.FriendName = $"{friend.FirstName} {friend.LastName}";
            ViewBag.FriendAvatar = friend.ProfilePicture;
            ViewBag.CallType = callType;

            return View();
        }

        // Group call page
        public async Task<IActionResult> Group(int groupId, string callType = "video")
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null) return RedirectToAction("Login", "Account");

            var group = await _db.Groups
                .Include(g => g.Members)
                    .ThenInclude(m => m.User)
                .FirstOrDefaultAsync(g => g.Id == groupId);

            if (group == null) return NotFound();

            bool isMember = group.Members.Any(m => m.UserId == currentUser.Id);
            if (!isMember) return RedirectToAction("Index", "Chat");

            var memberIds = group.Members
                .Where(m => m.UserId != currentUser.Id)
                .Select(m => m.UserId)
                .ToList();

            var memberNames = group.Members
                .ToDictionary(
                    m => m.UserId,
                    m => $"{m.User.FirstName} {m.User.LastName}");

            var memberAvatars = group.Members
                .ToDictionary(
                    m => m.UserId,
                    m => m.User.ProfilePicture ?? "");

            ViewBag.CurrentUserId = currentUser.Id;
            ViewBag.CurrentUserName = $"{currentUser.FirstName} {currentUser.LastName}";
            ViewBag.CurrentUserAvatar = currentUser.ProfilePicture ?? "";
            ViewBag.GroupId = groupId;
            ViewBag.GroupName = group.Name;
            ViewBag.MemberIds = System.Text.Json.JsonSerializer.Serialize(memberIds);
            ViewBag.MemberNames = System.Text.Json.JsonSerializer.Serialize(memberNames);
            ViewBag.MemberAvatars = System.Text.Json.JsonSerializer.Serialize(memberAvatars);
            ViewBag.CallType = callType;

            return View();
        }
    }
}