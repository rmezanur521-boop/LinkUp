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
    public class ReactionController : Controller
    {
        private readonly IReactionService _reactionService;
        private readonly IPostService _postService;
        private readonly INotificationService _notificationService;
        private readonly IHubContext<ChatHub> _hubContext;
        private readonly UserManager<AppUser> _userManager;

        public ReactionController(
            IReactionService reactionService,
            IPostService postService,
            INotificationService notificationService,
            IHubContext<ChatHub> hubContext,
            UserManager<AppUser> userManager)
        {
            _reactionService = reactionService;
            _postService = postService;
            _notificationService = notificationService;
            _hubContext = hubContext;
            _userManager = userManager;
        }

        [HttpPost]
        public async Task<IActionResult> React(int postId, string reactionType)
        {
            var userId = _userManager.GetUserId(User)!;
            var currentUser = await _userManager.GetUserAsync(User);
            var post = await _postService.GetPostByIdAsync(postId, userId);

            if (post == null)
                return Json(new { success = false });

            var previousReaction = await _reactionService.GetUserReactionAsync(postId, userId);
            var summary = await _reactionService.ReactAsync(postId, userId, reactionType);
            var totalReactions = summary.Sum(s => s.Count);

            if (post.AuthorId != userId && previousReaction == null)
            {
                var emojis = new Dictionary<string, string>
                {
                    { "Like","👍" },{ "Love","❤️" },{ "Haha","😂" },
                    { "Wow","😮" },{ "Sad","😢" },{ "Angry","😡" }
                };

                var emoji = emojis.GetValueOrDefault(reactionType, "👍");
                var senderName = $"{currentUser!.FirstName} {currentUser.LastName}";
                var message = $"{senderName} reacted {emoji} to your post";

                await _notificationService.CreateAsync(
                    post.AuthorId, userId, "Reaction", message,
                    $"/Post/Feed", postId);

                var notifVm = new NotificationViewModel
                {
                    SenderId = userId,
                    SenderName = senderName,
                    SenderProfilePicture = currentUser.ProfilePicture,
                    Type = "Reaction",
                    Emoji = emoji,
                    Message = message,
                    Link = "/Post/Feed",
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow,
                    PostId = postId
                };

                await _hubContext.Clients.User(post.AuthorId)
                    .SendAsync("ReceiveNotification", notifVm);
            }

            return Json(new
            {
                success = true,
                summary,
                totalReactions,
                userReaction = reactionType
            });
        }

        [HttpPost]
        public async Task<IActionResult> Remove(int postId)
        {
            var userId = _userManager.GetUserId(User)!;
            var summary = await _reactionService.RemoveReactionAsync(postId, userId);
            var totalReactions = summary.Sum(s => s.Count);

            return Json(new
            {
                success = true,
                summary,
                totalReactions,
                userReaction = (string?)null
            });
        }
    }
}