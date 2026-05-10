using LinkUp.Hubs;
using LinkUp.Models.Domain;
using LinkUp.Models.ViewModels;
using LinkUp.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace LinkUp.Controllers
{
    [Authorize]
    public class PostController : Controller
    {
        private readonly IPostService _postService;
        private readonly IFriendService _friendService;
        private readonly INotificationService _notificationService;
        private readonly IHubContext<ChatHub> _hubContext;
        private readonly UserManager<AppUser> _userManager;

        public PostController(
            IPostService postService,
            IFriendService friendService,
            INotificationService notificationService,
            IHubContext<ChatHub> hubContext,
            UserManager<AppUser> userManager)
        {
            _postService = postService;
            _friendService = friendService;
            _notificationService = notificationService;
            _hubContext = hubContext;
            _userManager = userManager;
        }

        // ── Feed ─────────────────────────────────────────────────

        public async Task<IActionResult> Feed()
        {
            var userId = _userManager.GetUserId(User)!;
            var posts = await _postService.GetFeedAsync(userId);

            var vm = new FeedViewModel
            {
                Posts = posts,
                NewPost = new CreatePostViewModel()
            };

            return View(vm);
        }

        // ── Create ───────────────────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string Content, IFormFile? ImageFile)
        {
            var userId = _userManager.GetUserId(User)!;

            if (string.IsNullOrWhiteSpace(Content) && ImageFile == null)
            {
                TempData["Error"] = "Post cannot be empty";
                return RedirectToAction("Feed");
            }

            await _postService.CreatePostAsync(
                userId,
                Content ?? string.Empty,
                ImageFile);

            return RedirectToAction("Feed");
        }

        // ── Edit ─────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var post = await _postService.GetPostByIdAsync(id, userId);

            if (post == null || !post.IsOwnPost)
                return RedirectToAction("Feed");

            var vm = new EditPostViewModel
            {
                Id = post.Id,
                Content = post.Content,
                ExistingImagePath = post.ImagePath
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditPostViewModel model)
        {
            var userId = _userManager.GetUserId(User)!;

            await _postService.EditPostAsync(
                model.Id, userId, model.Content,
                model.ImageFile, model.RemoveImage);

            return RedirectToAction("Feed");
        }

        // ── Delete ───────────────────────────────────────────────

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            await _postService.DeletePostAsync(id, userId);
            return RedirectToAction("Feed");
        }

        // ── Share ────────────────────────────────────────────────

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Share(int postId)
        {
            var userId = _userManager.GetUserId(User)!;
            var currentUser = await _userManager.GetUserAsync(User);

            var post = await _postService.GetPostByIdAsync(postId, userId);
            if (post == null) return RedirectToAction("Feed");

            var success = await _postService.SharePostAsync(postId, userId);

            if (success && post.AuthorId != userId)
            {
                var senderName = $"{currentUser!.FirstName} {currentUser.LastName}";
                var message = $"{senderName} shared your post";

                await _notificationService.CreateAsync(
                    post.AuthorId, userId, "Share", message,
                    $"/Post/Feed", postId);

                var notifVm = new NotificationViewModel
                {
                    SenderId = userId,
                    SenderName = senderName,
                    SenderProfilePicture = currentUser.ProfilePicture,
                    Type = "Share",
                    Emoji = "🔁",
                    Message = message,
                    Link = "/Post/Feed",
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow,
                    PostId = postId
                };

                await _hubContext.Clients.User(post.AuthorId)
                    .SendAsync("ReceiveNotification", notifVm);
            }

            return RedirectToAction("Feed");
        }

        // ── Detail ───────────────────────────────────────────────

        public async Task<IActionResult> Detail(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var post = await _postService.GetPostByIdAsync(id, userId);

            if (post == null) return RedirectToAction("Feed");

            return View(post);
        }
    }
}