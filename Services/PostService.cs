using LinkUp.Data;
using LinkUp.Models.Domain;
using LinkUp.Models.ViewModels;
using LinkUp.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LinkUp.Services
{
    public class PostService : IPostService
    {
        private readonly AppDbContext _db;
        private readonly IFileService _fileService;
        private readonly IWebHostEnvironment _env;

        public PostService(AppDbContext db, IFileService fileService, IWebHostEnvironment env)
        {
            _db = db;
            _fileService = fileService;
            _env = env;
        }

        public async Task<List<PostViewModel>> GetFeedAsync(string currentUserId)
        {
            var posts = await _db.Posts
                .Include(p => p.Author)
                .Include(p => p.Reactions).ThenInclude(r => r.User)
                .Include(p => p.Comments).ThenInclude(c => c.Author)
                .Include(p => p.Comments).ThenInclude(c => c.Replies).ThenInclude(r => r.Author)
                .Include(p => p.SharedFromPost).ThenInclude(sp => sp!.Author)
                .Include(p => p.Shares)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            var friendships = await _db.Friendships
                .Where(f => f.UserId == currentUserId || f.FriendId == currentUserId)
                .ToListAsync();

            var sentRequests = await _db.FriendRequests
                .Where(r => r.SenderId == currentUserId && r.Status == FriendRequestStatus.Pending)
                .ToListAsync();

            var receivedRequests = await _db.FriendRequests
                .Where(r => r.ReceiverId == currentUserId && r.Status == FriendRequestStatus.Pending)
                .ToListAsync();

            return posts.Select(p => MapToViewModel(p, currentUserId, friendships, sentRequests, receivedRequests)).ToList();
        }

        public async Task<List<PostViewModel>> GetUserPostsAsync(string userId, string currentUserId)
        {
            var posts = await _db.Posts
                .Where(p => p.AuthorId == userId)
                .Include(p => p.Author)
                .Include(p => p.Reactions).ThenInclude(r => r.User)
                .Include(p => p.Comments).ThenInclude(c => c.Author)
                .Include(p => p.Comments).ThenInclude(c => c.Replies).ThenInclude(r => r.Author)
                .Include(p => p.SharedFromPost).ThenInclude(sp => sp!.Author)
                .Include(p => p.Shares)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            var friendships = await _db.Friendships
                .Where(f => f.UserId == currentUserId || f.FriendId == currentUserId)
                .ToListAsync();

            var sentRequests = await _db.FriendRequests
                .Where(r => r.SenderId == currentUserId && r.Status == FriendRequestStatus.Pending)
                .ToListAsync();

            var receivedRequests = await _db.FriendRequests
                .Where(r => r.ReceiverId == currentUserId && r.Status == FriendRequestStatus.Pending)
                .ToListAsync();

            return posts.Select(p => MapToViewModel(p, currentUserId, friendships, sentRequests, receivedRequests)).ToList();
        }

        public async Task<PostViewModel?> GetPostByIdAsync(int postId, string currentUserId)
        {
            var post = await _db.Posts
                .Include(p => p.Author)
                .Include(p => p.Reactions).ThenInclude(r => r.User)
                .Include(p => p.Comments).ThenInclude(c => c.Author)
                .Include(p => p.Comments).ThenInclude(c => c.Replies).ThenInclude(r => r.Author)
                .Include(p => p.SharedFromPost).ThenInclude(sp => sp!.Author)
                .Include(p => p.Shares)
                .FirstOrDefaultAsync(p => p.Id == postId);

            if (post == null) return null;

            var friendships = await _db.Friendships
                .Where(f => f.UserId == currentUserId || f.FriendId == currentUserId)
                .ToListAsync();

            var sentRequests = await _db.FriendRequests
                .Where(r => r.SenderId == currentUserId && r.Status == FriendRequestStatus.Pending)
                .ToListAsync();

            var receivedRequests = await _db.FriendRequests
                .Where(r => r.ReceiverId == currentUserId && r.Status == FriendRequestStatus.Pending)
                .ToListAsync();

            return MapToViewModel(post, currentUserId, friendships, sentRequests, receivedRequests);
        }

        public async Task<Post> CreatePostAsync(string authorId, string content, IFormFile? imageFile)
        {
            string? imagePath = null;

            if (imageFile != null)
                imagePath = await SavePostImageAsync(imageFile);

            var post = new Post
            {
                AuthorId = authorId,
                Content = content,
                ImagePath = imagePath,
                CreatedAt = DateTime.UtcNow
            };

            _db.Posts.Add(post);
            await _db.SaveChangesAsync();
            return post;
        }

        public async Task<bool> EditPostAsync(int postId, string userId, string content, IFormFile? imageFile, bool removeImage)
        {
            var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId && p.AuthorId == userId);
            if (post == null) return false;

            post.Content = content;
            post.IsEdited = true;
            post.UpdatedAt = DateTime.UtcNow;

            if (removeImage && !string.IsNullOrEmpty(post.ImagePath))
            {
                DeletePostImage(post.ImagePath);
                post.ImagePath = null;
            }

            if (imageFile != null)
            {
                if (!string.IsNullOrEmpty(post.ImagePath))
                    DeletePostImage(post.ImagePath);

                post.ImagePath = await SavePostImageAsync(imageFile);
            }

            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeletePostAsync(int postId, string userId)
        {
            var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId && p.AuthorId == userId);
            if (post == null) return false;

            if (!string.IsNullOrEmpty(post.ImagePath))
                DeletePostImage(post.ImagePath);

            var notifications = _db.Notifications.Where(n => n.PostId == postId);
            _db.Notifications.RemoveRange(notifications); 
            var posts = _db.Posts.Find(postId);
            _db.Posts.Remove(post); 
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> SharePostAsync(int postId, string userId)
        {
            var originalPost = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId);
            if (originalPost == null) return false;

            var alreadyShared = await _db.Posts.AnyAsync(p =>
                p.AuthorId == userId &&
                p.SharedFromPostId == postId);

            if (alreadyShared) return false;

            var share = new Post
            {
                AuthorId = userId,
                Content = string.Empty,
                SharedFromPostId = postId,
                CreatedAt = DateTime.UtcNow
            };

            _db.Posts.Add(share);
            await _db.SaveChangesAsync();
            return true;
        }

        // ── Helpers ───────────────────────────────────────────────

        private PostViewModel MapToViewModel(
            Post p,
            string currentUserId,
            List<Friendship> friendships,
            List<FriendRequest> sentRequests,
            List<FriendRequest> receivedRequests)
        {
            var reactionEmojis = new Dictionary<string, string>
            {
                { "Like", "👍" }, { "Love", "❤️" }, { "Haha", "😂" },
                { "Wow", "😮" }, { "Sad", "😢" }, { "Angry", "😡" }
            };

            var reactionSummary = p.Reactions
                .GroupBy(r => r.Type.ToString())
                .Select(g => new ReactionSummaryViewModel
                {
                    Type = g.Key,
                    Emoji = reactionEmojis.GetValueOrDefault(g.Key, "👍"),
                    Count = g.Count()
                })
                .OrderByDescending(r => r.Count)
                .ToList();

            var userReaction = p.Reactions
                .FirstOrDefault(r => r.UserId == currentUserId)?.Type.ToString();

            var topLevelComments = p.Comments
                .Where(c => c.ParentCommentId == null)
                .OrderBy(c => c.CreatedAt)
                .Select(c => MapComment(c, currentUserId, p.AuthorId))
                .ToList();

            var friendStatus = GetFriendStatus(
                p.AuthorId, currentUserId, friendships, sentRequests, receivedRequests);

            PostViewModel? sharedFromVm = null;
            if (p.SharedFromPost != null)
            {
                sharedFromVm = new PostViewModel
                {
                    Id = p.SharedFromPost.Id,
                    AuthorId = p.SharedFromPost.AuthorId,
                    AuthorName = $"{p.SharedFromPost.Author.FirstName} {p.SharedFromPost.Author.LastName}",
                    AuthorProfilePicture = p.SharedFromPost.Author.ProfilePicture,
                    Content = p.SharedFromPost.Content,
                    ImagePath = p.SharedFromPost.ImagePath,
                    CreatedAt = p.SharedFromPost.CreatedAt,
                    IsEdited = p.SharedFromPost.IsEdited
                };
            }

            return new PostViewModel
            {
                Id = p.Id,
                AuthorId = p.AuthorId,
                AuthorName = $"{p.Author.FirstName} {p.Author.LastName}",
                AuthorProfilePicture = p.Author.ProfilePicture,
                Content = p.Content,
                ImagePath = p.ImagePath,
                CreatedAt = p.CreatedAt,
                IsEdited = p.IsEdited,
                IsOwnPost = p.AuthorId == currentUserId,
                IsShared = p.SharedFromPostId.HasValue,
                SharedFromPostId = p.SharedFromPostId,
                SharedFromPost = sharedFromVm,
                ShareCount = p.Shares.Count,
                TotalComments = p.Comments.Count,
                ReactionSummary = reactionSummary,
                TotalReactions = p.Reactions.Count,
                CurrentUserReaction = userReaction,
                Comments = topLevelComments,
                FriendStatus = friendStatus
            };
        }

        private CommentViewModel MapComment(Comment c, string currentUserId, string postAuthorId)
        {
            return new CommentViewModel
            {
                Id = c.Id,
                PostId = c.PostId,
                AuthorId = c.AuthorId,
                AuthorName = $"{c.Author.FirstName} {c.Author.LastName}",
                AuthorProfilePicture = c.Author.ProfilePicture,
                Content = c.Content,
                CreatedAt = c.CreatedAt,
                IsEdited = c.IsEdited,
                IsOwnComment = c.AuthorId == currentUserId,
                IsPostOwner = currentUserId == postAuthorId,
                ParentCommentId = c.ParentCommentId,
                ReplyCount = c.Replies.Count,
                Replies = c.Replies
                    .OrderBy(r => r.CreatedAt)
                    .Select(r => MapComment(r, currentUserId, postAuthorId))
                    .ToList()
            };
        }

        private FriendStatusOnPost GetFriendStatus(
            string authorId,
            string currentUserId,
            List<Friendship> friendships,
            List<FriendRequest> sentRequests,
            List<FriendRequest> receivedRequests)
        {
            if (authorId == currentUserId) return FriendStatusOnPost.Self;

            bool isFriend = friendships.Any(f =>
                (f.UserId == currentUserId && f.FriendId == authorId) ||
                (f.UserId == authorId && f.FriendId == currentUserId));

            if (isFriend) return FriendStatusOnPost.Friend;

            bool requestSent = sentRequests.Any(r => r.ReceiverId == authorId);
            if (requestSent) return FriendStatusOnPost.RequestSent;

            bool requestReceived = receivedRequests.Any(r => r.SenderId == authorId);
            if (requestReceived) return FriendStatusOnPost.RequestReceived;

            return FriendStatusOnPost.None;
        }

        private async Task<string> SavePostImageAsync(IFormFile file)
        {
            var allowed = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowed.Contains(ext)) return string.Empty;

            var folder = Path.Combine(_env.WebRootPath, "uploads", "post-images");
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

            var fileName = $"{Guid.NewGuid()}{ext}";
            var path = Path.Combine(folder, fileName);

            using var stream = new FileStream(path, FileMode.Create);
            await file.CopyToAsync(stream);

            return fileName;
        }

        private void DeletePostImage(string fileName)
        {
            var path = Path.Combine(_env.WebRootPath, "uploads", "post-images", fileName);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}