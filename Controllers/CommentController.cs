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
    public class CommentController : Controller
    {
        private readonly ICommentService _commentService;
        private readonly IPostService _postService;
        private readonly INotificationService _notificationService;
        private readonly IHubContext<ChatHub> _hubContext;
        private readonly UserManager<AppUser> _userManager;

        public CommentController(
            ICommentService commentService,
            IPostService postService,
            INotificationService notificationService,
            IHubContext<ChatHub> hubContext,
            UserManager<AppUser> userManager)
        {
            _commentService = commentService;
            _postService = postService;
            _notificationService = notificationService;
            _hubContext = hubContext;
            _userManager = userManager;
        }

        [HttpPost]
        public async Task<IActionResult> Add(int postId, string content, int? parentCommentId)
        {
            var userId = _userManager.GetUserId(User)!;
            var currentUser = await _userManager.GetUserAsync(User);

            if (string.IsNullOrWhiteSpace(content))
                return Json(new { success = false, message = "Comment cannot be empty" });

            var post = await _postService.GetPostByIdAsync(postId, userId);
            if (post == null)
                return Json(new { success = false, message = "Post not found" });

            var comment = await _commentService.AddCommentAsync(
                postId, userId, content.Trim(), parentCommentId);

            var commentCount = await _commentService.GetCommentCountAsync(postId);
            var senderName = $"{currentUser!.FirstName} {currentUser.LastName}";

            if (parentCommentId == null)
            {
                if (post.AuthorId != userId)
                {
                    var message = $"{senderName} commented on your post";
                    await _notificationService.CreateAsync(
                        post.AuthorId, userId, "Comment", message,
                        $"/Post/Feed", postId);

                    var notifVm = new NotificationViewModel
                    {
                        SenderId = userId,
                        SenderName = senderName,
                        SenderProfilePicture = currentUser.ProfilePicture,
                        Type = "Comment",
                        Emoji = "💬",
                        Message = message,
                        Link = "/Post/Feed",
                        IsRead = false,
                        CreatedAt = DateTime.UtcNow,
                        PostId = postId
                    };

                    await _hubContext.Clients.User(post.AuthorId)
                        .SendAsync("ReceiveNotification", notifVm);
                }
            }
            else
            {
                var comments = await _commentService.GetCommentsAsync(postId, userId);
                var parentComment = FindComment(comments, parentCommentId.Value);

                if (parentComment != null && parentComment.AuthorId != userId)
                {
                    var message = $"{senderName} replied to your comment";
                    await _notificationService.CreateAsync(
                        parentComment.AuthorId, userId, "Reply", message,
                        $"/Post/Feed", postId);

                    var notifVm = new NotificationViewModel
                    {
                        SenderId = userId,
                        SenderName = senderName,
                        SenderProfilePicture = currentUser.ProfilePicture,
                        Type = "Reply",
                        Emoji = "↩️",
                        Message = message,
                        Link = "/Post/Feed",
                        IsRead = false,
                        CreatedAt = DateTime.UtcNow,
                        PostId = postId
                    };

                    await _hubContext.Clients.User(parentComment.AuthorId)
                        .SendAsync("ReceiveNotification", notifVm);
                }
            }

            return Json(new { success = true, comment, commentCount });
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int commentId, string content)
        {
            var userId = _userManager.GetUserId(User)!;

            if (string.IsNullOrWhiteSpace(content))
                return Json(new { success = false });

            var success = await _commentService.EditCommentAsync(commentId, userId, content.Trim());
            return Json(new { success });
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int commentId, int postId)
        {
            var userId = _userManager.GetUserId(User)!;
            var post = await _postService.GetPostByIdAsync(postId, userId);
            var postAuthorId = post?.AuthorId ?? string.Empty;

            var success = await _commentService.DeleteCommentAsync(commentId, userId, postAuthorId);
            var commentCount = await _commentService.GetCommentCountAsync(postId);

            return Json(new { success, commentCount });
        }

        private CommentViewModel? FindComment(List<CommentViewModel> comments, int id)
        {
            foreach (var c in comments)
            {
                if (c.Id == id) return c;
                var found = FindComment(c.Replies, id);
                if (found != null) return found;
            }
            return null;
        }
    }
}