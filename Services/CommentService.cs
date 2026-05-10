using LinkUp.Data;
using LinkUp.Models.Domain;
using LinkUp.Models.ViewModels;
using LinkUp.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LinkUp.Services
{
    public class CommentService : ICommentService
    {
        private readonly AppDbContext _db;

        public CommentService(AppDbContext db)
        {
            _db = db;
        }

        public async Task<List<CommentViewModel>> GetCommentsAsync(int postId, string currentUserId)
        {
            var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId);
            var postAuthorId = post?.AuthorId ?? string.Empty;

            var comments = await _db.Comments
                .Where(c => c.PostId == postId && c.ParentCommentId == null)
                .Include(c => c.Author)
                .Include(c => c.Replies).ThenInclude(r => r.Author)
                .OrderBy(c => c.CreatedAt)
                .ToListAsync();

            return comments.Select(c => MapComment(c, currentUserId, postAuthorId)).ToList();
        }

        public async Task<CommentViewModel> AddCommentAsync(
            int postId, string authorId, string content, int? parentCommentId)
        {
            var post = await _db.Posts.FirstOrDefaultAsync(p => p.Id == postId);
            var postAuthorId = post?.AuthorId ?? string.Empty;

            var comment = new Comment
            {
                PostId = postId,
                AuthorId = authorId,
                Content = content,
                ParentCommentId = parentCommentId,
                CreatedAt = DateTime.UtcNow
            };

            _db.Comments.Add(comment);
            await _db.SaveChangesAsync();

            await _db.Entry(comment).Reference(c => c.Author).LoadAsync();
            comment.Replies = new List<Comment>();

            return MapComment(comment, authorId, postAuthorId);
        }

        public async Task<bool> EditCommentAsync(int commentId, string userId, string newContent)
        {
            var comment = await _db.Comments
                .FirstOrDefaultAsync(c => c.Id == commentId && c.AuthorId == userId);

            if (comment == null) return false;

            comment.Content = newContent;
            comment.IsEdited = true;
            comment.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteCommentAsync(int commentId, string userId, string postAuthorId)
        {
            var comment = await _db.Comments
                .Include(c => c.Replies)
                .FirstOrDefaultAsync(c => c.Id == commentId);

            if (comment == null) return false;

            bool canDelete = comment.AuthorId == userId || userId == postAuthorId;
            if (!canDelete) return false;

            if (comment.Replies.Any())
                _db.Comments.RemoveRange(comment.Replies);

            _db.Comments.Remove(comment);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<int> GetCommentCountAsync(int postId)
        {
            return await _db.Comments.CountAsync(c => c.PostId == postId);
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
                ReplyCount = c.Replies?.Count ?? 0,
                Replies = c.Replies?
                    .OrderBy(r => r.CreatedAt)
                    .Select(r => MapComment(r, currentUserId, postAuthorId))
                    .ToList() ?? new List<CommentViewModel>()
            };
        }
    }
}