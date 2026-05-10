using LinkUp.Models.ViewModels;

namespace LinkUp.Services.Interfaces
{
    public interface ICommentService
    {
        Task<List<CommentViewModel>> GetCommentsAsync(int postId, string currentUserId);
        Task<CommentViewModel> AddCommentAsync(int postId, string authorId, string content, int? parentCommentId);
        Task<bool> EditCommentAsync(int commentId, string userId, string newContent);
        Task<bool> DeleteCommentAsync(int commentId, string userId, string postAuthorId);
        Task<int> GetCommentCountAsync(int postId);
    }
}